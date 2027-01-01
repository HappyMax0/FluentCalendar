using CalendarWinUI3.Models.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace CalendarWinUI3.Views
{
    public sealed partial class IntervalCalculatePage : Page
    {
        private DateTime _computedOffsetDate = DateTime.Today;

        public IntervalCalculatePage()
        {
            InitializeComponent();

            var today = new DateTimeOffset(DateTime.Today);
            datePicker1.Date = today;
            datePicker2.Date = today.AddDays(30);
            offsetBasePicker.Date = today;

            Loaded += (s, e) =>
            {
                HolidayProvider.Changed += OnHolidayChanged;
                RefreshAll();
            };
            Unloaded += (s, e) => HolidayProvider.Changed -= OnHolidayChanged;
        }

        private void OnHolidayChanged()
        {
            DispatcherQueue.TryEnqueue(RefreshAll);
        }

        private void RefreshAll()
        {
            UpdateIntervalResult();
            UpdateOffsetResult();
        }

        private void UpdateIntervalResult()
        {
            if (datePicker1 == null || datePicker2 == null || intervalResultText == null) return;

            Helper.UpdateRocYearBadge(rocYearBadge1, rocYearText1, datePicker1.Date);
            Helper.UpdateRocYearBadge(rocYearBadge2, rocYearText2, datePicker2.Date);

            DateTime start = datePicker1.Date.Date;
            DateTime end = datePicker2.Date.Date;
            long rawDays = (long)(end - start).TotalDays;
            long absDays = Math.Abs(rawDays);
            long weeks = absDays / 7;
            long remDays = absDays % 7;
            long weekdays = Helper.CountWeekdaysBetween(start, end);

            string dayUnit = Loc.Get("Interval_Days", "天");
            intervalResultText.Text = $"{rawDays} {dayUnit}";
            intervalBreakdownText.Text = string.Format(
                Loc.Get("Interval_Breakdown", "共 {0} 周零 {1} 天 · 含 {2} 个工作日"),
                weeks, remDays, weekdays);
        }

        private void UpdateOffsetResult()
        {
            if (offsetBasePicker == null || offsetDaysBox == null || offsetResultDateText == null) return;

            Helper.UpdateRocYearBadge(offsetRocYearBadge, offsetRocYearText, offsetBasePicker.Date);

            DateTime baseDate = offsetBasePicker.Date.Date;
            double rawVal = offsetDaysBox.Value;
            int delta = double.IsNaN(rawVal) ? 0 : (int)Math.Round(rawVal);

            try
            {
                _computedOffsetDate = baseDate.AddDays(delta);
            }
            catch (ArgumentOutOfRangeException)
            {
                _computedOffsetDate = baseDate;
            }

            string weekday = Helper.GetWeekdayShortName(_computedOffsetDate.DayOfWeek);
            string baseText = $"{_computedOffsetDate.Year}年{_computedOffsetDate.Month}月{_computedOffsetDate.Day}日";
            offsetResultDateText.Text = $"{Helper.AppendRocYear(baseText, _computedOffsetDate.Year)} · {string.Format(Loc.Get("Weekday_ShortPrefix", "周{0}"), weekday)}";

            var almanac = Helper.GetChineseDay(_computedOffsetDate, DateTime.Today);
            offsetResultLunarText.Text = $"{almanac.LunarDay} · {almanac.SixtyCycleDay}";
        }

        private void datePicker1_DateChanged(object sender, DatePickerValueChangedEventArgs e) => UpdateIntervalResult();

        private void datePicker2_DateChanged(object sender, DatePickerValueChangedEventArgs e) => UpdateIntervalResult();

        private void SwapBtn_Click(object sender, RoutedEventArgs e)
        {
            var tmp = datePicker1.Date;
            datePicker1.Date = datePicker2.Date;
            datePicker2.Date = tmp;
            UpdateIntervalResult();
        }

        private void offsetBasePicker_DateChanged(object sender, DatePickerValueChangedEventArgs e) => UpdateOffsetResult();

        private void offsetDaysBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdateOffsetResult();

        private void OffsetPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && int.TryParse(btn.Tag?.ToString(), out int preset))
            {
                offsetDaysBox.Value = preset;
                UpdateOffsetResult();
            }
        }

        private void JumpOffsetCalendarBtn_Click(object sender, RoutedEventArgs e)
        {
            if (App.M_Window is MainWindow mainWindow)
            {
                mainWindow.NavigateToCalendar(_computedOffsetDate);
            }
        }
    }
}
