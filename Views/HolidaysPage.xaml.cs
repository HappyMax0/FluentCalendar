using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using tyme.solar;
using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace CalendarWinUI3.Views
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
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

        private void regionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (regionComboBox.SelectedItem is ComboBoxItem item)
            {
                // 切换后 HolidayProvider 会清空数据并触发 Changed，列表随之刷新
                HolidayProvider.SetRegion(HolidayRegionExtensions.FromCode(item.Tag.ToString()));
                int year = GetSelectedYear();
                Helper.UpdateRocYearBadge(rocYearBadge, rocYearText, datePicker.Date);
                _ = HolidayProvider.GetHolidayData(year);
                getSolarTerm(year);
            }
        }

        private int GetSelectedYear()
        {
            return datePicker.Date.Year > 1601 ? datePicker.Date.Year : DateTime.Now.Year;
        }

        private void getHolidayDatas(int year)
        {
            List<Holiday> holidays = new List<Holiday>();
           
            var holidayData = HolidayProvider.HolidayDatas.FirstOrDefault(x => x.Year == year);
            if (holidayData != null)
            {
                foreach (var item in holidayData.Days)
                {
                    var holiday = holidays.FirstOrDefault(x => x.Name == item.Name);
                    if (holiday == null)
                    {
                        holiday = new Holiday();
                        holiday.Name = item.Name;
                        holidays.Add(holiday);
                    }

                    if (item.IsOffDay)
                    {
                        //放假
                        holiday.Holidays.Add(Helper.AppendRocYear(item.Date.ToString("yyyy/MM/dd"), item.Date.Year));
                    }
                    else
                    {
                        //上班
                        holiday.Workdays.Add(Helper.AppendRocYear(item.Date.ToString("yyyy/MM/dd"), item.Date.Year));
                    }
                }
            }

            holidayTreeView.ItemsSource = holidays;
        }

        private void getSolarTerm(int year)
        {
            ObservableCollection<Models.SolarTermDay> solarTermDays = new ObservableCollection<Models.SolarTermDay>();

            for (int i = 0; i < 24; i++)
            {
                Models.SolarTermDay termDay = new Models.SolarTermDay();
                SolarTerm term = SolarTerm.FromIndex(year, i);
                SolarDay d = term.GetSolarDay();
                termDay.Name = term.GetName();
                termDay.Date = new DateTime(d.Year, d.Month, d.Day);
                solarTermDays.Add(termDay);
            }

            solarTermsLV.ItemsSource = solarTermDays;
        }

        public Visibility SetHeaderVisbility(List<String> list)
        {
            return list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
