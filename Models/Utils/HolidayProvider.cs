// HolidayProvider.cs
// 节假日管理：按地区(中国大陆/香港特别行政区/澳门特别行政区/台湾、澎湖、金门、马祖)加载、缓存、离线兜底与查询法定节假日与调休。
// 数据缓存在应用的 LocalFolder\Holidays 下（安装目录是只读的，不能写）。

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Models.Utils
{
    public static class HolidayProvider
    {
        /// <summary>当前(已选地区)已加载到内存的节假日数据</summary>
        public static List<HolidayData> HolidayDatas = new List<HolidayData>();

        /// <summary>当前选择的节假日地区</summary>
        public static HolidayRegion Region { get; private set; } = HolidayRegionExtensions.LoadSaved();

        /// <summary>新数据加载完成或地区切换后触发（在调用方的 UI 上下文中触发）</summary>
        public static event Action? Changed;

        // 当年及以后年份的数据可能被官方追加/修订，缓存超过该时长就尝试刷新；往年数据不再变化
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(7);

        // 拉取失败后的冷却时间，避免离线时每次翻页都等待超时
        private static readonly TimeSpan RetryCooldown = TimeSpan.FromMinutes(2);

        private static readonly Dictionary<string, Task<HolidayData?>> Inflight = new();
        private static readonly Dictionary<string, DateTime> FailedAt = new();

        public static bool IsLoading(int year) => Inflight.ContainsKey($"{Region}:{year}");

        /// <summary>
        /// 切换节假日地区。会清空内存数据并通知界面刷新，随后在后台加载当年数据。
        /// </summary>
        public static void SetRegion(HolidayRegion region)
        {
            if (region == Region) return;

            region.Save();
            Region = region;

            HolidayDatas = new List<HolidayData>();
            Inflight.Clear();
            FailedAt.Clear();

            Changed?.Invoke();

            _ = GetHolidayData(DateTime.Today.Year);
        }

        /// <summary>
        /// 获取已加载或内置离线兜底的某年节假日数据（同步读取，不发起网络请求）。
        /// </summary>
        public static HolidayData? GetLoadedOrFallback(int year)
        {
            var loaded = HolidayDatas.FirstOrDefault(x => x.Year == year);
            return loaded ?? HolidaySources.GetOfflineFallback(Region, year);
        }

        /// <summary>
        /// 获取某年的节假日数据：内存 → 本地缓存 → 网络 → 离线兜底。
        /// </summary>
        public static Task<HolidayData?> GetHolidayData(int year)
        {
            var existing = HolidayDatas.FirstOrDefault(x => x.Year == year);
            if (existing != null) return Task.FromResult<HolidayData?>(existing);

            var region = Region;
            string key = $"{region}:{year}";

            if (Inflight.TryGetValue(key, out var running)) return running;

            if (FailedAt.TryGetValue(key, out var failedAt) && DateTime.UtcNow - failedAt < RetryCooldown)
                return Task.FromResult(HolidaySources.GetOfflineFallback(region, year));

            var task = LoadAsync(region, year, key);
            Inflight[key] = task;
            return task;
        }

        private static async Task<HolidayData?> LoadAsync(HolidayRegion region, int year, string key)
        {
            try
            {
                string lang = HolidayRegionExtensions.GetContentLanguage();
                HolidayData? result = null;
                HolidayData? stale = null;

                // 1. 本地缓存
                string path = GetCachePath(region, lang, year);
                if (TryReadCache(path, out var cached, out var cachedAt))
                {
                    bool isFresh = year < DateTime.Today.Year || DateTime.UtcNow - cachedAt < CacheLifetime;
                    if (isFresh) result = cached;
                    else stale = cached;
                }

                // 2. 网络
                if (result == null)
                {
                    List<HolidayData>? fetched = null;
                    try
                    {
                        fetched = await HolidaySources.FetchAsync(region, year, lang);
                    }
                    catch (Exception)
                    {
                    }

                    if (fetched != null && fetched.Count > 0)
                    {
                        // iCal 一次返回多个年份：全部写入缓存，避免重复请求
                        foreach (var d in fetched)
                            WriteCache(GetCachePath(region, lang, d.Year), d);

                        result = fetched.FirstOrDefault(x => x.Year == year);

                        // 数据源里没有该年份(例如 iCal 只覆盖近几年)
                        if (result == null) FailedAt[key] = DateTime.UtcNow;

                        // 用户已切换地区则丢弃这次结果
                        if (region == Region)
                        {
                            foreach (var d in fetched)
                            {
                                HolidayDatas.RemoveAll(x => x.Year == d.Year);
                                HolidayDatas.Add(d);
                            }

                            Changed?.Invoke();
                        }

                        return result ?? HolidaySources.GetOfflineFallback(region, year);
                    }

                    // 网络失败：退回过期缓存或内置离线兜底数据
                    result = stale ?? HolidaySources.GetOfflineFallback(region, year);
                    if (result == null) FailedAt[key] = DateTime.UtcNow;
                }

                if (result != null && region == Region)
                {
                    if (!HolidayDatas.Any(x => x.Year == year))
                        HolidayDatas.Add(result);

                    Changed?.Invoke();
                }

                return result;
            }
            finally
            {
                Inflight.Remove(key);
                Changed?.Invoke();
            }
        }

        #region 缓存

        private static string GetCachePath(HolidayRegion region, string lang, int year)
        {
            // 只有香港/澳门的名称随语言变化
            string langPart = region == HolidayRegion.HongKong || region == HolidayRegion.Macau ? lang : "-";
            return Path.Combine(AppPaths.GetSubDirectory("Holidays"), $"{region.ToCode()}_{langPart}_{year}.json");
        }

        private static bool TryReadCache(string path, out HolidayData? data, out DateTime writtenAtUtc)
        {
            data = null;
            writtenAtUtc = DateTime.MinValue;
            try
            {
                if (!File.Exists(path)) return false;

                data = JsonSerializer.Deserialize<HolidayData>(File.ReadAllText(path));
                writtenAtUtc = File.GetLastWriteTimeUtc(path);
                return data != null && data.Days != null;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        private static void WriteCache(string path, HolidayData data)
        {
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(data));
            }
            catch (Exception)
            {
                // 缓存失败不影响使用
            }
        }

        #endregion

        public static bool RemoveHolidayData(int year)
        {
            var holidayData = HolidayDatas.FirstOrDefault(x => x.Year == year);
            return holidayData != null && HolidayDatas.Remove(holidayData);
        }

        public static bool RemoveHolidayDataFile(int year)
        {
            bool removed = false;
            try
            {
                string dir = AppPaths.GetSubDirectory("Holidays");
                foreach (var file in Directory.GetFiles(dir, $"*_{year}.json"))
                {
                    File.Delete(file);
                    removed = true;
                }
            }
            catch (Exception)
            {
            }

            return removed;
        }

        public static void RemoveAllHolidayDatas()
        {
            HolidayDatas = new List<HolidayData>();
            Inflight.Clear();
            FailedAt.Clear();
        }

        public static void RemoveAllHolidayDataFiles()
        {
            try
            {
                foreach (var file in Directory.GetFiles(AppPaths.GetSubDirectory("Holidays"), "*.json"))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>清空缓存后重新加载指定年份，并通知界面。</summary>
        public static async Task ReloadAsync(int year)
        {
            RemoveAllHolidayDatas();
            Changed?.Invoke();
            await GetHolidayData(year);
        }

        public static HolidayDay? GetHolidayDay(DateTime date)
        {
            var holidayData = GetLoadedOrFallback(date.Year);
            return holidayData?.Days?.FirstOrDefault(it => it.Date == date.Date);
        }

        public static string GetHolidayName(DateTime date)
        {
            return GetHolidayDay(date)?.Name ?? string.Empty;
        }
    }
}
