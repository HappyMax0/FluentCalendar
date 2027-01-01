using System;
using System.Collections.Generic;

namespace CalendarWinUI3.Models
{
    public class HolidayDateItem
    {
        public DateTime Date { get; set; }
        public string DisplayText { get; set; }
    }

    public class Holiday
    {
        public string Name { get; set; }
        public List<HolidayDateItem> Holidays { get; set; } = new List<HolidayDateItem>();
        public List<HolidayDateItem> Workdays { get; set; } = new List<HolidayDateItem>();
        public DateTime? FirstOffDay { get; set; }
        public string CountdownText { get; set; }
        public bool IsUpcoming { get; set; }
        public string OffDaysHeader { get; set; }
        public string WorkDaysHeader { get; set; }
        public int HolidayCount => Holidays.Count;
        public int WorkdayCount => Workdays.Count;
        public bool HasCountdown => !string.IsNullOrEmpty(CountdownText);
    }
}
