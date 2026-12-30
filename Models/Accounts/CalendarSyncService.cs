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
    /// 把已连接账户(Microsoft / Google)的日历同步到本地，并按日期提供查询。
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

        /// <summary>每个账户最近一次同步的错误信息，成功则无记录</summary>
        public static ConcurrentDictionary<AccountProviderType, string> LastErrors { get; } = new();

        private static string CachePath => Path.Combine(AppPaths.DataDirectory, "synced-events.json");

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

        /// <summary>同步所有已连接账户。重复调用时，进行中的同步会被复用。</summary>
        public static async Task SyncAsync()
        {
            var providers = AccountManager.ConnectedProviders().ToList();
            if (providers.Count == 0) return;

            if (!await SyncLock.WaitAsync(0)) return;

            try
            {
                IsSyncing = true;
                StatusChanged?.Invoke();

                var from = new DateTime(DateTime.Today.Year - 1, 1, 1);
                var to = new DateTime(DateTime.Today.Year + 2, 1, 1);

                bool anySuccess = false;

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
                        // 失败时保留上次同步的数据，仅记录错误
                        LastErrors[provider] = ex is OperationCanceledException ? "Timeout" : ex.Message;
                    }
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

        /// <summary>断开账户时移除其同步下来的数据</summary>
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

                var connected = AccountManager.ConnectedProviders().ToHashSet();
                _eventsByProvider = cache.Events
                    .Where(e => connected.Contains(e.Provider))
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
