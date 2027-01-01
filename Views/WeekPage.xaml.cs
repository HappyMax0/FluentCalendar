using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Accounts;
using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Globalization;
using Windows.Storage;
using DayOfWeek = System.DayOfWeek;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace CalendarWinUI3.Views
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class WeekPage : Page
    {
        private MainViewModel viewModel;

        public WeekPage()
        {
            this.InitializeComponent();

            weekGridView.SelectionChanged += WeekGridView_SelectionChanged;
            this.ActualThemeChanged += (s, e) => Reload();

            // 节假日数据加载完成 / 地区切换 / 账户日程同步完成后刷新
            this.Loaded += (s, e) =>
            {
                HolidayProvider.Changed += OnDataChanged;
                CalendarSyncService.Changed += OnDataChanged;
            };
            this.Unloaded += (s, e) =>
            {
                HolidayProvider.Changed -= OnDataChanged;
                CalendarSyncService.Changed -= OnDataChanged;
            };
        }

        private void OnDataChanged()
        {
            DispatcherQueue.TryEnqueue(Reload);
        }

        private DayOfWeek dayOfWeek = DayOfWeek.Sunday;
        private bool isShowWeekNo;

        private void Reload()
        {
            if (viewModel == null) return;

            var time = viewModel.SelectedDay;

            // 一周可能跨年，相关年份的节假日都要加载(加载完成后会再次触发刷新)
            foreach (var year in new[] { time.Year, time.AddDays(-7).Year, time.AddDays(7).Year }.Distinct())
                _ = HolidayProvider.GetHolidayData(year);

            weekGridView.ItemsSource = Helper.GetChineseDays(time, dayOfWeek, isShowWeekNo);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is MainViewModel mainViewModel)
            {
                viewModel = mainViewModel;

                ApplicationDataContainer localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;

                dayOfWeek = DayOfWeek.Sunday;
                if (localSettings.Values["StartDay"] is string startDay && startDay == "Monday")
                {
                    dayOfWeek = DayOfWeek.Monday;
                }

                isShowWeekNo = localSettings.Values["ShowWeekNo"] is bool showWeekNo && showWeekNo;

                Reload();
            }

        }

        private void WeekGridView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is GridView gridView)
            {
                var selectedDay = gridView.SelectedValue as ChineseDay;
                if (selectedDay == null) return;
                
                viewModel.IsUpdatingDateFromCode = true;

                viewModel.SelectedDay = new DateTimeOffset(selectedDay.YearNo, selectedDay.MonthNo, selectedDay.DayNo, 0, 0, 0, TimeSpan.Zero);

                viewModel.IsUpdatingDateFromCode = false;
            }
        }
    }
}
