using CalendarWinUI3.Models.Utils;
using Microsoft.UI.Xaml.Data;
using System;

namespace CalendarWinUI3.Views.Converter
{
    public class DateConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            DateTime time = (DateTime)value;
            return Helper.AppendRocYear(time.ToString("yyyy-MM-dd"), time.Year);
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
