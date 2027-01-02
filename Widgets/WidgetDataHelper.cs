using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Storage;

#nullable enable

namespace CalendarWinUI3.Widgets
{
    public sealed class WidgetHolidayGroup
    {
        public string Name { get; init; } = string.Empty;
        public List<DateTime> OffDays { get; init; } = new();
        public List<DateTime> WorkDays { get; init; } = new();
        public DateTime? FirstOffDay => OffDays.Count > 0 ? OffDays[0] : null;
    }

    public sealed class HolidayCountdownSnapshot
    {
        public WidgetHolidayGroup? CurrentHoliday { get; init; }
        public int CurrentHolidayRemainingDays { get; init; }
        public WidgetHolidayGroup? NextHoliday { get; init; }
        public int? DaysUntilNext { get; init; }
        public WidgetHolidayGroup? FollowingHoliday { get; init; }
        public SolarTermDay? NextSolarTerm { get; init; }
    }

    /// <summary>
    /// Windows 11 小组件共享数据计算引擎（参考 MaterialCalendar WidgetDataHelper）。
    /// </summary>
    public static class WidgetDataHelper
    {
        public static DayOfWeek GetSavedFirstDayOfWeek()
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values["StartDay"] is string startDay && startDay == "Monday")
                    return DayOfWeek.Monday;
            }
            catch (Exception)
            {
            }

            return DayOfWeek.Sunday;
        }

        public static List<DayOfWeek> GetOrderedWeekdays(DayOfWeek firstDay)
        {
            var list = new List<DayOfWeek>(7);
            for (int i = 0; i < 7; i++)
                list.Add((DayOfWeek)(((int)firstDay + i) % 7));
            return list;
        }

        public static List<WidgetHolidayGroup> GetHolidayGroups(int year)
        {
            var data = HolidayProvider.GetLoadedOrFallback(year);
            if (data?.Days == null || data.Days.Count == 0)
                return new List<WidgetHolidayGroup>();

            var map = new Dictionary<string, (List<DateTime> Off, List<DateTime> Work)>();
            var order = new List<string>();

            foreach (var item in data.Days)
            {
                if (string.IsNullOrWhiteSpace(item.Name)) continue;
                if (!map.TryGetValue(item.Name, out var bucket))
                {
                    bucket = (new List<DateTime>(), new List<DateTime>());
                    map[item.Name] = bucket;
                    order.Add(item.Name);
                }

                if (item.IsOffDay) bucket.Off.Add(item.Date.Date);
                else bucket.Work.Add(item.Date.Date);
            }

            var result = new List<WidgetHolidayGroup>(order.Count);
            foreach (var name in order)
            {
                var (off, work) = map[name];
                off.Sort();
                work.Sort();
                result.Add(new WidgetHolidayGroup
                {
                    Name = name,
                    OffDays = off,
                    WorkDays = work,
                });
            }

            return result;
        }

        public static HolidayCountdownSnapshot ComputeHolidayCountdown(
            DateTime today,
            List<WidgetHolidayGroup> currentYearGroups,
            List<WidgetHolidayGroup> nextYearGroups)
        {
            DateTime todayDate = today.Date;

            var sortedGroups = currentYearGroups
                .Concat(nextYearGroups)
                .Where(g => g.OffDays.Count > 0 && g.FirstOffDay.HasValue)
                .OrderBy(g => g.FirstOffDay!.Value)
                .ToList();

            var activeHoliday = sortedGroups.FirstOrDefault(g =>
                todayDate >= g.OffDays[0] && todayDate <= g.OffDays[^1]);

            int remainingDays = 0;
            if (activeHoliday != null)
            {
                DateTime last = activeHoliday.OffDays[^1];
                remainingDays = Math.Max(1, (int)(last - todayDate).TotalDays + 1);
            }

            var upcoming = sortedGroups.Where(g =>
            {
                DateTime first = g.FirstOffDay!.Value;
                if (activeHoliday != null)
                    return first > todayDate && !ReferenceEquals(g, activeHoliday);
                return first >= todayDate;
            }).ToList();

            var next = upcoming.FirstOrDefault();
            var following = upcoming.Count > 1 ? upcoming[1] : null;
            int? daysUntil = next?.FirstOffDay is DateTime target
                ? Math.Max(0, (int)(target - todayDate).TotalDays)
                : null;

            SolarTermDay? nextTerm = FindNextSolarTerm(todayDate);

            return new HolidayCountdownSnapshot
            {
                CurrentHoliday = activeHoliday,
                CurrentHolidayRemainingDays = remainingDays,
                NextHoliday = next,
                DaysUntilNext = daysUntil,
                FollowingHoliday = following,
                NextSolarTerm = nextTerm,
            };
        }

        public static SolarTermDay? FindNextSolarTerm(DateTime today)
        {
            DateTime todayDate = today.Date;
            var terms = Helper.GetSolarTermsForYear(todayDate.Year)
                .Concat(Helper.GetSolarTermsForYear(todayDate.Year + 1));
            return terms.FirstOrDefault(t => t.Date >= todayDate);
        }

        public static string FormatDateRange(List<DateTime> dates)
        {
            if (dates.Count == 0) return string.Empty;
            DateTime first = dates[0];
            DateTime last = dates[^1];
            return first == last
                ? $"{first.Month}/{first.Day}"
                : $"{first.Month}/{first.Day}–{last.Month}/{last.Day}";
        }

        public static string FormatShortDates(List<DateTime> dates, string separator = "、")
        {
            return string.Join(separator, dates.Select(d => $"{d.Month}/{d.Day}"));
        }

        public static string FormatAlmanacItems(IEnumerable<string> items, int maxCount, string emptyFallback, string separator = " · ")
        {
            var cleaned = items
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Take(maxCount)
                .ToList();

            return cleaned.Count == 0 ? emptyFallback : string.Join(separator, cleaned);
        }

        public static string GetRegionDisplayName(HolidayRegion region) => region switch
        {
            HolidayRegion.HongKong => Loc.Get("Widget_Region_HK", "香港特别行政区"),
            HolidayRegion.Macau => Loc.Get("Widget_Region_MO", "澳门特别行政区"),
            HolidayRegion.Taiwan => Loc.Get("Widget_Region_TW", "台湾、澎湖、金门、马祖"),
            _ => Loc.Get("Widget_Region_CN", "中国大陆"),
        };

        /// <summary>
        /// 月历小组件格子里显示紧凑副标签（不超过 2-3 字，避免 7 列网格换行溢出）。
        /// </summary>
        public static string FormatCompactCellLabel(Day cell)
        {
            if (cell.IsHoliday)
            {
                string holidayBadge = Loc.Get("Widget_Badge_Holiday", "休");
                if (!string.IsNullOrWhiteSpace(cell.HolidayName))
                {
                    string clean = cell.HolidayName.Replace("节", "").Replace("節", "").Trim();
                    if (clean.Length is >= 1 and <= 2) return clean;
                }
                return holidayBadge;
            }

            if (cell.IsWorkdayOverride)
                return Loc.Get("Widget_Badge_Workday", "班");

            string lunar = cell.LunarDay ?? string.Empty;
            return lunar.Length > 3 ? lunar.Substring(0, 3) : lunar;
        }
    }
}
