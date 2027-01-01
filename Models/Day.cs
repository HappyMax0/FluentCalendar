using System;
using System.Collections.Generic;

namespace CalendarWinUI3.Models
{
    public class Day
    {
        public int YearNo { get; set; }
        public int MonthNo { get; set; }
        public int DayNo { get; set; }
        public int WeekNo { get; set; }
        public bool ShowWeekNo { get; set; }

        public int LunarYear { get; set; }
        public int LunarMonth { get; set; }
        public string LunarDay { get; set; }

        /// <summary>
        /// 农历标签是否为特殊标签（传统节日、当日节气、公历节日、农历初一月份名）
        /// </summary>
        public bool IsSpecialLunarLabel { get; set; }

        public DayOfWeek Week { get; set; }

        public bool IsWeekend => Week == DayOfWeek.Saturday || Week == DayOfWeek.Sunday;

        public bool IsToday { get; set; }

        public bool IsCurrentMonth { get; set; }

        public bool IsHoliday { get; set; }

        public bool IsWorkdayOverride { get; set; }

        public string HolidayName { get; set; }

        /// <summary>
        /// 当天是否有从账户或 ICS 订阅同步来的日程
        /// </summary>
        public bool HasSyncedEvents { get; set; }

        public List<Time> EventList { get; set; } = new List<Time>();

        public DateTime Date => new DateTime(YearNo, MonthNo, DayNo);

        public Day(int year, int month, int day)
        {
            YearNo = year;
            MonthNo = month;
            DayNo = day;
            Week = new DateTime(year, month, day).DayOfWeek;
        }

        public Day()
        {
        }
    }
}
