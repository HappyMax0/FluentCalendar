using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.UI;

namespace CalendarWinUI3.Models
{
    public class SolarTermDay
    {
        public DateTime Date { get; set; }
        public string Name { get; set; }
        public int Index { get; set; }

        /// <summary>0=春, 1=夏, 2=秋, 3=冬</summary>
        public int SeasonIndex { get; set; }

        public bool IsUpcoming { get; set; }

        public string SeasonLabel { get; set; }

        public string FormattedDate { get; set; }

        public string ShortDateText => $"{Date.Month}/{Date.Day}";

        public SolidColorBrush SeasonAccentBrush => new SolidColorBrush(SeasonIndex switch
        {
            0 => Color.FromArgb(255, 46, 158, 91),   // Spring Green
            1 => Color.FromArgb(255, 232, 106, 51),  // Summer Orange
            2 => Color.FromArgb(255, 201, 138, 28),  // Autumn Amber
            _ => Color.FromArgb(255, 58, 130, 216),  // Winter Blue
        });

        public SolidColorBrush SeasonSoftBrush => new SolidColorBrush(SeasonIndex switch
        {
            0 => Color.FromArgb(36, 46, 158, 91),
            1 => Color.FromArgb(36, 232, 106, 51),
            2 => Color.FromArgb(36, 201, 138, 28),
            _ => Color.FromArgb(36, 58, 130, 216),
        });
    }
}
