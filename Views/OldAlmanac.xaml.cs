using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;

namespace CalendarWinUI3.Views;

public sealed partial class OldAlmanac : Page
{
    public OldAlmanacViewModel ViewModel { get; set; }

    public OldAlmanac()
    {
        InitializeComponent();
        Loaded += (s, e) => HolidayProvider.Changed += OnHolidayChanged;
        Unloaded += (s, e) => HolidayProvider.Changed -= OnHolidayChanged;
    }

    private void OnHolidayChanged()
    {
        DispatcherQueue.TryEnqueue(Populate);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (e.Parameter is OldAlmanacViewModel oldAlmanacViewModel)
        {
            ViewModel = oldAlmanacViewModel;
            Populate();
            this.Bindings.Update();
        }
    }

    private void Populate()
    {
        if (ViewModel == null) return;

        var selectedDay = ViewModel.SelectedDay;
        var date = new DateTime(selectedDay.Year, selectedDay.Month, selectedDay.Day);
        var chineseDay = Helper.GetChineseDay(date, DateTime.Today, DayOfWeek.Monday, false);

        string weekday = Helper.GetWeekdayShortName(date.DayOfWeek);
        string solarBase = $"{chineseDay.YearNo}年{chineseDay.MonthNo}月{chineseDay.DayNo}日";
        ViewModel.SolarDate = $"{Helper.AppendRocYear(solarBase, chineseDay.YearNo)}  ·  {string.Format(Loc.Get("Weekday_ShortPrefix", "周{0}"), weekday)}";

        ViewModel.LunarDate = chineseDay.LunarDay;
        ViewModel.SixtyCycleDate = chineseDay.SixtyCycle;
        ViewModel.YearPillar = $"{chineseDay.SixtyCycleYear} ({chineseDay.Zodiac})";
        ViewModel.MonthPillar = chineseDay.SixtyCycleMonth;
        ViewModel.DayPillar = chineseDay.SixtyCycleDay;

        ViewModel.Constellation = chineseDay.Constellation;
        ViewModel.SolarTerms = string.IsNullOrEmpty(chineseDay.SolarTerms)
            ? null
            : $"{Loc.Get("Almanac_SolarTerm", "节气")} · {chineseDay.SolarTerms}";
        ViewModel.LunarFestival = chineseDay.LunarFestival;
        ViewModel.SolarFestival = chineseDay.SolarFestival;
        ViewModel.PlumRainDay = chineseDay.PlumRainDay;
        ViewModel.DogDay = chineseDay.DogDay;
        ViewModel.NineDay = chineseDay.NineDay;

        ViewModel.RecommendList = chineseDay.RecommendList;
        ViewModel.AvoidList = chineseDay.AvoidList;
        ViewModel.Recommends = chineseDay.Recommends;
        ViewModel.Avoids = chineseDay.Avoids;

        string none = Loc.Get("Almanac_NoneValue", "无");
        ViewModel.GoodGods = string.IsNullOrWhiteSpace(chineseDay.GoodGods) ? none : chineseDay.GoodGods;
        ViewModel.BadGods = string.IsNullOrWhiteSpace(chineseDay.BadGods) ? none : chineseDay.BadGods;
        ViewModel.PengZu = chineseDay.PengZu;
        ViewModel.FetusDay = chineseDay.FetusDay;
        ViewModel.FiveElements = chineseDay.FiveElements;
        ViewModel.NineStar = chineseDay.NineStar;
        ViewModel.Duty = string.IsNullOrWhiteSpace(chineseDay.Duty)
            ? none
            : string.Format(Loc.Get("Almanac_DutyFormat", "{0}执位"), chineseDay.Duty);
        ViewModel.TwentyEightStar = chineseDay.TwentyEightStar;
    }
}
