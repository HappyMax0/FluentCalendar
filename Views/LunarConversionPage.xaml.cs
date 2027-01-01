using CalendarWinUI3.Models.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;

namespace CalendarWinUI3.Views
{
    public sealed partial class LunarConversionPage : Page
    {
        private static readonly string[] LunarMonthNames =
        {
            "正月", "二月", "三月", "四月", "五月", "六月",
            "七月", "八月", "九月", "十月", "冬月", "腊月"
        };

        private static readonly string[] LunarDayNames =
        {
            "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
        };

        private bool _isSyncing;
        private DateTime _currentGregorian = DateTime.Today;
        private int _lunarYear;
        private int _lunarMonth;
        private bool _isLeapMonth;
        private int _lunarDay;

        public LunarConversionPage()
        {
            InitializeComponent();

            for (int m = 1; m <= 12; m++)
                LunarMonthComboBox.Items.Add(LunarMonthNames[m - 1]);

            Loaded += LunarConversionPage_Loaded;
            Unloaded += (s, e) => HolidayProvider.Changed -= OnHolidayChanged;
        }

        private void OnHolidayChanged()
        {
            DispatcherQueue.TryEnqueue(UpdateSummaryAndBadges);
        }

        private void LunarConversionPage_Loaded(object sender, RoutedEventArgs e)
        {
            HolidayProvider.Changed += OnHolidayChanged;
            SyncFromGregorian(DateTime.Today);
        }

        private void SyncFromGregorian(DateTime date)
        {
            _isSyncing = true;
            try
            {
                _currentGregorian = date.Date;
                GregorianPicker.Date = new DateTimeOffset(_currentGregorian);

                var (ly, lm, isLeap, ld) = Helper.SolarToLunar(_currentGregorian);
                _lunarYear = Math.Clamp(ly, 1901, 2099);
                _lunarMonth = Math.Clamp(lm, 1, 12);
                _isLeapMonth = isLeap;
                _lunarDay = ld;

                ApplyLunarControls();
                UpdateSummaryAndBadges();
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void SyncFromLunar(int year, int month, bool isLeap, int day)
        {
            _isSyncing = true;
            try
            {
                _lunarYear = Math.Clamp(year, 1901, 2099);
                _lunarMonth = Math.Clamp(month, 1, 12);

                int leapMonthOfYear = Helper.GetLeapMonthOfLunarYear(_lunarYear);
                _isLeapMonth = isLeap && leapMonthOfYear == _lunarMonth;

                int maxDay = Helper.GetLunarMonthDayCount(_lunarYear, _lunarMonth, _isLeapMonth);
                _lunarDay = Math.Clamp(day, 1, maxDay);

                ApplyLunarControls();

                DateTime? solar = Helper.LunarToSolar(_lunarYear, _lunarMonth, _isLeapMonth, _lunarDay);
                if (solar.HasValue)
                {
                    _currentGregorian = solar.Value;
                    GregorianPicker.Date = new DateTimeOffset(_currentGregorian);
                }

                UpdateSummaryAndBadges();
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private void ApplyLunarControls()
        {
            LunarYearBox.Value = _lunarYear;
            LunarMonthComboBox.SelectedIndex = _lunarMonth - 1;

            int leapMonthOfYear = Helper.GetLeapMonthOfLunarYear(_lunarYear);
            if (leapMonthOfYear == _lunarMonth)
            {
                LeapMonthPanel.Visibility = Visibility.Visible;
                LeapMonthLabel.Text = string.Format(Loc.Get("Conversion_LeapMonthLabel", "闰月（闰{0}）"), LunarMonthNames[_lunarMonth - 1]);
                LeapMonthSwitch.IsOn = _isLeapMonth;
            }
            else
            {
                LeapMonthPanel.Visibility = Visibility.Collapsed;
                LeapMonthSwitch.IsOn = false;
            }

            int dayCount = Helper.GetLunarMonthDayCount(_lunarYear, _lunarMonth, _isLeapMonth);
            if (LunarDayComboBox.Items.Count != dayCount)
            {
                LunarDayComboBox.Items.Clear();
                for (int d = 1; d <= dayCount; d++)
                    LunarDayComboBox.Items.Add(LunarDayNames[d - 1]);
            }

            LunarDayComboBox.SelectedIndex = Math.Clamp(_lunarDay - 1, 0, dayCount - 1);
        }

        private void UpdateSummaryAndBadges()
        {
            Helper.UpdateRocYearBadge(gregorianRocYearBadge, gregorianRocYearText, GregorianPicker.Date);

            string weekday = Helper.GetWeekdayShortName(_currentGregorian.DayOfWeek);
            string baseSolar = $"{_currentGregorian.Year}年{_currentGregorian.Month}月{_currentGregorian.Day}日";
            SummarySolarText.Text = $"{Helper.AppendRocYear(baseSolar, _currentGregorian.Year)} · {string.Format(Loc.Get("Weekday_ShortPrefix", "周{0}"), weekday)}";

            var almanac = Helper.GetChineseDay(_currentGregorian, DateTime.Today);
            SummaryLunarText.Text = $"{almanac.SixtyCycle}（{almanac.ZodiacBadge}） · {almanac.LunarDay}";
        }

        private void GregorianPicker_DateChanged(object sender, DatePickerValueChangedEventArgs e)
        {
            if (_isSyncing) return;
            SyncFromGregorian(e.NewDate.Date);
        }

        private void LunarYearBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (_isSyncing || double.IsNaN(args.NewValue)) return;
            SyncFromLunar((int)Math.Round(args.NewValue), _lunarMonth, _isLeapMonth, _lunarDay);
        }

        private void LunarMonthComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSyncing || LunarMonthComboBox.SelectedIndex < 0) return;
            SyncFromLunar(_lunarYear, LunarMonthComboBox.SelectedIndex + 1, false, _lunarDay);
        }

        private void LeapMonthSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_isSyncing) return;
            SyncFromLunar(_lunarYear, _lunarMonth, LeapMonthSwitch.IsOn, _lunarDay);
        }

        private void LunarDayComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSyncing || LunarDayComboBox.SelectedIndex < 0) return;
            SyncFromLunar(_lunarYear, _lunarMonth, _isLeapMonth, LunarDayComboBox.SelectedIndex + 1);
        }

        private void JumpCalendarBtn_Click(object sender, RoutedEventArgs e)
        {
            if (App.M_Window is MainWindow mainWindow)
                mainWindow.NavigateToCalendar(_currentGregorian);
        }

        private void JumpAlmanacBtn_Click(object sender, RoutedEventArgs e)
        {
            if (App.M_Window is MainWindow mainWindow)
                mainWindow.NavigateToAlmanac(_currentGregorian);
        }
    }
}
