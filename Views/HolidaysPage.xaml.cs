using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CalendarWinUI3.Views
{
    public sealed partial class HolidaysPage : Page
    {
        public HolidaysPage()
        {
            InitializeComponent();

            regionComboBox.SelectedItem = regionComboBox.Items
                .Cast<ComboBoxItem>()
                .FirstOrDefault(item => item.Tag.ToString() == HolidayProvider.Region.ToCode());

            Loaded += (s, e) => HolidayProvider.Changed += OnHolidayDataChanged;
            Unloaded += (s, e) => HolidayProvider.Changed -= OnHolidayDataChanged;
        }

        private void OnHolidayDataChanged()
        {
            // 数据加载完成 / 地区切换后重新生成列表
            DispatcherQueue.TryEnqueue(() =>
            {
                int year = GetSelectedYear();
                Helper.UpdateRocYearBadge(rocYearBadge, rocYearText, datePicker.Date);
                getHolidayDatas(year);
                getSolarTerm(year);
            });
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            datePicker.Date = DateTime.Now;
            int year = datePicker.Date.Year;
            Helper.UpdateRocYearBadge(rocYearBadge, rocYearText, datePicker.Date);
            _ = HolidayProvider.GetHolidayData(year);
            getHolidayDatas(year);
            getSolarTerm(year);
        }

        private void datePicker_DateChanged(object sender, DatePickerValueChangedEventArgs e)
        {
            if (e.NewDate.Year != e.OldDate.Year)
            {
                Helper.UpdateRocYearBadge(rocYearBadge, rocYearText, e.NewDate);
                _ = HolidayProvider.GetHolidayData(e.NewDate.Year);
                getHolidayDatas(e.NewDate.Year);
                getSolarTerm(e.NewDate.Year);
            }
        }

        private void prevYearBtn_Click(object sender, RoutedEventArgs e)
        {
            int targetYear = Math.Max(datePicker.MinYear.Year, GetSelectedYear() - 1);
            datePicker.Date = new DateTimeOffset(targetYear, 1, 1, 0, 0, 0, DateTimeOffset.Now.Offset);
        }

        private void nextYearBtn_Click(object sender, RoutedEventArgs e)
        {
            int targetYear = Math.Min(datePicker.MaxYear.Year, GetSelectedYear() + 1);
            datePicker.Date = new DateTimeOffset(targetYear, 1, 1, 0, 0, 0, DateTimeOffset.Now.Offset);
        }

        private void regionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (regionComboBox.SelectedItem is ComboBoxItem item)
            {
                HolidayProvider.SetRegion(HolidayRegionExtensions.FromCode(item.Tag.ToString()));
                int year = GetSelectedYear();
                Helper.UpdateRocYearBadge(rocYearBadge, rocYearText, datePicker.Date);
                _ = HolidayProvider.GetHolidayData(year);
                getHolidayDatas(year);
                getSolarTerm(year);
            }
        }

        private void HolidayDateChip_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is DateTime date && App.M_Window is MainWindow mainWindow)
            {
                mainWindow.NavigateToCalendar(date);
            }
        }

        private void solarTermsLV_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is SolarTermDay term && App.M_Window is MainWindow mainWindow)
            {
                mainWindow.NavigateToCalendar(term.Date);
            }
        }

        private int GetSelectedYear()
        {
            return datePicker.Date.Year > 1601 ? datePicker.Date.Year : DateTime.Now.Year;
        }

        private void getHolidayDatas(int year)
        {
            var holidays = new List<Holiday>();
            DateTime today = DateTime.Today;

            var holidayData = HolidayProvider.GetLoadedOrFallback(year);
            if (holidayData != null && holidayData.Days != null)
            {
                foreach (var item in holidayData.Days)
                {
                    var holiday = holidays.FirstOrDefault(x => x.Name == item.Name);
                    if (holiday == null)
                    {
                        holiday = new Holiday { Name = item.Name };
                        holidays.Add(holiday);
                    }

                    var dateItem = new HolidayDateItem
                    {
                        Date = item.Date,
                        DisplayText = Helper.AppendRocYear(item.Date.ToString("yyyy/MM/dd"), item.Date.Year),
                    };

                    if (item.IsOffDay)
                        holiday.Holidays.Add(dateItem);
                    else
                        holiday.Workdays.Add(dateItem);
                }

                string offHeaderFmt = Loc.Get("Holiday_OffDaysCount", "放假（{0}天）");
                string workHeaderFmt = Loc.Get("Holiday_WorkDaysCount", "补班（{0}天）");
                string countdownFuture = Loc.Get("Holiday_Countdown_Future", "还有 {0} 天");
                string countdownToday = Loc.Get("Holiday_Countdown_Today", "就是今天");
                string countdownPast = Loc.Get("Holiday_Countdown_Past", "已过 {0} 天");

                foreach (var h in holidays)
                {
                    h.Holidays.Sort((a, b) => a.Date.CompareTo(b.Date));
                    h.Workdays.Sort((a, b) => a.Date.CompareTo(b.Date));
                    h.OffDaysHeader = string.Format(offHeaderFmt, h.HolidayCount);
                    h.WorkDaysHeader = string.Format(workHeaderFmt, h.WorkdayCount);
                    h.FirstOffDay = h.Holidays.FirstOrDefault()?.Date;

                    if (h.FirstOffDay is DateTime target)
                    {
                        int diff = (int)(target.Date - today).TotalDays;
                        h.IsUpcoming = diff >= 0;
                        h.CountdownText = diff == 0
                            ? countdownToday
                            : diff > 0
                                ? string.Format(countdownFuture, diff)
                                : string.Format(countdownPast, -diff);
                    }
                }
            }

            holidayItemsControl.ItemsSource = holidays;

            bool isLoading = HolidayProvider.IsLoading(year);
            loadingCard.Visibility = isLoading && holidays.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            emptyCard.Visibility = !isLoading && holidays.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (emptyCard.Visibility == Visibility.Visible)
            {
                string yearText = Helper.AppendRocYear(year.ToString(), year);
                emptyText.Text = string.Format(Loc.Get("Holiday_Empty", "暂无 {0} 年节假日数据"), yearText);
            }
        }

        private void getSolarTerm(int year)
        {
            solarTermsLV.ItemsSource = Helper.GetSolarTermsForYear(year);
        }
    }
}
