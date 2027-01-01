using CalendarWinUI3.Models.Utils;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Models.Accounts
{
    /// <summary>
    /// 把已连接账户(Microsoft / Google)与外部 ICS 订阅日历同步到本地，并按日期提供查询。
    /// 同步范围：去年 1 月 1 日 ~ 明年 12 月 31 日。数据缓存在 LocalFolder，离线时仍可查看。
    /// </summary>
    public static class CalendarSyncService
    {
        private sealed class CacheFile
        {
            public DateTime? LastSyncUtc { get; set; }
            public List<SyncedEvent> Events { get; set; } = new();
        }

        private static readonly SemaphoreSlim SyncLock = new(1, 1);
        private static readonly TimeSpan AutoSyncInterval = TimeSpan.FromMinutes(30);

        private static Dictionary<AccountProviderType, List<SyncedEvent>> _eventsByProvider = new();
        private static Dictionary<DateTime, List<SyncedEvent>> _index = new();
        private static Timer? _timer;
        private static bool _started;

        /// <summary>同步数据发生变化。可能在任意线程触发，UI 需要自行切回 UI 线程。</summary>
        public static event Action? Changed;

        /// <summary>同步状态(开始/结束/出错)变化。可能在任意线程触发。</summary>
        public static event Action? StatusChanged;

        public static bool IsSyncing { get; private set; }

        public static DateTime? LastSyncUtc { get; private set; }

        public static int TotalEventCount => _eventsByProvider.Values.Sum(x => x.Count);

        /// <summary>每个账户/订阅源最近一次同步的错误信息，成功则无记录</summary>
        public static ConcurrentDictionary<AccountProviderType, string> LastErrors { get; } = new();

        private static string CachePath => Path.Combine(AppPaths.DataDirectory, "synced-events.json");

        public static bool HasAnySyncSource() =>
            AccountManager.ConnectedProviders().Any() || IcsSubscriptionManager.HasEnabledSubscriptions();

        /// <summary>应用启动时调用：读取缓存、立刻后台同步，并开启定时同步。</summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;

            LoadCache();

            _timer = new Timer(state => { _ = SyncAsync(); }, null, TimeSpan.FromSeconds(2), AutoSyncInterval);
        }

        public static IReadOnlyList<SyncedEvent> GetEvents(DateTime date)
        {
            if (_index.TryGetValue(date.Date, out var list)) return list;
            return Array.Empty<SyncedEvent>();
        }

        /// <summary>按标题、地点或日历名搜索已同步日程，优先返回距离今天最近的日程。</summary>
        public static List<SyncedEvent> SearchEvents(string query, int maxResults = 10)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<SyncedEvent>();

            string q = query.Trim();
            DateTime today = DateTime.Today;
            var snapshot = _eventsByProvider;

            return snapshot.Values
                .SelectMany(list => list)
                .Where(ev =>
                    (!string.IsNullOrEmpty(ev.Title) && ev.Title.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(ev.Location) && ev.Location.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(ev.CalendarName) && ev.CalendarName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(ev => ev.Start.Date < today ? 1 : 0)
                .ThenBy(ev => Math.Abs((ev.Start.Date - today).TotalDays))
                .Take(maxResults)
                .ToList();
        }

        /// <summary>同步所有已连接账户及启用的 ICS 订阅。重复调用时，进行中的同步会被复用。</summary>
        public static async Task SyncAsync()
        {
            var providers = AccountManager.ConnectedProviders().ToList();
            var enabledSubs = IcsSubscriptionManager.GetAll()
                .Where(s => s.IsEnabled && !string.IsNullOrWhiteSpace(s.Url))
                .ToList();

            if (providers.Count == 0 && enabledSubs.Count == 0)
            {
                if (_eventsByProvider.ContainsKey(AccountProviderType.Ics))
                    RemoveProvider(AccountProviderType.Ics);
                return;
            }

            if (!await SyncLock.WaitAsync(0)) return;

            try
            {
                IsSyncing = true;
                StatusChanged?.Invoke();

                var from = new DateTime(DateTime.Today.Year - 1, 1, 1);
                var to = new DateTime(DateTime.Today.Year + 2, 1, 1);

                bool anySuccess = false;

                // 1. Microsoft / Google 账户同步
                foreach (var provider in providers)
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                        string accessToken = await AccountManager.GetAccessTokenAsync(provider, cts.Token);
                        var events = await CalendarFetcher.FetchAsync(provider, accessToken, from, to, cts.Token);

                        var copy = new Dictionary<AccountProviderType, List<SyncedEvent>>(_eventsByProvider) { [provider] = events };
                        _eventsByProvider = copy;
                        LastErrors.TryRemove(provider, out _);
                        anySuccess = true;
                    }
                    catch (Exception ex)
                    {
                        LastErrors[provider] = ex is OperationCanceledException ? "Timeout" : ex.Message;
                    }
                }

                // 2. ICS 日历订阅同步
                if (enabledSubs.Count > 0)
                {
                    var icsEvents = new List<SyncedEvent>();
                    string? firstIcsError = null;
                    bool icsAnyOk = false;

                    foreach (var sub in enabledSubs)
                    {
                        try
                        {
                            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                            string? text = await HolidaySources.DownloadTextAsync(sub.Url, cts.Token);
                            if (string.IsNullOrWhiteSpace(text))
                            {
                                firstIcsError ??= $"{sub.Name}: Download failed";
                                continue;
                            }

                            var parsed = IcsParser.Parse(text);
                            foreach (var ev in parsed)
                            {
                                if (ev.IsCancelled) continue;
                                if (ev.EndExclusive < from || ev.Start >= to) continue;

                                icsEvents.Add(new SyncedEvent
                                {
                                    Id = $"ics_{sub.Id}_{ev.Uid}",
                                    Provider = AccountProviderType.Ics,
                                    CalendarName = sub.Name,
                                    Title = ev.Summary,
                                    Location = ev.Location,
                                    IsAllDay = ev.IsAllDay,
                                    Start = ev.Start,
                                    End = ev.EndExclusive,
                                });
                            }

                            icsAnyOk = true;
                        }
                        catch (Exception ex)
                        {
                            firstIcsError ??= $"{sub.Name}: {ex.Message}";
                        }
                    }

                    if (icsAnyOk || enabledSubs.Count == 0)
                    {
                        var copy = new Dictionary<AccountProviderType, List<SyncedEvent>>(_eventsByProvider) { [AccountProviderType.Ics] = icsEvents };
                        _eventsByProvider = copy;
                        anySuccess = true;
                    }

                    if (firstIcsError != null) LastErrors[AccountProviderType.Ics] = firstIcsError;
                    else LastErrors.TryRemove(AccountProviderType.Ics, out _);
                }
                else if (_eventsByProvider.ContainsKey(AccountProviderType.Ics))
                {
                    var copy = new Dictionary<AccountProviderType, List<SyncedEvent>>(_eventsByProvider);
                    copy.Remove(AccountProviderType.Ics);
                    _eventsByProvider = copy;
                    LastErrors.TryRemove(AccountProviderType.Ics, out _);
                    anySuccess = true;
                }

                if (anySuccess)
                {
                    LastSyncUtc = DateTime.UtcNow;
                    RebuildIndex();
                    SaveCache();
                    Changed?.Invoke();
                }
            }
            finally
            {
                IsSyncing = false;
                SyncLock.Release();
                StatusChanged?.Invoke();
            }
        }

        /// <summary>断开账户或清空某类数据源时移除其同步下来的数据</summary>
        public static void RemoveProvider(AccountProviderType provider)
        {
            var copy = new Dictionary<AccountProviderType, List<SyncedEvent>>(_eventsByProvider);
            copy.Remove(provider);
            _eventsByProvider = copy;
            LastErrors.TryRemove(provider, out _);

            if (_eventsByProvider.Count == 0) LastSyncUtc = null;

            RebuildIndex();
            SaveCache();
            Changed?.Invoke();
            StatusChanged?.Invoke();
        }

        private static void RebuildIndex()
        {
            var index = new Dictionary<DateTime, List<SyncedEvent>>();

            foreach (var ev in _eventsByProvider.Values.SelectMany(x => x))
            {
                var last = ev.LastDay;
                // 单个事件最多展开 90 天，防止异常数据
                for (var day = ev.Start.Date; day <= last && (day - ev.Start.Date).TotalDays < 90; day = day.AddDays(1))
                {
                    if (!index.TryGetValue(day, out var list))
                        index[day] = list = new List<SyncedEvent>();
                    list.Add(ev);
                }
            }

            foreach (var list in index.Values)
                list.Sort((a, b) => a.IsAllDay == b.IsAllDay ? a.Start.CompareTo(b.Start) : (a.IsAllDay ? -1 : 1));

            _index = index;
        }

        #region 缓存

        private static void LoadCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return;

                var cache = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(CachePath));
                if (cache == null) return;

                var active = AccountManager.ConnectedProviders().ToHashSet();
                if (IcsSubscriptionManager.HasEnabledSubscriptions())
                    active.Add(AccountProviderType.Ics);

                _eventsByProvider = cache.Events
                    .Where(e => active.Contains(e.Provider))
                    .GroupBy(e => e.Provider)
                    .ToDictionary(g => g.Key, g => g.ToList());

                LastSyncUtc = cache.LastSyncUtc;
                RebuildIndex();
            }
            catch (Exception)
            {
                // 缓存损坏时忽略，下一次同步会重建
            }
        }

        private static void SaveCache()
        {
            try
            {
                var cache = new CacheFile
                {
                    LastSyncUtc = LastSyncUtc,
                    Events = _eventsByProvider.Values.SelectMany(x => x).ToList(),
                };
                File.WriteAllText(CachePath, JsonSerializer.Serialize(cache));
            }
            catch (Exception)
            {
            }
        }

        #endregion
    }
}
