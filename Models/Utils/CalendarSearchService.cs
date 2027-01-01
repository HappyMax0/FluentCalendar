using CalendarWinUI3.Models.Accounts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using tyme.solar;

#nullable enable

namespace CalendarWinUI3.Models.Utils
{
    public enum SearchResultKind
    {
        Date,
        AlmanacDate,
        Holiday,
        SolarTerm,
        Festival,
        Event,
        Navigation,
        EmptyPlaceholder,
    }

    public sealed class SearchResultItem
    {
        public SearchResultKind Kind { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public string CategoryLabel { get; init; } = string.Empty;
        public string Glyph { get; init; } = "\uE787";
        public DateTime? TargetDate { get; init; }
        public string? NavigationTag { get; init; }

        public bool IsPlaceholder => Kind == SearchResultKind.EmptyPlaceholder;
        public bool HasSubtitle => !string.IsNullOrEmpty(Subtitle);
        public bool HasCategory => !string.IsNullOrEmpty(CategoryLabel);

        public override string ToString() => IsPlaceholder ? string.Empty : Title;
    }

    /// <summary>
    /// 导航栏全局搜索服务：支持日期直达（公历/民国/自然词）、节假日、二十四节气、传统节日、已同步日程与功能页快捷跳转。
    /// </summary>
    public static class CalendarSearchService
    {
        private static readonly Regex RocYmdRegex = new(
            @"^(?:民国|民國|roc)\s*(\d{1,3})\s*(?:年|[\/\-\.])?\s*(?:(\d{1,2})\s*(?:月|[\/\-\.])?\s*(?:(\d{1,2})\s*日?)?)?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex GregorianYmdRegex = new(
            @"^(\d{4})\s*(?:年|[\/\-\.])\s*(\d{1,2})\s*(?:月|[\/\-\.])\s*(\d{1,2})\s*日?$",
            RegexOptions.Compiled);

        private static readonly Regex GregorianYmRegex = new(
            @"^(\d{4})\s*(?:年|[\/\-\.])\s*(\d{1,2})\s*月?$",
            RegexOptions.Compiled);

        private static readonly Regex CompactYmdRegex = new(
            @"^(\d{4})(\d{2})(\d{2})$",
            RegexOptions.Compiled);

        private static readonly Regex MonthDayRegex = new(
            @"^(\d{1,2})\s*(?:月|[\/\-\.])\s*(\d{1,2})\s*日?$",
            RegexOptions.Compiled);

        // 简繁常见日历用字归一，确保输入简体或繁体都能命中对应节假日与节气
        private static readonly Dictionary<char, char> TradToSimp = new()
        {
            ['節'] = '节', ['國'] = '国', ['慶'] = '庆', ['勞'] = '劳', ['動'] = '动',
            ['農'] = '农', ['曆'] = '历', ['聖'] = '圣', ['誕'] = '诞', ['復'] = '复',
            ['紀'] = '纪', ['開'] = '开', ['兒'] = '儿', ['補'] = '补', ['陽'] = '阳',
            ['驚'] = '惊', ['蟄'] = '蛰', ['穀'] = '谷', ['滿'] = '满', ['種'] = '种',
            ['處'] = '处', ['黃'] = '黄', ['轉'] = '转', ['換'] = '换', ['設'] = '设',
            ['帳'] = '账', ['戶'] = '户', ['訂'] = '订', ['閱'] = '阅', ['閏'] = '闰',
            ['數'] = '数', ['間'] = '间', ['週'] = '周', ['萬'] = '万', ['臘'] = '腊',
            ['蘇'] = '苏', ['難'] = '难', ['禮'] = '礼', ['無'] = '无', ['學'] = '学',
            ['後'] = '后', ['門'] = '门', ['灣'] = '湾', ['馬'] = '马', ['區'] = '区',
            ['與'] = '与', ['時'] = '时', ['氣'] = '气',
        };

        private static readonly Dictionary<int, List<(string Name, DateTime Date, bool IsLunar)>> FestivalCache = new();

        public static List<SearchResultItem> Search(string rawQuery)
        {
            string query = (rawQuery ?? string.Empty).Trim();
            if (query.Length == 0) return new List<SearchResultItem>();

            var results = new List<SearchResultItem>();
            string normQuery = NormalizeForSearch(query);
            DateTime today = DateTime.Today;

            // 1. 直接日期解析（自然词、民国纪年、公历 YYYY-MM-DD / M月D日 / YYYYMMDD）
            if (TryParseDate(query, out DateTime parsedDate))
            {
                string weekday = Helper.GetWeekdayShortName(parsedDate.DayOfWeek);
                string dateLabel = $"{parsedDate:yyyy/MM/dd}";
                string displayDate = Helper.AppendRocYear(dateLabel, parsedDate.Year);
                var almanac = Helper.GetChineseDay(parsedDate, today);

                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.Date,
                    Title = displayDate,
                    Subtitle = $"{string.Format(Loc.Get("Weekday_ShortPrefix", "周{0}"), weekday)} · {almanac.LunarDay} · {almanac.SixtyCycleDay}",
                    CategoryLabel = Loc.Get("Search_Cat_Date", "日期"),
                    Glyph = "\uE787",
                    TargetDate = parsedDate,
                });

                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.AlmanacDate,
                    Title = $"{Loc.Get("Search_OpenAlmanacFor", "查看老黄历")}：{displayDate}",
                    Subtitle = $"{almanac.SixtyCycle}（{almanac.ZodiacBadge}）",
                    CategoryLabel = Loc.Get("Search_Cat_Almanac", "老黄历"),
                    Glyph = "\uE734",
                    TargetDate = parsedDate,
                });
            }

            // 2. 法定节假日（今年与明年，按当前所选地区）
            var seenHolidays = new HashSet<string>();
            foreach (int year in new[] { today.Year, today.Year + 1 })
            {
                var data = HolidayProvider.GetLoadedOrFallback(year);
                if (data?.Days == null) continue;

                foreach (var group in data.Days.GroupBy(d => d.Name))
                {
                    if (!ContainsNormalized(group.Key, normQuery)) continue;

                    var offDays = group.Where(d => d.IsOffDay).OrderBy(d => d.Date).ToList();
                    var firstDay = offDays.FirstOrDefault()?.Date ?? group.Min(d => d.Date);
                    string dedupKey = $"{year}_{group.Key}";
                    if (!seenHolidays.Add(dedupKey)) continue;

                    string dateSummary = Helper.AppendRocYear(firstDay.ToString("yyyy/MM/dd"), firstDay.Year);
                    string countInfo = offDays.Count > 0
                        ? string.Format(Loc.Get("Holiday_OffDaysCount", "放假（{0}天）"), offDays.Count)
                        : Loc.Get("Holiday_MakeupWork", "补班");

                    results.Add(new SearchResultItem
                    {
                        Kind = SearchResultKind.Holiday,
                        Title = $"{group.Key} ({year})",
                        Subtitle = $"{dateSummary} · {countInfo}",
                        CategoryLabel = Loc.Get("Search_Cat_Holiday", "节假日"),
                        Glyph = "\uE823",
                        TargetDate = firstDay,
                    });
                }
            }

            // 3. 二十四节气（今年与明年，距离今天最近优先）
            var matchedTerms = new List<SolarTermDay>();
            foreach (int year in new[] { today.Year, today.Year + 1 })
            {
                foreach (var term in Helper.GetSolarTermsForYear(year))
                {
                    if (ContainsNormalized(term.Name, normQuery))
                        matchedTerms.Add(term);
                }
            }

            foreach (var term in matchedTerms
                .OrderBy(t => t.Date < today ? 1 : 0)
                .ThenBy(t => Math.Abs((t.Date - today).TotalDays))
                .Take(4))
            {
                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.SolarTerm,
                    Title = $"{term.Name} ({term.Date.Year})",
                    Subtitle = term.FormattedDate,
                    CategoryLabel = Loc.Get("Search_Cat_SolarTerm", "节气"),
                    Glyph = "\uE706",
                    TargetDate = term.Date,
                });
            }

            // 4. 传统农历节日与现代公历节日（今年，排除已列出的同名法定节假日）
            foreach (var fest in GetFestivalsForYear(today.Year))
            {
                if (!ContainsNormalized(fest.Name, normQuery)) continue;
                if (results.Any(r => r.Kind == SearchResultKind.Holiday && r.TargetDate == fest.Date)) continue;

                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.Festival,
                    Title = fest.Name,
                    Subtitle = Helper.AppendRocYear(fest.Date.ToString("yyyy/MM/dd"), fest.Date.Year),
                    CategoryLabel = Loc.Get("Search_Cat_Festival", "节日"),
                    Glyph = "\uE734",
                    TargetDate = fest.Date,
                });
                if (results.Count(r => r.Kind == SearchResultKind.Festival) >= 5) break;
            }

            // 5. 已同步账户 / ICS 日程
            foreach (var ev in CalendarSyncService.SearchEvents(query, maxResults: 6))
            {
                var timeItem = Helper.ToTime(ev);
                string datePrefix = Helper.AppendRocYear(ev.Start.ToString("yyyy/MM/dd"), ev.Start.Year);
                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.Event,
                    Title = timeItem.Summary,
                    Subtitle = $"{datePrefix} · {timeItem.TimeLineText}",
                    CategoryLabel = Loc.Get("Search_Cat_Event", "日程"),
                    Glyph = "\uE8F1",
                    TargetDate = ev.Start.Date,
                });
            }

            // 6. 应用页面与实用工具快捷跳转
            AddMatchingShortcuts(normQuery, results);

            if (results.Count == 0)
            {
                results.Add(new SearchResultItem
                {
                    Kind = SearchResultKind.EmptyPlaceholder,
                    Title = Loc.Get("Search_NoResults", "未找到匹配结果"),
                    Subtitle = Loc.Get("Search_NoResultsHint", "可输入日期(如 2027-05-01)、节假日、节气、日程或工具名"),
                    Glyph = "\uE721",
                });
            }

            return results.Take(12).ToList();
        }

        private static void AddMatchingShortcuts(string normQuery, List<SearchResultItem> results)
        {
            var shortcuts = new (string Tag, string Title, string Subtitle, string Glyph, string[] Keywords)[]
            {
                ("OldAlmanac",
                    Loc.Get("Search_Page_OldAlmanac", "老黄历"),
                    Loc.Get("Search_Page_OldAlmanacDesc", "查看今日干支、宜忌、神煞、五行纳音与星宿"),
                    "\uE8BF",
                    new[] { "老黄历", "黄历", "宜忌", "神煞", "胎神", "彭祖", "五行", "九星", "二十八宿", "almanac" }),
                ("Holidays",
                    Loc.Get("Search_Page_Holidays", "节假日与二十四节气"),
                    Loc.Get("Search_Page_HolidaysDesc", "查看放假调休安排、倒计时与全年节气"),
                    "\uE823",
                    new[] { "节假日", "假期", "放假", "调休", "补班", "节气", "二十四节气", "holiday", "solar" }),
                ("IntervalCalculate",
                    Loc.Get("Search_Page_Interval", "相隔天数 / 日期推算"),
                    Loc.Get("Search_Page_IntervalDesc", "计算两个日期的间隔天数或推算前后日期"),
                    "\uE823",
                    new[] { "相隔天数", "日期间隔", "天数计算", "日期推算", "推算", "工具", "interval", "days" }),
                ("LunarConversion",
                    Loc.Get("Search_Page_Conversion", "公历 / 农历转换"),
                    Loc.Get("Search_Page_ConversionDesc", "公历与农历日期双向换算（支持闰月）"),
                    "\uE8AB",
                    new[] { "农历转换", "公历农历", "阴历", "换算", "闰月", "工具", "lunar", "convert" }),
                ("Settings",
                    Loc.Get("Search_Page_Settings", "设置与账户同步"),
                    Loc.Get("Search_Page_SettingsDesc", "外观、语言、节假日地区、Microsoft/Google/ICS 同步"),
                    "\uE713",
                    new[] { "设置", "主题", "语言", "地区", "账户", "同步", "微软", "谷歌", "microsoft", "google", "ics", "订阅", "settings", "sync" }),
            };

            string cat = Loc.Get("Search_Cat_Page", "功能");
            foreach (var item in shortcuts)
            {
                if (item.Keywords.Any(k => ContainsNormalized(k, normQuery) || normQuery.Contains(NormalizeForSearch(k), StringComparison.OrdinalIgnoreCase)))
                {
                    results.Add(new SearchResultItem
                    {
                        Kind = SearchResultKind.Navigation,
                        Title = item.Title,
                        Subtitle = item.Subtitle,
                        CategoryLabel = cat,
                        Glyph = item.Glyph,
                        NavigationTag = item.Tag,
                    });
                }
            }
        }

        private static List<(string Name, DateTime Date, bool IsLunar)> GetFestivalsForYear(int year)
        {
            if (FestivalCache.TryGetValue(year, out var cached)) return cached;

            var list = new List<(string Name, DateTime Date, bool IsLunar)>();
            var start = new DateTime(year, 1, 1);
            int daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;

            for (int i = 0; i < daysInYear; i++)
            {
                var date = start.AddDays(i);
                SolarDay sd = SolarDay.FromYmd(date.Year, date.Month, date.Day);
                var lunarFest = sd.GetLunarDay().Festival;
                if (lunarFest != null)
                    list.Add((lunarFest.GetName(), date, true));

                var solarFest = sd.Festival;
                if (solarFest != null)
                    list.Add((solarFest.GetName(), date, false));
            }

            FestivalCache[year] = list;
            return list;
        }

        public static bool TryParseDate(string input, out DateTime date)
        {
            date = default;
            if (string.IsNullOrWhiteSpace(input)) return false;

            string s = input.Trim();
            string norm = NormalizeForSearch(s).ToLowerInvariant();
            DateTime today = DateTime.Today;

            switch (norm)
            {
                case "今天":
                case "今日":
                case "today":
                    date = today;
                    return true;
                case "明天":
                case "明日":
                case "tomorrow":
                    date = today.AddDays(1);
                    return true;
                case "昨天":
                case "昨日":
                case "yesterday":
                    date = today.AddDays(-1);
                    return true;
                case "后天":
                    date = today.AddDays(2);
                    return true;
                case "前天":
                    date = today.AddDays(-2);
                    return true;
            }

            // 民国纪年：民国115年10月10日 / 民國115/10/10 / ROC 115
            var rocMatch = RocYmdRegex.Match(s);
            if (rocMatch.Success && int.TryParse(rocMatch.Groups[1].Value, out int rocYear))
            {
                int adYear = rocYear + 1911;
                int m = rocMatch.Groups[2].Success && int.TryParse(rocMatch.Groups[2].Value, out int pm) ? pm : 1;
                int d = rocMatch.Groups[3].Success && int.TryParse(rocMatch.Groups[3].Value, out int pd) ? pd : 1;
                return TryCreateDate(adYear, m, d, out date);
            }

            // 公历 YYYY-M-D / YYYY/M/D / YYYY.M.D / YYYY年M月D日
            var ymd = GregorianYmdRegex.Match(s);
            if (ymd.Success
                && int.TryParse(ymd.Groups[1].Value, out int y1)
                && int.TryParse(ymd.Groups[2].Value, out int m1)
                && int.TryParse(ymd.Groups[3].Value, out int d1))
            {
                return TryCreateDate(y1, m1, d1, out date);
            }

            // 紧凑 YYYYMMDD
            var compact = CompactYmdRegex.Match(s);
            if (compact.Success
                && int.TryParse(compact.Groups[1].Value, out int y2)
                && int.TryParse(compact.Groups[2].Value, out int m2)
                && int.TryParse(compact.Groups[3].Value, out int d2))
            {
                return TryCreateDate(y2, m2, d2, out date);
            }

            // 年月 YYYY-M / YYYY年M月
            var ym = GregorianYmRegex.Match(s);
            if (ym.Success
                && int.TryParse(ym.Groups[1].Value, out int y3)
                && int.TryParse(ym.Groups[2].Value, out int m3))
            {
                return TryCreateDate(y3, m3, 1, out date);
            }

            // 月日 M-D / M/D / M月D日（默认今年）
            var md = MonthDayRegex.Match(s);
            if (md.Success
                && int.TryParse(md.Groups[1].Value, out int m4)
                && int.TryParse(md.Groups[2].Value, out int d4))
            {
                return TryCreateDate(today.Year, m4, d4, out date);
            }

            // 4 位纯年份（如 2027）
            if (s.Length == 4 && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int onlyYear) && onlyYear >= 1901 && onlyYear <= 2099)
            {
                date = new DateTime(onlyYear, 1, 1);
                return true;
            }

            return false;
        }

        private static bool TryCreateDate(int year, int month, int day, out DateTime date)
        {
            date = default;
            if (year < 1901 || year > 2099 || month < 1 || month > 12) return false;
            if (day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
            date = new DateTime(year, month, day);
            return true;
        }

        private static bool ContainsNormalized(string source, string normalizedQuery)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(normalizedQuery)) return false;
            return NormalizeForSearch(source).Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeForSearch(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (TradToSimp.TryGetValue(chars[i], out char mapped))
                    chars[i] = mapped;
            }
            return new string(chars);
        }
    }
}
