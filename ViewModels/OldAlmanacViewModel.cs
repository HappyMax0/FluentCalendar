using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CalendarWinUI3.ViewModels
{
    public class OldAlmanacViewModel : INotifyPropertyChanged
    {
        public bool IsUpdatingDateFromCode { get; set; }

        private DateTimeOffset _selectedDay = DateTime.Now;
        public DateTimeOffset SelectedDay
        {
            get => _selectedDay;
            set => SetField(ref _selectedDay, value);
        }

        private string _solarDate;
        public string SolarDate
        {
            get => _solarDate;
            set => SetField(ref _solarDate, value);
        }

        private string _lunarDate;
        public string LunarDate
        {
            get => _lunarDate;
            set => SetField(ref _lunarDate, value);
        }

        private string _sixtyCycleDate;
        public string SixtyCycleDate
        {
            get => _sixtyCycleDate;
            set => SetField(ref _sixtyCycleDate, value);
        }

        private string _yearPillar;
        public string YearPillar
        {
            get => _yearPillar;
            set => SetField(ref _yearPillar, value);
        }

        private string _monthPillar;
        public string MonthPillar
        {
            get => _monthPillar;
            set => SetField(ref _monthPillar, value);
        }

        private string _dayPillar;
        public string DayPillar
        {
            get => _dayPillar;
            set => SetField(ref _dayPillar, value);
        }

        private string _constellation;
        public string Constellation
        {
            get => _constellation;
            set => SetField(ref _constellation, value);
        }

        private string _solarTerms;
        public string SolarTerms
        {
            get => _solarTerms;
            set => SetField(ref _solarTerms, value);
        }

        private string _lunarFestival;
        public string LunarFestival
        {
            get => _lunarFestival;
            set => SetField(ref _lunarFestival, value);
        }

        private string _solarFestival;
        public string SolarFestival
        {
            get => _solarFestival;
            set => SetField(ref _solarFestival, value);
        }

        private string _plumRainDay;
        public string PlumRainDay
        {
            get => _plumRainDay;
            set => SetField(ref _plumRainDay, value);
        }

        private string _dogDay;
        public string DogDay
        {
            get => _dogDay;
            set => SetField(ref _dogDay, value);
        }

        private string _nineDay;
        public string NineDay
        {
            get => _nineDay;
            set => SetField(ref _nineDay, value);
        }

        private List<string> _recommendList = new();
        public List<string> RecommendList
        {
            get => _recommendList;
            set { if (SetField(ref _recommendList, value)) { OnPropertyChanged(nameof(HasRecommends)); OnPropertyChanged(nameof(HasNoRecommends)); } }
        }
        public bool HasRecommends => _recommendList != null && _recommendList.Count > 0;
        public bool HasNoRecommends => !HasRecommends;

        private List<string> _avoidList = new();
        public List<string> AvoidList
        {
            get => _avoidList;
            set { if (SetField(ref _avoidList, value)) { OnPropertyChanged(nameof(HasAvoids)); OnPropertyChanged(nameof(HasNoAvoids)); } }
        }
        public bool HasAvoids => _avoidList != null && _avoidList.Count > 0;
        public bool HasNoAvoids => !HasAvoids;

        private string _recommends;
        public string Recommends
        {
            get => _recommends;
            set => SetField(ref _recommends, value);
        }

        private string _avoids;
        public string Avoids
        {
            get => _avoids;
            set => SetField(ref _avoids, value);
        }

        private string _goodGods;
        public string GoodGods
        {
            get => _goodGods;
            set => SetField(ref _goodGods, value);
        }

        private string _badGods;
        public string BadGods
        {
            get => _badGods;
            set => SetField(ref _badGods, value);
        }

        private string _pengZu;
        public string PengZu
        {
            get => _pengZu;
            set => SetField(ref _pengZu, value);
        }

        private string _fetusDay;
        public string FetusDay
        {
            get => _fetusDay;
            set => SetField(ref _fetusDay, value);
        }

        private string _fiveElements;
        public string FiveElements
        {
            get => _fiveElements;
            set => SetField(ref _fiveElements, value);
        }

        private string _nineStar;
        public string NineStar
        {
            get => _nineStar;
            set => SetField(ref _nineStar, value);
        }

        private string _duty;
        public string Duty
        {
            get => _duty;
            set => SetField(ref _duty, value);
        }

        private string _twentyEightStar;
        public string TwentyEightStar
        {
            get => _twentyEightStar;
            set => SetField(ref _twentyEightStar, value);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
