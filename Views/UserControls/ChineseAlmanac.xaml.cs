using CalendarWinUI3.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CalendarWinUI3.Views.UserControls
{
    public sealed partial class ChineseAlmanac : UserControl
    {
        public ChineseAlmanac()
        {
            InitializeComponent();
        }

        private void OpenAlmanacBtn_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is ChineseDay day && App.M_Window is MainWindow mainWindow)
            {
                mainWindow.NavigateToAlmanac(day.Date);
            }
        }
    }
}
