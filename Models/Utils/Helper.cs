using CalendarWinUI3.Models.Accounts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using tyme.culture;
using tyme.festival;
using tyme.lunar;
using tyme.sixtycycle;
using tyme.solar;
using String = System.String;

namespace CalendarWinUI3.Models.Utils
{
    public static class Helper
    {
        private static readonly Regex ChineseDigitRegex = new("[一二三四五六七八九十零〇两]+", RegexOptions.Compiled);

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
        /// 当地区为台湾、澎湖、金门、马祖时，在公元日期/年份文本后附带民国纪年。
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

        public static string GetWeekdayShortName(DayOfWeek dow) => dow switch
        {
            DayOfWeek.Sunday => Loc.Get("Week_Sunday", "日"),
            DayOfWeek.Monday => Loc.Get("Week_Monday", "一"),
            DayOfWeek.Tuesday => Loc.Get("Week_Tuesday", "二"),
            DayOfWeek.Wednesday => Loc.Get("Week_Wednesday", "三"),
            DayOfWeek.Thursday => Loc.Get("Week_Thursday", "四"),
            DayOfWeek.Friday => Loc.Get("Week_Friday", "五"),
            _ => Loc.Get("Week_Saturday", "六"),
        };

        /// <summary>
        /// 构建 42 格（6×7）月视图日期数据，使用 tyme4net 计算农历、节气、传统节日与现代节日。
        /// 优先级：农历节日 > 当日节气 > 公历节日 > 农历初一月份名 > 农历日名。
        /// </summary>
        public static List<Day> GetDayList(DateTimeOffset time, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            var dayList = new List<Day>(42);
            int currentMonth = time.Month;
            int currentYear = time.Year;
            DateTime today = DateTime.Today;

            DateTime firstDayOfCurrentMonth = new DateTime(currentYear, currentMonth, 1);
            int daysToFirstDay = ((int)firstDayOfCurrentMonth.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
            DateTime gridStart = firstDayOfCurrentMonth.AddDays(-daysToFirstDay);

            var gregorian = new GregorianCalendar();

            for (int index = 0; index < 42; index++)
            {
                DateTime dateTime = gridStart.AddDays(index);
                SolarDay solarDay = SolarDay.FromYmd(dateTime.Year, dateTime.Month, dateTime.Day);
                LunarDay lunarDay = solarDay.GetLunarDay();

                string lunarFestival = lunarDay.Festival?.GetName();
                string exactTerm = GetExactSolarTermName(solarDay);
                string solarFestival = GetCleanSolarFestivalName(solarDay);

                string lunarLabel;
                bool isSpecial;
                if (!string.IsNullOrEmpty(lunarFestival))
                {
                    lunarLabel = lunarFestival;
                    isSpecial = true;
                }
                else if (!string.IsNullOrEmpty(exactTerm))
                {
                    lunarLabel = exactTerm;
                    isSpecial = true;
                }
                else if (!string.IsNullOrEmpty(solarFestival))
                {
                    lunarLabel = solarFestival;
                    isSpecial = true;
                }
                else if (lunarDay.Day == 1)
                {
                    lunarLabel = lunarDay.LunarMonth.GetName();
                    isSpecial = true;
                }
                else
                {
                    lunarLabel = lunarDay.GetName();
                    isSpecial = false;
                }

                int weekNo = gregorian.GetWeekOfYear(dateTime, CalendarWeekRule.FirstDay, firstDayOfWeek);
                bool showWeekNo = (dateTime.DayOfWeek == firstDayOfWeek) && isShowWeekNo;
                bool isCurrentMonth = dateTime.Year == currentYear && dateTime.Month == currentMonth;
                bool isToday = dateTime.Date == today;

                var singleDay = new Day(dateTime.Year, dateTime.Month, dateTime.Day)
                {
                    Week = dateTime.DayOfWeek,
                    WeekNo = weekNo,
                    ShowWeekNo = showWeekNo,
                    IsToday = isToday,
                    IsCurrentMonth = isCurrentMonth,
                    LunarYear = lunarDay.Year,
                    LunarMonth = lunarDay.Month,
                    LunarDay = lunarLabel,
                    IsSpecialLunarLabel = isSpecial,
                };

                ApplyHolidayInfo(singleDay, dateTime);
                dayList.Add(singleDay);
            }

            return dayList;
        }

        /// <summary>
        /// 把当天的法定节假日/调休信息，以及已同步账户/ICS 订阅的日程，填充到日历格子上。
        /// </summary>
        private static void ApplyHolidayInfo(Day singleDay, DateTime dateTime)
        {
            var holidayDay = HolidayProvider.GetHolidayDay(dateTime);
            if (holidayDay != null)
            {
                singleDay.IsHoliday = holidayDay.IsOffDay;
                singleDay.IsWorkdayOverride = !holidayDay.IsOffDay && !string.IsNullOrEmpty(holidayDay.Name);
                singleDay.HolidayName = holidayDay.Name;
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

            string source = syncedEvent.Provider switch
            {
                AccountProviderType.Microsoft => "Microsoft",
                AccountProviderType.Google => "Google",
                _ => "ICS",
            };

            string sourceDisplay = string.IsNullOrWhiteSpace(syncedEvent.CalendarName)
                ? source
                : $"{source} · {syncedEvent.CalendarName}";

            string timeLine = $"{timeText} · {sourceDisplay}";

            string desc = timeText;
            if (!string.IsNullOrWhiteSpace(syncedEvent.Location))
                desc += " · " + syncedEvent.Location;
            desc += "\n" + sourceDisplay;

            return new Time()
            {
                Summary = string.IsNullOrWhiteSpace(syncedEvent.Title) ? Loc.Get("Event_Untitled", "(无标题)") : syncedEvent.Title,
                Description = desc,
                TimeLineText = timeLine,
                StartTime = syncedEvent.Start,
                EndTime = syncedEvent.End,
                IsAllDay = syncedEvent.IsAllDay,
                Location = syncedEvent.Location,
                Source = source,
                CalendarName = syncedEvent.CalendarName,
            };
        }

        public static List<ChineseDay> GetChineseDays(DateTimeOffset time, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            DateTime today = DateTime.Today;

            int offset = ((int)time.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
            DateTime startDay = time.Date.AddDays(-offset);

            var weekList = new List<ChineseDay>(7);
            for (int i = 0; i < 7; i++)
            {
                var weekDate = startDay.AddDays(i);
                weekList.Add(GetChineseDay(weekDate, today, firstDayOfWeek, isShowWeekNo));
            }

            return weekList;
        }

        public static ChineseDay GetChineseDay(DateTime weekDate, DateTime today, DayOfWeek firstDayOfWeek = DayOfWeek.Sunday, bool isShowWeekNo = false)
        {
            int weeks = new GregorianCalendar().GetWeekOfYear(
                weekDate,
                CalendarWeekRule.FirstDay,
                firstDayOfWeek);

            bool showWeekNo = (weekDate.DayOfWeek == firstDayOfWeek) && isShowWeekNo;

            var chineseDay = new ChineseDay()
            {
                WeekNo = weekDate.DayOfWeek,
                DayNo = weekDate.Day,
                Weeks = weeks,
                ShowWeekNo = showWeekNo,
                IsToday = weekDate.Date == today.Date,
                YearNo = weekDate.Year,
                MonthNo = weekDate.Month,
                Events = new(),
                SyncedEvents = new(),
            };

            var holidayDay = HolidayProvider.GetHolidayDay(weekDate);
            if (holidayDay != null)
            {
                chineseDay.HolidayName = holidayDay.Name;
                chineseDay.IsHolidayOffDay = holidayDay.IsOffDay;
                chineseDay.HolidayStatusText = holidayDay.IsOffDay
                    ? Loc.Get("Holiday_DayOff", "放假")
                    : Loc.Get("Holiday_MakeupWork", "补班");

                chineseDay.Events.Add(new Time()
                {
                    Summary = holidayDay.Name,
                    Description = chineseDay.HolidayStatusText,
                    IsAllDay = true,
                    StartTime = weekDate.Date,
                    EndTime = weekDate.Date.AddDays(1),
                });
            }

            // 已同步账户(Microsoft / Google)与 ICS 订阅的日程
            foreach (var syncedEvent in CalendarSyncService.GetEvents(weekDate))
            {
                var t = ToTime(syncedEvent);
                chineseDay.Events.Add(t);
                chineseDay.SyncedEvents.Add(t);
            }

            // 公历与农历黄历（tyme4net）
            SolarDay solarDay = SolarDay.FromYmd(chineseDay.YearNo, chineseDay.MonthNo, chineseDay.DayNo);
            LunarDay lunarDay = solarDay.GetLunarDay();
            LunarMonth lunarMonth = lunarDay.LunarMonth;
            LunarYear lunarYear = lunarMonth.LunarYear;

            SolarFestival solarFestival = solarDay.Festival;
            if (solarFestival != null)
                chineseDay.SolarFestival = solarFestival.GetName();

            LunarFestival lunarFestival = lunarDay.Festival;
            if (lunarFestival != null)
                chineseDay.LunarFestival = lunarFestival.GetName();

            List<Taboo> recommends = lunarDay.Recommends;
            List<Taboo> avoids = lunarDay.Avoids;

            chineseDay.RecommendList = recommends.Select(x => x.GetName()).ToList();
            chineseDay.AvoidList = avoids.Select(x => x.GetName()).ToList();
            chineseDay.Recommends = string.Join("、", chineseDay.RecommendList);
            chineseDay.Avoids = string.Join("、", chineseDay.AvoidList);

            chineseDay.SolarDay = AppendRocYear($"{solarDay.Year}/{solarDay.Month}/{solarDay.Day}", solarDay.Year);

            // 干支与生肖
            SixtyCycleDay sixtyCycleDay = solarDay.GetSixtyCycleDay();
            SixtyCycle daySixtyCycle = lunarDay.SixtyCycle;
            chineseDay.SixtyCycle = sixtyCycleDay.ToString();
            chineseDay.SixtyCycleYear = sixtyCycleDay.Year.GetName();
            chineseDay.SixtyCycleMonth = sixtyCycleDay.Month.GetName();
            chineseDay.SixtyCycleDay = sixtyCycleDay.GetName();
            chineseDay.Zodiac = lunarYear.SixtyCycle.EarthBranch.GetZodiac().GetName();
            chineseDay.ZodiacBadge = string.Format(Loc.Get("Almanac_Zodiac", "属{0}"), chineseDay.Zodiac);

            chineseDay.LunarDay = $"{lunarMonth.GetName()} {lunarDay.GetName()}";
            chineseDay.Constellation = solarDay.Constellation.ToString();
            chineseDay.PlumRainDay = solarDay.PlumRainDay?.ToString();
            chineseDay.DogDay = solarDay.DogDay?.ToString();
            chineseDay.NineDay = solarDay.NineDay?.ToString();

            string exactTerm = GetExactSolarTermName(solarDay);
            chineseDay.IsExactSolarTermDay = !string.IsNullOrEmpty(exactTerm);
            chineseDay.SolarTerms = exactTerm ?? solarDay.Term.GetName();

            var goodGods = new List<string>();
            var badGods = new List<string>();
            foreach (God god in lunarDay.Gods)
            {
                if ("吉".Equals(god.Luck.GetName()))
                    goodGods.Add(god.GetName());
                else
                    badGods.Add(god.GetName());
            }

            chineseDay.GoodGods = string.Join("、", goodGods);
            chineseDay.BadGods = string.Join("、", badGods);

            var pengZu = daySixtyCycle.PengZu;
            chineseDay.PengZu = $"{pengZu.PengZuHeavenStem}  {pengZu.PengZuEarthBranch}";
            chineseDay.FetusDay = lunarDay.FetusDay.ToString();

            // 扩展老黄历信息：五行纳音、日九星、十二建星、二十八宿
            chineseDay.FiveElements = daySixtyCycle.Sound.GetName();
            chineseDay.NineStar = lunarDay.NineStar.ToString();
            chineseDay.Duty = lunarDay.Duty.GetName();
            chineseDay.TwentyEightStar = lunarDay.TwentyEightStar.ToString();

            return chineseDay;
        }

        /// <summary>
        /// 获取指定公历年份内实际落在该年的全部二十四节气，按时间先后排序。
        /// </summary>
        public static List<SolarTermDay> GetSolarTermsForYear(int year)
        {
            var seen = new Dictionary<string, SolarTermDay>();
            DateTime today = DateTime.Today;

            string[] seasonLabels =
            {
                Loc.Get("Season_Spring", "春"),
                Loc.Get("Season_Summer", "夏"),
                Loc.Get("Season_Autumn", "秋"),
                Loc.Get("Season_Winter", "冬"),
            };

            foreach (int y in new[] { year - 1, year, year + 1 })
            {
                for (int i = 0; i < 24; i++)
                {
                    SolarTerm term = SolarTerm.FromIndex(y, i);
                    SolarDay sd = term.GetSolarDay();
                    if (sd.Year != year) continue;

                    var date = new DateTime(sd.Year, sd.Month, sd.Day);
                    string key = $"{term.GetName()}_{date:yyyyMMdd}";
                    if (!seen.ContainsKey(key))
                    {
                        int season = sd.Month switch
                        {
                            2 or 3 or 4 => 0,
                            5 or 6 or 7 => 1,
                            8 or 9 or 10 => 2,
                            _ => 3,
                        };
                        seen[key] = new SolarTermDay
                        {
                            Name = term.GetName(),
                            Date = date,
                            Index = i,
                            SeasonIndex = season,
                            SeasonLabel = seasonLabels[season],
                            FormattedDate = AppendRocYear(date.ToString("yyyy-MM-dd"), date.Year),
                        };
                    }
                }
            }

            var list = seen.Values.OrderBy(x => x.Date).ToList();
            var upcoming = list.FirstOrDefault(x => x.Date >= today);
            if (upcoming != null) upcoming.IsUpcoming = true;
            return list;
        }

        #region 农历换算与日期计算辅助

        public static int GetLeapMonthOfLunarYear(int lunarYear)
        {
            try
            {
                return LunarYear.FromYear(lunarYear).LeapMonth;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static int GetLunarMonthDayCount(int lunarYear, int month, bool isLeap)
        {
            try
            {
                int signedMonth = isLeap ? -month : month;
                return LunarMonth.FromYm(lunarYear, signedMonth).DayCount;
            }
            catch (Exception)
            {
                return 29;
            }
        }

        public static DateTime? LunarToSolar(int lunarYear, int month, bool isLeap, int day)
        {
            try
            {
                int maxDays = GetLunarMonthDayCount(lunarYear, month, isLeap);
                int safeDay = Math.Clamp(day, 1, maxDays);
                int signedMonth = isLeap ? -month : month;
                SolarDay solar = LunarDay.FromYmd(lunarYear, signedMonth, safeDay).GetSolarDay();
                return new DateTime(solar.Year, solar.Month, solar.Day);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static (int Year, int Month, bool IsLeap, int Day) SolarToLunar(DateTime date)
        {
            LunarDay lunar = SolarDay.FromYmd(date.Year, date.Month, date.Day).GetLunarDay();
            LunarMonth lunarMonth = lunar.LunarMonth;
            return (lunar.Year, lunarMonth.Month, lunarMonth.IsLeap, lunar.Day);
        }

        public static long CountWeekdaysBetween(DateTime start, DateTime end)
        {
            DateTime from = start.Date <= end.Date ? start.Date : end.Date;
            DateTime to = start.Date <= end.Date ? end.Date : start.Date;
            long totalDays = (long)(to - from).TotalDays;
            if (totalDays <= 0) return 0;

            long fullWeeks = totalDays / 7;
            int remainder = (int)(totalDays % 7);
            long weekdays = fullWeeks * 5;
            DateTime cursor = from.AddDays(fullWeeks * 7);
            for (int i = 0; i < remainder; i++)
            {
                if (cursor.DayOfWeek != DayOfWeek.Saturday && cursor.DayOfWeek != DayOfWeek.Sunday)
                    weekdays++;
                cursor = cursor.AddDays(1);
            }

            return weekdays;
        }

        #endregion

        public static Day GetDay(DateTimeOffset time)
        {
            Day day = new Day
            {
                YearNo = time.Year,
                MonthNo = time.Month,
                DayNo = time.Day,
                Week = time.DayOfWeek,
            };

            List<Time> timeList = new List<Time>();
            DateTime dateTime = new DateTime(time.Year, time.Month, time.Day);
            for (int i = 0; i < 24; i++)
                timeList.Add(new Time() { StartTime = dateTime.AddHours(i), Description = String.Empty });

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

        private static string GetExactSolarTermName(SolarDay solarDay)
        {
            SolarTerm term = solarDay.Term;
            SolarDay termSolar = term.GetSolarDay();
            if (termSolar.Year == solarDay.Year && termSolar.Month == solarDay.Month && termSolar.Day == solarDay.Day)
                return term.GetName();
            return null;
        }

        private static string GetCleanSolarFestivalName(SolarDay solarDay)
        {
            SolarFestival solarFestival = solarDay.Festival;
            if (solarFestival == null) return string.Empty;

            string name = solarFestival.GetName();
            string cleaned = ChineseDigitRegex.Replace(name, string.Empty).Trim();
            return string.IsNullOrEmpty(cleaned) ? name : cleaned;
        }

        public static string ConvertToLunarDate(DateTime date)
        {
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            LunarDay lunarDay = solarDay.GetLunarDay();
            return $"农历{lunarDay.Year}年{lunarDay.LunarMonth.GetName()}{lunarDay.GetName()}";
        }

        public static string ConvertToLunarDay(int day)
        {
            string[] chineseDays = { "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十", "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十", "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十" };
            return day >= 1 && day <= chineseDays.Length ? chineseDays[day - 1] : string.Empty;
        }

        public static string GetLunarFestival(DateTime date)
        {
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            return solarDay.GetLunarDay().Festival?.GetName() ?? string.Empty;
        }

        public static string GetSolarFestival(DateTime date)
        {
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            return GetCleanSolarFestivalName(solarDay);
        }
    }
}
