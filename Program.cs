using CalendarWinUI3.Widgets;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;
using System.Linq;
using System.Threading;
using Windows.ApplicationModel.Activation;
using Windows.Globalization;
using Windows.Storage;

#nullable enable

namespace CalendarWinUI3
{
    public static class Program
    {
        private const string MainInstanceKey = "FluentCalendar_MainInstance";

        [STAThread]
        public static void Main(string[] args)
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            // 1. 被 Windows 11 小组件宿主以进程外 COM 服务器方式拉起（无窗口后台运行）
            if (args != null && args.Any(a => a.Contains("RegisterProcessAsComServer", StringComparison.OrdinalIgnoreCase)))
            {
                ApplySavedLanguage();

                if (ComServerHelper.RegisterWidgetProvider(() => new FluentCalendarWidgetProvider()))
                {
                    try
                    {
                        FluentCalendarWidgetProvider.GetEmptyWidgetListEvent().WaitOne();
                    }
                    finally
                    {
                        ComServerHelper.UnregisterWidgetProvider();
                    }
                }

                return;
            }

            // 2. 正常应用启动或通过 fluentcalendar:// 协议从桌面小组件跳转启动
            if (TryRedirectToExistingInstance())
            {
                return;
            }

            Application.Start(_ =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                new App();
            });
        }

        private static bool TryRedirectToExistingInstance()
        {
            try
            {
                var currentArgs = AppInstance.GetCurrent().GetActivatedEventArgs();
                var mainInstance = AppInstance.FindOrRegisterForKey(MainInstanceKey);

                if (!mainInstance.IsCurrent)
                {
                    mainInstance.RedirectActivationToAsync(currentArgs).AsTask().GetAwaiter().GetResult();
                    return true;
                }

                mainInstance.Activated += OnMainInstanceActivated;
            }
            catch (Exception)
            {
                // 非打包调试环境等场景下安全回退为常规启动
            }

            return false;
        }

        private static void OnMainInstanceActivated(object? sender, AppActivationArguments args)
        {
            if (App.M_Window is not MainWindow mainWindow) return;

            Uri? protocolUri = args.Kind == ExtendedActivationKind.Protocol && args.Data is IProtocolActivatedEventArgs protocolArgs
                ? protocolArgs.Uri
                : null;

            mainWindow.dispatcherQueue?.TryEnqueue(() =>
            {
                mainWindow.Activate();
                if (protocolUri != null)
                {
                    mainWindow.HandleProtocolUri(protocolUri);
                }
            });
        }

        private static void ApplySavedLanguage()
        {
            try
            {
                var lang = ApplicationData.Current.LocalSettings.Values["AppLanguage"] as string;
                if (!string.IsNullOrEmpty(lang) && lang != "auto")
                {
                    ApplicationLanguages.PrimaryLanguageOverride = lang;
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
