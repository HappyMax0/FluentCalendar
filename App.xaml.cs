using CalendarWinUI3.Views;
using CalendarWinUI3.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Reflection;
using Windows.Globalization;
using Windows.Storage;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace CalendarWinUI3
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        public static Window M_Window;

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            this.InitializeComponent();

            var lang = ApplicationData.Current.LocalSettings.Values["AppLanguage"] as string;
            if (!string.IsNullOrEmpty(lang) && lang != "auto")
            {
                ApplicationLanguages.PrimaryLanguageOverride = lang;
            }

        }

        public static TEnum GetEnum<TEnum>(string text) where TEnum : struct
        {
            if (!typeof(TEnum).GetTypeInfo().IsEnum)
            {
                throw new InvalidOperationException("Generic parameter 'TEnum' must be an enum.");
            }
            return (TEnum)Enum.Parse(typeof(TEnum), text);
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            ThemeHelper.Initialize();

            M_Window = WindowHelper.CreateWindow();
            M_Window.Activate();

            // 读取已同步账户的日程缓存，并在后台开始同步(未连接账户时什么也不做)
            CalendarWinUI3.Models.Accounts.CalendarSyncService.Start();

            var theme = ThemeHelper.GetSavedTheme();
            if (!"Default".Equals(theme))
                ThemeHelper.RootTheme = CommonHelper.GetEnum<ElementTheme>(theme);

        }

        public Frame GetRootFrame()
        {
            Frame rootFrame = new();
            MainPage rootPage = M_Window.Content as MainPage;
            if (rootPage == null)
            {
                rootPage = new MainPage();
                rootFrame = (Frame)rootPage.FindName("contentFrame");
                if (rootFrame == null)
                {
                    throw new Exception("Root frame not found");
                }
                SuspensionManager.RegisterFrame(rootFrame, "AppFrame");
                rootFrame.Language = Windows.Globalization.ApplicationLanguages.Languages[0];
                rootFrame.NavigationFailed += OnNavigationFailed;

                M_Window.Content = rootPage;
            }
            else
            {
                rootFrame = (Frame)rootPage.FindName("rootFrame");
            }

            return rootFrame;
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
        }

       
    }
}
