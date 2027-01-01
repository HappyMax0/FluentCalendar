using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace CalendarWinUI3.Models.Utils
{
    /// <summary>
    /// 各地区节假日数据源，附带中国大陆 2025-2027 离线兜底数据。
    /// <list type="bullet">
    /// <item>中国大陆：NateScarlet/holiday-cn（依据国务院放假通知整理，含调休上班日）</item>
    /// <item>香港特别行政区：香港政府 1823 公众假期 iCal</item>
    /// <item>澳门特别行政区：澳门特区政府入口网站公众假期 iCal</item>
    /// <item>台湾、澎湖、金门、马祖：ruyut/TaiwanCalendar（依据行政院人事行政总处办公日历表整理，含补行上班日）</item>
    /// </list>
    /// </summary>
    internal static class HolidaySources
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FluentCalendar/2.1 (+https://github.com/HappyMax0/FluentCalendar)");
            return client;
        }

        /// <summary>
        /// 拉取某地区某年的节假日。香港/澳门的 iCal 一次包含多个年份，因此返回列表。
        /// 拉取失败(网络不可用、数据未发布)返回 null。
        /// </summary>
        public static Task<List<HolidayData>?> FetchAsync(HolidayRegion region, int year, string lang)
        {
            return region switch
            {
                HolidayRegion.HongKong => FetchHongKongAsync(lang),
                HolidayRegion.Macau => FetchMacauAsync(lang),
                HolidayRegion.Taiwan => FetchTaiwanAsync(year),
                _ => FetchChinaAsync(year),
            };
        }

        /// <summary>
        /// 下载文本内容（用于外部 .ics 日历订阅同步）。
        /// </summary>
        public static Task<string?> DownloadTextAsync(string url, CancellationToken token = default)
        {
            return DownloadAsync(url, token);
        }

        #region 离线兜底数据（中国大陆 2025-2027）

        public static HolidayData? GetOfflineFallback(HolidayRegion region, int year)
        {
            if (region != HolidayRegion.China) return null;

            return year switch
            {
                2025 => BuildData(2025, new (string Name, string Date, bool IsOff)[]
                {
                    ("元旦", "2025-01-01", true),
                    ("春节", "2025-01-26", false),
                    ("春节", "2025-01-28", true),
                    ("春节", "2025-01-29", true),
                    ("春节", "2025-01-30", true),
                    ("春节", "2025-01-31", true),
                    ("春节", "2025-02-01", true),
                    ("春节", "2025-02-02", true),
                    ("春节", "2025-02-03", true),
                    ("春节", "2025-02-04", true),
                    ("春节", "2025-02-08", false),
                    ("清明节", "2025-04-04", true),
                    ("清明节", "2025-04-05", true),
                    ("清明节", "2025-04-06", true),
                    ("劳动节", "2025-04-27", false),
                    ("劳动节", "2025-05-01", true),
                    ("劳动节", "2025-05-02", true),
                    ("劳动节", "2025-05-03", true),
                    ("劳动节", "2025-05-04", true),
                    ("劳动节", "2025-05-05", true),
                    ("端午节", "2025-05-31", true),
                    ("端午节", "2025-06-01", true),
                    ("端午节", "2025-06-02", true),
                    ("国庆节、中秋节", "2025-09-28", false),
                    ("国庆节、中秋节", "2025-10-01", true),
                    ("国庆节、中秋节", "2025-10-02", true),
                    ("国庆节、中秋节", "2025-10-03", true),
                    ("国庆节、中秋节", "2025-10-04", true),
                    ("国庆节、中秋节", "2025-10-05", true),
                    ("国庆节、中秋节", "2025-10-06", true),
                    ("国庆节、中秋节", "2025-10-07", true),
                    ("国庆节、中秋节", "2025-10-08", true),
                    ("国庆节、中秋节", "2025-10-11", false),
                }),
                2026 => BuildData(2026, new (string Name, string Date, bool IsOff)[]
                {
                    ("元旦", "2026-01-01", true),
                    ("元旦", "2026-01-02", true),
                    ("元旦", "2026-01-03", true),
                    ("元旦", "2026-01-04", false),
                    ("春节", "2026-02-14", false),
                    ("春节", "2026-02-15", true),
                    ("春节", "2026-02-16", true),
                    ("春节", "2026-02-17", true),
                    ("春节", "2026-02-18", true),
                    ("春节", "2026-02-19", true),
                    ("春节", "2026-02-20", true),
                    ("春节", "2026-02-21", true),
                    ("春节", "2026-02-22", true),
                    ("春节", "2026-02-23", true),
                    ("春节", "2026-02-28", false),
                    ("清明节", "2026-04-04", true),
                    ("清明节", "2026-04-05", true),
                    ("清明节", "2026-04-06", true),
                    ("劳动节", "2026-05-01", true),
                    ("劳动节", "2026-05-02", true),
                    ("劳动节", "2026-05-03", true),
                    ("劳动节", "2026-05-04", true),
                    ("劳动节", "2026-05-05", true),
                    ("劳动节", "2026-05-09", false),
                    ("端午节", "2026-06-19", true),
                    ("端午节", "2026-06-20", true),
                    ("端午节", "2026-06-21", true),
                    ("中秋节", "2026-09-25", true),
                    ("中秋节", "2026-09-26", true),
                    ("中秋节", "2026-09-27", true),
                    ("国庆节", "2026-09-20", false),
                    ("国庆节", "2026-10-01", true),
                    ("国庆节", "2026-10-02", true),
                    ("国庆节", "2026-10-03", true),
                    ("国庆节", "2026-10-04", true),
                    ("国庆节", "2026-10-05", true),
                    ("国庆节", "2026-10-06", true),
                    ("国庆节", "2026-10-07", true),
                    ("国庆节", "2026-10-10", false),
                }),
                2027 => BuildData(2027, new (string Name, string Date, bool IsOff)[]
                {
                    ("元旦", "2027-01-01", true),
                    ("元旦", "2027-01-02", true),
                    ("元旦", "2027-01-03", true),
                    ("春节", "2027-02-05", true),
                    ("春节", "2027-02-06", true),
                    ("春节", "2027-02-07", true),
                    ("春节", "2027-02-08", true),
                    ("春节", "2027-02-09", true),
                    ("春节", "2027-02-10", true),
                    ("春节", "2027-02-11", true),
                    ("清明节", "2027-04-04", true),
                    ("清明节", "2027-04-05", true),
                    ("劳动节", "2027-05-01", true),
                    ("劳动节", "2027-05-02", true),
                    ("劳动节", "2027-05-03", true),
                    ("端午节", "2027-06-09", true),
                    ("中秋节", "2027-09-15", true),
                    ("国庆节", "2027-10-01", true),
                    ("国庆节", "2027-10-02", true),
                    ("国庆节", "2027-10-03", true),
                    ("国庆节", "2027-10-04", true),
                    ("国庆节", "2027-10-05", true),
                    ("国庆节", "2027-10-06", true),
                    ("国庆节", "2027-10-07", true),
                }),
                _ => null,
            };
        }

        private static HolidayData BuildData(int year, (string Name, string Date, bool IsOff)[] entries)
        {
            return new HolidayData
            {
                Year = year,
                Papers = new List<string>(),
                Days = entries.Select(e => new HolidayDay
                {
                    Name = e.Name,
                    Date = DateTime.ParseExact(e.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    IsOffDay = e.IsOff,
                }).ToList(),
            };
        }

        #endregion

        #region 中国大陆

        private static async Task<List<HolidayData>?> FetchChinaAsync(int year)
        {
            // 依次(并行竞速)尝试多个 CDN 镜像：raw.githubusercontent.com 在中国大陆经常无法访问
            var urls = GitHubMirrors("NateScarlet/holiday-cn", "master", $"{year}.json");

            var data = await FetchFirstAsync(urls, json =>
            {
                try
                {
                    var d = JsonSerializer.Deserialize<HolidayData>(json);
                    return d != null && d.Year == year && d.Days != null ? d : null;
                }
                catch (JsonException)
                {
                    return null;
                }
            });

            return data == null ? null : new List<HolidayData> { data };
        }

        #endregion

        #region 台湾

        private sealed class TaiwanDay
        {
            public string Date { get; set; } = string.Empty;
            public bool IsHoliday { get; set; }
            public string Description { get; set; } = string.Empty;
        }

        private static async Task<List<HolidayData>?> FetchTaiwanAsync(int year)
        {
            var urls = GitHubMirrors("ruyut/TaiwanCalendar", "master", $"data/{year}.json");

            var data = await FetchFirstAsync(urls, json =>
            {
                try
                {
                    var items = JsonSerializer.Deserialize<List<TaiwanDay>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (items == null || items.Count == 0) return null;

                    var result = new HolidayData { Year = year, Papers = new List<string>(), Days = new List<HolidayDay>() };
                    foreach (var item in items)
                    {
                        if (!DateTime.TryParseExact(item.Date, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                            continue;

                        // 没有说明文字的普通周末/工作日不记录；
                        // 有说明且放假 => 节日/补假；有说明且不放假 => 补行上班
                        if (string.IsNullOrWhiteSpace(item.Description)) continue;

                        result.Days.Add(new HolidayDay { Name = item.Description.Trim(), Date = date, IsOffDay = item.IsHoliday });
                    }

                    return result;
                }
                catch (JsonException)
                {
                    return null;
                }
            });

            return data == null ? null : new List<HolidayData> { data };
        }

        #endregion

        #region 香港 / 澳门 (iCal)

        private static async Task<List<HolidayData>?> FetchHongKongAsync(string lang)
        {
            string code = lang switch { "en" => "en", "sc" => "sc", _ => "tc" };
            var urls = new[] { $"https://www.1823.gov.hk/common/ical/{code}.ics" };

            return await FetchFirstAsync(urls, text => IcsToHolidayData(text, isMacau: false));
        }

        private static async Task<List<HolidayData>?> FetchMacauAsync(string lang)
        {
            string code = lang switch { "en" => "en", "sc" => "zh-hans", _ => "zh-hant" };
            var urls = new[] { $"https://www.gov.mo/{code}/public-holidays/ical/" };

            return await FetchFirstAsync(urls, text => IcsToHolidayData(text, isMacau: true));
        }

        private static readonly Regex TrailingNote = new(@"\s*[\(（][^\)）]*[\)）]\s*$", RegexOptions.Compiled);

        private static List<HolidayData>? IcsToHolidayData(string text, bool isMacau)
        {
            var events = IcsParser.Parse(text);
            if (events.Count == 0) return null;

            var days = new Dictionary<int, List<HolidayDay>>();

            foreach (var ev in events)
            {
                if (ev.IsCancelled || string.IsNullOrWhiteSpace(ev.Summary)) continue;

                string name = ev.Summary;
                if (isMacau)
                {
                    // 澳门的 iCal 还包含“豁免上班”(部分/全天)等并非公众假期的条目，以及带时段的条目，这里只保留全天的公众假期/补假
                    if (!ev.IsAllDay) continue;
                    if (name.Contains("豁免") || name.Contains("exempt", StringComparison.OrdinalIgnoreCase)) continue;

                    // 去掉末尾 “(強制性公眾假期)” “(補假日)” 之类的类别说明
                    name = TrailingNote.Replace(name, string.Empty);
                    if (name.Length == 0) name = ev.Summary;
                }

                int count = 0;
                for (var d = ev.Start.Date; d < ev.EndExclusive && count < 31; d = d.AddDays(1), count++)
                {
                    if (!days.TryGetValue(d.Year, out var list))
                        days[d.Year] = list = new List<HolidayDay>();

                    if (!list.Any(x => x.Date == d && x.Name == name))
                        list.Add(new HolidayDay { Name = name, Date = d, IsOffDay = true });
                }
            }

            if (days.Count == 0) return null;

            return days
                .OrderBy(kv => kv.Key)
                .Select(kv => new HolidayData
                {
                    Year = kv.Key,
                    Papers = new List<string>(),
                    Days = kv.Value.OrderBy(x => x.Date).ToList()
                })
                .ToList();
        }

        #endregion

        #region 网络辅助

        private static IEnumerable<string> GitHubMirrors(string repo, string branch, string path)
        {
            yield return $"https://cdn.jsdelivr.net/gh/{repo}@{branch}/{path}";
            yield return $"https://fastly.jsdelivr.net/gh/{repo}@{branch}/{path}";
            yield return $"https://gcore.jsdelivr.net/gh/{repo}@{branch}/{path}";
            yield return $"https://raw.githubusercontent.com/{repo}/{branch}/{path}";
        }

        /// <summary>
        /// 并行请求所有 URL，返回第一个下载成功且通过 <paramref name="parse"/> 校验的结果，其余请求随即取消。
        /// </summary>
        private static async Task<T?> FetchFirstAsync<T>(IEnumerable<string> urls, Func<string, T?> parse) where T : class
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var pending = urls.Select(url => DownloadAsync(url, cts.Token)).ToList();

            while (pending.Count > 0)
            {
                var finished = await Task.WhenAny(pending);
                pending.Remove(finished);

                string? text = await finished;
                if (string.IsNullOrEmpty(text)) continue;

                T? parsed = parse(text);
                if (parsed != null)
                {
                    cts.Cancel();
                    return parsed;
                }
            }

            return null;
        }

        private static async Task<string?> DownloadAsync(string url, CancellationToken token)
        {
            try
            {
                using var response = await Http.GetAsync(url, token);
                if (!response.IsSuccessStatusCode) return null;
                return await response.Content.ReadAsStringAsync(token);
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion
    }
}
