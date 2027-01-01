using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CalendarWinUI3.Models
{
    public class Time : INotifyPropertyChanged
    {
        public DateTime StartTime
        {
            get => _StartTime;
            set
            {
                _StartTime = value;
                OnPropertyChanged();
            }
        }
        private DateTime _StartTime;

        public string Summary
        {
            get => _Summary;
            set
            {
                _Summary = value;
                OnPropertyChanged();
            }
        }
        private string _Summary;

        public string Description
        {
            get => _Description;
            set
            {
                _Description = value;
                OnPropertyChanged();
            }
        }
        private string _Description;

        /// <summary>
        /// 事件来源，例如 "Microsoft"、"Google"、"ICS"，节假日为空
        /// </summary>
        public string Source { get; set; }

        public string CalendarName { get; set; }

        public string Location { get; set; }

        public bool HasLocation => !string.IsNullOrWhiteSpace(Location);

        public string TimeLineText { get; set; }

        public bool IsAllDay { get; set; }

        public DateTime EndTime { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        public override string ToString()
        {
            return $"{StartTime} {Summary}";
        }
    }
}
