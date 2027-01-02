using CalendarWinUI3.Models.Accounts;
using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.Views;
using CalendarWinUI3.Views.Helpers;
using CalendarWinUI3.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.AppLifecycle;
using System;
using System.Reflection;
using Windows.ApplicationModel.Activation;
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
            CalendarSyncService.Start();

            // 节假日地区或同步日程更新时自动刷新已固定的 Windows 11 小组件
            HolidayProvider.Changed += () => _ = FluentCalendarWidgetProvider.RefreshAllWidgetsAsync();
            CalendarSyncService.Changed += () => _ = FluentCalendarWidgetProvider.RefreshAllWidgetsAsync();
            _ = FluentCalendarWidgetProvider.RefreshAllWidgetsAsync();

            // 处理从 Windows 11 小组件通过 fluentcalendar:// 协议冷启动时的深层链接
            HandleInitialProtocolActivation();

            var theme = ThemeHelper.GetSavedTheme();
            if (!"Default".Equals(theme))
                ThemeHelper.RootTheme = CommonHelper.GetEnum<ElementTheme>(theme);
        }

        private static void HandleInitialProtocolActivation()
        {
            try
            {
                var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
                if (activatedArgs.Kind == ExtendedActivationKind.Protocol
                    && activatedArgs.Data is IProtocolActivatedEventArgs protocolArgs
                    && protocolArgs.Uri != null
                    && M_Window is MainWindow mainWindow)
                {
                    mainWindow.HandleProtocolUri(protocolArgs.Uri);
                }
            }
            catch (Exception)
            {
            }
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
