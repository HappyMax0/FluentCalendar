using CalendarWinUI3.Models;
using CalendarWinUI3.Views.Helpers;
using Microsoft.UI;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.UI;

namespace CalendarWinUI3.Views.Converter
{
    public class BoolToForegroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            if (value is bool isToday && isToday)
            {
                return ThemeHelper.GetThemeBrush(
                    "TextOnAccentFillColorPrimaryBrush",
                    Colors.White,
                    Colors.Black);
            }

            return ThemeHelper.GetThemeBrush(
                "TextFillColorPrimaryBrush",
                Color.FromArgb(228, 0, 0, 0),
                Colors.White);
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 根据日期状态（今日/休假/补班/周末/普通）和当前深浅主题返回公历数字或农历文本的前景色。
    /// ConverterParameter="Lunar" 时返回农历行颜色，否则返回公历日数字颜色。
    /// </summary>
    public class DayCellForegroundConverter : IValueConverter
    {
        private static readonly SolidColorBrush LightHolidayGreen = new(Color.FromArgb(255, 22, 163, 74));
        private static readonly SolidColorBrush DarkHolidayGreen = new(Color.FromArgb(255, 74, 222, 128));
        private static readonly SolidColorBrush LightWorkdayRed = new(Color.FromArgb(255, 220, 38, 38));
        private static readonly SolidColorBrush DarkWorkdayRed = new(Color.FromArgb(255, 248, 113, 113));
        private static readonly SolidColorBrush LightWeekend = new(Color.FromArgb(255, 217, 70, 56));
        private static readonly SolidColorBrush DarkWeekend = new(Color.FromArgb(255, 248, 113, 113));

        public object Convert(object value, Type targetType, object parameter, string language)
        {
            bool isLunar = string.Equals(parameter as string, "Lunar", StringComparison.OrdinalIgnoreCase);
            bool isDark = ThemeHelper.IsDarkTheme();

            if (value is Day day)
            {
                if (!isLunar && day.IsToday)
                {
                    return ThemeHelper.GetThemeBrush(
                        "TextOnAccentFillColorPrimaryBrush",
                        Colors.White,
                        Colors.Black);
                }

                if (day.IsHoliday) return isDark ? DarkHolidayGreen : LightHolidayGreen;
                if (day.IsWorkdayOverride) return isDark ? DarkWorkdayRed : LightWorkdayRed;

                if (isLunar && day.IsSpecialLunarLabel)
                {
                    return ThemeHelper.GetThemeBrush(
                        "AccentTextFillColorPrimaryBrush",
                        Color.FromArgb(255, 0, 62, 146),
                        Color.FromArgb(255, 153, 235, 255));
                }

                if (day.IsWeekend) return isDark ? DarkWeekend : LightWeekend;
            }

            if (isLunar)
            {
                return ThemeHelper.GetThemeBrush(
                    "TextFillColorSecondaryBrush",
                    Color.FromArgb(158, 0, 0, 0),
                    Color.FromArgb(197, 255, 255, 255));
            }

            return ThemeHelper.GetThemeBrush(
                "TextFillColorPrimaryBrush",
                Color.FromArgb(228, 0, 0, 0),
                Colors.White);
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            throw new NotImplementedException();
        }
    }
}
