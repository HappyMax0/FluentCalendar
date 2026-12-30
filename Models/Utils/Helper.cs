using CalendarWinUI3.Models.Accounts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using tyme.culture;
using tyme.culture.plumrain;
using tyme.festival;
using tyme.lunar;
using tyme.sixtycycle;
using tyme.solar;
using Calendar = Windows.Globalization.Calendar;
using String = System.String;

namespace CalendarWinUI3.Models.Utils
{
    public static class Helper
    {
        public static bool ShowRocYear => HolidayProvider.Region == HolidayRegion.Taiwan;

        /// <summary>
        /// 格式化民国纪年（1912 年为民国 1 年，1911 年为民国前 1 年）。
        /// </summary>
        public static string FormatRocYear(int year)
        {
            int rocYear = year - 1911;
            return rocYear >= 1
                ? string.Format(Loc.Get("Holiday_RocYear", "民國 {0} 年"), rocYear)
                : string.Format(Loc.Get("Holiday_BeforeRocYear", "民國前 {0} 年"), 1 - rocYear);
        }

        /// <summary>
        /// 当地区为台澎金马时，在公元日期/年份文本后附带民国纪年。
        /// </summary>
        public static string AppendRocYear(string text, int year)
        {
            if (!ShowRocYear) return text;
            return string.Format(Loc.Get("Date_WithRocYear", "{0}（{1}）"), text, FormatRocYear(year));
        }

        /// <summary>
        /// 更新日期选择器旁边的民国纪年徽章。
        /// </summary>
        public static void UpdateRocYearBadge(FrameworkElement badge, Microsoft.UI.Xaml.Controls.TextBlock textBlock, DateTimeOffset? date)
        {
            if (badge == null || textBlock == null) return;

            if (ShowRocYear)
            {
                int year = date.HasValue && date.Value.Year > 1601 ? date.Value.Year : DateTime.Now.Year;
                textBlock.Text = FormatRocYear(year);
                badge.Visibility = Visibility.Visible;
            }
            else
            {
                badge.Visibility = Visibility.Collapsed;
            }
        }

        public static List<Day> GetDayList(DateTimeOffset time, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            List<Day> dayList = new List<Day>();

            int currentMonth = time.Month;
            int currentYear = time.Year;
            int daysInCurrentMonth = DateTime.DaysInMonth(currentYear, currentMonth);
            DateTime today = DateTime.Today;

            //当前月的第一天
            DateTime firstDayOfCurrentMonth = new DateTime(currentYear, currentMonth, 1);
            DayOfWeek startDayOfWeek = firstDayOfCurrentMonth.DayOfWeek;

            // 计算需要补齐的上一月天数
            int daysToFirstDay = ((int)startDayOfWeek - (int)firstDayOfWeek + 7) % 7;
            int previousMonth = currentMonth == 1 ? 12 : currentMonth - 1;
            int previousYear = currentMonth == 1 ? currentYear - 1 : currentYear;
            int daysInPreviousMonth = DateTime.DaysInMonth(previousYear, previousMonth);

            // 上一月补齐天数
            for (int i = daysInPreviousMonth - daysToFirstDay + 1; i <= daysInPreviousMonth; i++)
            {
                Calendar cal = new Calendar();
                cal.SetDateTime(new DateTime(previousYear, previousMonth, i));
                DateTime dateTime = cal.GetDateTime().DateTime;
                ChineseLunisolarCalendar chineseCalendar = new();
                int lunarYear = chineseCalendar.GetYear(dateTime);
                int lunarMonth = chineseCalendar.GetMonth(dateTime);
                int lunarDay = chineseCalendar.GetDayOfMonth(dateTime);
                string lunarDayStr = string.Empty;
                string lunarFestival = Helper.GetLunarFestival(dateTime);
                string solarFestival = Helper.GetSolarFestival(dateTime);
                if (!string.IsNullOrEmpty(lunarFestival))
                    lunarDayStr = lunarFestival;
                else if(!string.IsNullOrEmpty(solarFestival))
                    lunarDayStr = solarFestival;
                else
                    lunarDayStr = Helper.ConvertToLunarDay(lunarDay);

                int weekNo = new GregorianCalendar().GetWeekOfYear(
            dateTime,
            CalendarWeekRule.FirstDay, // 定义一年第一周的规则
            firstDayOfWeek          // 定义每周的第一天
        );

                var showWeekNo = (dateTime.DayOfWeek == firstDayOfWeek) && isShowWeekNo;

                var singleDay = new Day(dateTime.Year, dateTime.Month, dateTime.Day) { WeekNo = weekNo, ShowWeekNo = showWeekNo, LunarDay = lunarDayStr };

                ApplyHolidayInfo(singleDay, dateTime);

                dayList.Add(singleDay);
            }

            // 当前月
            for (int day = 1; day <= daysInCurrentMonth; day++)
            {
                var dateTime = new DateTime(currentYear, currentMonth, day);

                DayOfWeek week = dateTime.DayOfWeek;

                bool isToday = day == today.Day && currentMonth == today.Month;

                // 创建农历日历实例
                ChineseLunisolarCalendar chineseCalendar = new();
                int lunarYear = chineseCalendar.GetYear(dateTime);
                int lunarMonth = chineseCalendar.GetMonth(dateTime);
                int lunarDay = chineseCalendar.GetDayOfMonth(dateTime);

                string lunarDayStr = string.Empty;
                string lunarFestival = Helper.GetLunarFestival(dateTime);
                string solarFestival = Helper.GetSolarFestival(dateTime);
                if (!string.IsNullOrEmpty(lunarFestival))
                    lunarDayStr = lunarFestival;
                else if (!string.IsNullOrEmpty(solarFestival))
                    lunarDayStr = solarFestival;
                else
                    lunarDayStr = Helper.ConvertToLunarDay(lunarDay);

                int weekNo = new GregorianCalendar().GetWeekOfYear(
         dateTime,
         CalendarWeekRule.FirstDay, // 定义一年第一周的规则
         firstDayOfWeek          // 定义每周的第一天
     );

                var showWeekNo = (dateTime.DayOfWeek == firstDayOfWeek) && isShowWeekNo;

                var singleDay = new Day(currentYear, currentMonth, day) { Week = week, WeekNo = weekNo, ShowWeekNo = showWeekNo, IsToday = isToday, IsCurrentMonth = true, LunarDay = lunarDayStr };

                ApplyHolidayInfo(singleDay, dateTime);

                dayList.Add(singleDay);
            }

            // 下一月补齐天数（确保总共 42 天）
            int nextMonth = currentMonth == 12 ? 1 : currentMonth + 1;
            int nextYear = currentMonth == 12 ? currentYear + 1 : currentYear;
            int remainingDays = 42 - dayList.Count;

            for (int i = 1; i <= remainingDays; i++)
            {
                DateTime dateTime = new DateTime(nextYear, nextMonth, i);
                ChineseLunisolarCalendar chineseCalendar = new();
                int lunarYear = chineseCalendar.GetYear(dateTime);
                int lunarMonth = chineseCalendar.GetMonth(dateTime);
                int lunarDay = chineseCalendar.GetDayOfMonth(dateTime);
                string str = chineseCalendar.ToString();

                string lunarDayStr = string.Empty;
                string lunarFestival = Helper.GetLunarFestival(dateTime);
                string solarFestival = Helper.GetSolarFestival(dateTime);
                if (!string.IsNullOrEmpty(lunarFestival))
                    lunarDayStr = lunarFestival;
                else if (!string.IsNullOrEmpty(solarFestival))
                    lunarDayStr = solarFestival;
                else
                    lunarDayStr = Helper.ConvertToLunarDay(lunarDay);

                int weekNo = new GregorianCalendar().GetWeekOfYear(
        dateTime,
        CalendarWeekRule.FirstDay, // 定义一年第一周的规则
        firstDayOfWeek          // 定义每周的第一天
    );

                var showWeekNo = (dateTime.DayOfWeek == firstDayOfWeek) && isShowWeekNo;

                Day singleDay = new Day(dateTime.Year, dateTime.Month, dateTime.Day) { WeekNo = weekNo, ShowWeekNo = showWeekNo, LunarDay = lunarDayStr };

                ApplyHolidayInfo(singleDay, dateTime);

                dayList.Add(singleDay);
            }

            return dayList;
        }


        /// <summary>
        /// 把当天的法定节假日/调休信息，以及已同步账户的日程，填充到日历格子上。
        /// </summary>
        private static void ApplyHolidayInfo(Day singleDay, DateTime dateTime)
        {
            var holidayDay = HolidayProvider.GetHolidayDay(dateTime);
            if (holidayDay != null)
            {
                singleDay.IsHoliday = holidayDay.IsOffDay;
                singleDay.IsWorkdayOverride = !holidayDay.IsOffDay && !string.IsNullOrEmpty(holidayDay.Name);
                singleDay.EventList.Add(new Time() { Summary = holidayDay.Name });
            }

            var syncedEvents = CalendarSyncService.GetEvents(dateTime);
            if (syncedEvents.Count > 0)
            {
                singleDay.HasSyncedEvents = true;
                foreach (var syncedEvent in syncedEvents)
                    singleDay.EventList.Add(ToTime(syncedEvent));
            }
        }

        public static Time ToTime(SyncedEvent syncedEvent)
        {
            string timeText = syncedEvent.IsAllDay
                ? Loc.Get("Event_AllDay", "全天")
                : $"{syncedEvent.Start:HH:mm} – {syncedEvent.End:HH:mm}";

            if (!string.IsNullOrWhiteSpace(syncedEvent.Location))
                timeText += " · " + syncedEvent.Location;

            string source = syncedEvent.Provider == AccountProviderType.Microsoft ? "Microsoft" : "Google";
            if (!string.IsNullOrWhiteSpace(syncedEvent.CalendarName))
                source += " · " + syncedEvent.CalendarName;

            return new Time()
            {
                Summary = string.IsNullOrWhiteSpace(syncedEvent.Title) ? Loc.Get("Event_Untitled", "(无标题)") : syncedEvent.Title,
                Description = timeText + "\n" + source,
                StartTime = syncedEvent.Start,
                EndTime = syncedEvent.End,
                IsAllDay = syncedEvent.IsAllDay,
                Location = syncedEvent.Location,
                Source = syncedEvent.Provider.ToString(),
            };
        }
        public static List<ChineseDay> GetChineseDays(DateTimeOffset time, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            DateTime today = DateTime.Today;

            DateTime startDay;
            if (firstDayOfWeek == DayOfWeek.Sunday)
            {
                // 计算周日的日期
                int daysToSunday = (int)time.DayOfWeek; // DayOfWeek.Sunday = 0
                startDay = time.AddDays(-daysToSunday).Date;
            }
            else
            {
                // 计算周一的日期
                int daysToMonday = (int)time.DayOfWeek - (int)DayOfWeek.Monday;
                if (daysToMonday < 0) daysToMonday += 7; // 处理周日（DayOfWeek.Sunday = 0）
                startDay = time.AddDays(-daysToMonday).Date;
            }

            // 生成一周的日期列表（周日到周六）
            List<ChineseDay> weekList = new List<ChineseDay>();
            for (int i = 0; i < 7; i++)
            {
                var weekDate = startDay.AddDays(i);

                var chineseDay = GetChineseDay(weekDate, today, firstDayOfWeek, isShowWeekNo);

                weekList.Add(chineseDay);
            }

            return weekList;
        }

        public static ChineseDay GetChineseDay(DateTime weekDate, DateTime today, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            int weeks = new GregorianCalendar().GetWeekOfYear(
           weekDate,
           CalendarWeekRule.FirstDay, // 定义一年第一周的规则
           firstDayOfWeek          // 定义每周的第一天
       );

            var showWeekNo = (weekDate.DayOfWeek == firstDayOfWeek) && isShowWeekNo;

            var chineseDay = new ChineseDay() { WeekNo = weekDate.DayOfWeek, DayNo = weekDate.Day, Weeks = weeks, ShowWeekNo = showWeekNo, IsToday = (weekDate.Day == today.Day && weekDate.Month == today.Month && weekDate.Year == today.Year) };
            chineseDay.YearNo = weekDate.Year;
            chineseDay.MonthNo = weekDate.Month;
            chineseDay.Events = new();

            var holidayDay = HolidayProvider.GetHolidayDay(weekDate);
            if (holidayDay != null)
                chineseDay.Events.Add(new Time()
                {
                    Summary = holidayDay.Name,
                    Description = holidayDay.IsOffDay ? Loc.Get("Holiday_DayOff", "放假") : Loc.Get("Holiday_MakeupWork", "补班"),
                    IsAllDay = true,
                    StartTime = weekDate.Date,
                    EndTime = weekDate.Date.AddDays(1)
                });

            // 已同步账户(Microsoft / Google)的日程
            foreach (var syncedEvent in CalendarSyncService.GetEvents(weekDate))
                chineseDay.Events.Add(ToTime(syncedEvent));


            //公历
            SolarDay solarDay = SolarDay.FromYmd(chineseDay.YearNo, chineseDay.MonthNo, chineseDay.DayNo);
            LunarDay lunarDay = solarDay.GetLunarDay();
            SolarFestival solarFestival = solarDay.Festival;
            if (solarFestival != null)
            {
                chineseDay.SolarFestival = solarFestival.GetName();
            }
            LunarFestival lunarFestival = lunarDay.Festival;
            if (lunarFestival != null)
            {
                chineseDay.LunarFestival = lunarFestival.GetName();
            }
            // 宜：嫁娶, 祭祀, 理发, 作灶, 修饰垣墙, 平治道涂, 整手足甲, 沐浴, 冠笄
            List<Taboo> recommends = lunarDay.Recommends;
            // 忌：破土, 出行, 栽种
            List<Taboo> avoids = lunarDay.Avoids;

            chineseDay.SolarDay = AppendRocYear($"{solarDay.Year}/{solarDay.Month}/{solarDay.Day}", solarDay.Year);
            //干支日期
            SixtyCycleDay sixtyCycleDay = solarDay.GetSixtyCycleDay();
            chineseDay.SixtyCycle = sixtyCycleDay.ToString();
            chineseDay.LunarDay = $"{lunarDay.LunarMonth.GetName()} {lunarDay.GetName()}";
            chineseDay.Constellation = solarDay.Constellation.ToString();
            chineseDay.PlumRainDay = solarDay.PlumRainDay == null ? null : solarDay.PlumRainDay.ToString();
            chineseDay.DogDay = solarDay.DogDay == null ? null : solarDay.DogDay.ToString();
            chineseDay.NineDay = solarDay.NineDay == null ? null : solarDay.NineDay.ToString();
            chineseDay.SolarTerms = lunarDay.GetSolarDay().Term.GetName();
            chineseDay.Recommends = string.Join("、", recommends.Select(x => x.GetName())).TrimEnd('、');
            chineseDay.Avoids = string.Join("、", avoids.Select(x => x.GetName())).TrimEnd('、');

            var gods = lunarDay.Gods;

            // 吉神宜趋
            List<God> goodGods = new List<God>();
            // 凶神宜忌
            List<God> badGods = new List<God>();

            // 遍历，根据神煞吉凶区分吉神和凶神
            foreach (God god in gods)
            {
                if ("吉".Equals(god.Luck.GetName()))
                {
                    goodGods.Add(god);
                }
                else
                {
                    badGods.Add(god);
                }
            }

            chineseDay.GoodGods = string.Join("、", goodGods.Select(x => x.GetName())).TrimEnd('、');
            chineseDay.BadGods = string.Join("、", badGods.Select(x => x.GetName())).TrimEnd('、');
            var pengZu = lunarDay.SixtyCycle.PengZu;
            chineseDay.PengZu = $"{pengZu.PengZuHeavenStem} {pengZu.PengZuEarthBranch}";
            chineseDay.FetusDay = lunarDay.FetusDay.ToString();

            return chineseDay;
        }

        public static Day GetDay(DateTimeOffset time)
        {
            Day day = new Day();

            day.YearNo = time.Year;
            day.MonthNo = time.Month;
            day.DayNo = time.Day;
            day.Week = time.DayOfWeek;

            List<Time> timeList = new List<Time>();

            DateTime dateTime = new DateTime(time.Year, time.Month, time.Day);

            for (int i = 0; i < 24; i++)
            {
                timeList.Add(new Time() { StartTime = dateTime.AddHours(i), Description = String.Empty });
            }

            day.EventList = timeList;

            return day;
        }

        // 辅助函数：查找 Visual Tree 中的子元素
        public static T FindVisualChild<T>(DependencyObject obj) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(obj, i);
                if (child != null && child is T)
                    return (T)child;
                else
                {
                    T childOfChild = FindVisualChild<T>(child);
                    if (childOfChild != null)
                        return childOfChild;
                }
            }
            return null;
        }

        public static string ConvertToLunarDate(DateTime date)
        {
            ChineseLunisolarCalendar chineseCalendar = new ChineseLunisolarCalendar();
            int year = chineseCalendar.GetYear(date);
            int month = chineseCalendar.GetMonth(date);
            int day = chineseCalendar.GetDayOfMonth(date);
            bool isLeapMonth = chineseCalendar.IsLeapMonth(year, month);
            string[] chineseMonths = { "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };
            string[] chineseDays = { "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十", "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十", "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十" };
            string lunarMonth = chineseMonths[month - 1];
            string lunarDay = chineseDays[day - 1];
            if (isLeapMonth) { lunarMonth = "闰" + lunarMonth; }
            return $"农历{year}年{lunarMonth}月{lunarDay}";
        }

        public static string ConvertToLunarDay(int day)
        {
            ChineseLunisolarCalendar chineseCalendar = new ChineseLunisolarCalendar();

            string[] chineseMonths = { "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };
            string[] chineseDays = { "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十", "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十", "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十" };

            string lunarDay = chineseDays[day - 1];

            return lunarDay;
        }

        public static string GetLunarFestival(DateTime date)
        {
            ChineseLunisolarCalendar chineseCalendar = new ChineseLunisolarCalendar();
            int year = chineseCalendar.GetYear(date);
            int month = chineseCalendar.GetMonth(date);
            int day = chineseCalendar.GetDayOfMonth(date);
            bool isLeapMonth = chineseCalendar.IsLeapMonth(year, month);
            // 农历节日判断逻辑
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            LunarFestival lunarFestival = solarDay.GetLunarDay().Festival;
            if (lunarFestival != null)
            {
                return lunarFestival.GetName();
            }
            else
            {
                return string.Empty;
            }
        }

        public static string GetSolarFestival(DateTime date)
        {
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            SolarFestival solarFestival = solarDay.Festival;
            if (solarFestival != null)
            {
                string name = solarFestival.GetName();
                string chineseNumbers = "一二三四五六七八九十零〇两";
                string pattern = $"[{chineseNumbers}]+";

                return Regex.Replace(name, pattern, "");
            }
            else
            {
                return string.Empty;
            }
        }
    }
}
