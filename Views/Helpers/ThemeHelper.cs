using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.Reflection;
using Windows.Storage;
using Windows.UI;

namespace CalendarWinUI3.Views.Helpers
{
    public static class ThemeHelper
    {
        private const string SelectedAppThemeKey = "SelectedAppTheme";

        /// <summary>
        /// Gets the current actual theme of the app based on the requested theme of the
        /// root element, or if that value is Default, the requested theme of the Application.
        /// </summary>
        public static ElementTheme ActualTheme
        {
            get
            {
                foreach (Window window in WindowHelper.ActiveWindows)
                {
                    if (window.Content is FrameworkElement rootElement)
                    {
                        if (rootElement.RequestedTheme != ElementTheme.Default)
                        {
                            return rootElement.RequestedTheme;
                        }
                    }
                }

                return App.GetEnum<ElementTheme>(App.Current.RequestedTheme.ToString());
            }
        }

        /// <summary>
        /// Gets or sets (with LocalSettings persistence) the RequestedTheme of the root element.
        /// </summary>
        public static ElementTheme RootTheme
        {
            get
            {
                foreach (Window window in WindowHelper.ActiveWindows)
                {
                    if (window.Content is FrameworkElement rootElement)
                    {
                        return rootElement.RequestedTheme;
                    }
                }

                return ElementTheme.Default;
            }
            set
            {
                foreach (Window window in WindowHelper.ActiveWindows)
                {
                    if (window.Content is FrameworkElement rootElement)
                    {
                        rootElement.RequestedTheme = value;
                    }
                }

                if (NativeHelper.IsAppPackaged)
                {
                    ApplicationData.Current.LocalSettings.Values[SelectedAppThemeKey] = value.ToString();
                }
            }
        }

        public static void Initialize()
        {
            if (NativeHelper.IsAppPackaged)
            {
                string savedTheme = ApplicationData.Current.LocalSettings.Values[SelectedAppThemeKey]?.ToString();

                if (savedTheme != null)
                {
                    RootTheme = App.GetEnum<ElementTheme>(savedTheme);
                }
            }
        }

        public static string GetSavedTheme() 
        {
            if (NativeHelper.IsAppPackaged)
            {
                string savedTheme = ApplicationData.Current.LocalSettings.Values[SelectedAppThemeKey]?.ToString();

                return savedTheme;
            }

            return "Default";
        }

        public static bool IsDarkTheme()
        {
            foreach (Window window in WindowHelper.ActiveWindows)
            {
                if (window.Content is FrameworkElement rootElement)
                {
                    if (rootElement.RequestedTheme != ElementTheme.Default)
                        return rootElement.RequestedTheme == ElementTheme.Dark;
                    return rootElement.ActualTheme == ElementTheme.Dark;
                }
            }

            return Application.Current.RequestedTheme == ApplicationTheme.Dark;
        }

        /// <summary>
        /// 按当前实际主题（Dark/Light）从应用及合并资源字典中解析主题画刷，避免 Application.Current.Resources 误取浅色画刷。
        /// </summary>
        public static Brush GetThemeBrush(string resourceKey, Color lightFallback, Color darkFallback)
        {
            bool isDark = IsDarkTheme();

            if (isDark)
            {
                if (TryFindInThemeDictionaries(Application.Current.Resources, "Dark", resourceKey, out var darkBrush))
                    return darkBrush;
                if (TryFindInThemeDictionaries(Application.Current.Resources, "Default", resourceKey, out var defaultDarkBrush))
                    return defaultDarkBrush;
            }
            else
            {
                if (TryFindInThemeDictionaries(Application.Current.Resources, "Light", resourceKey, out var lightBrush))
                    return lightBrush;
            }

            return new SolidColorBrush(isDark ? darkFallback : lightFallback);
        }

        private static bool TryFindInThemeDictionaries(ResourceDictionary dict, string themeKey, string resourceKey, out Brush brush)
        {
            brush = null;
            if (dict == null) return false;

            if (dict.ThemeDictionaries.TryGetValue(themeKey, out var themeObj)
                && themeObj is ResourceDictionary themeDict
                && themeDict.TryGetValue(resourceKey, out var val))
            {
                if (val is Brush b) { brush = b; return true; }
                if (val is Color c) { brush = new SolidColorBrush(c); return true; }
            }

            foreach (var merged in dict.MergedDictionaries)
            {
                if (TryFindInThemeDictionaries(merged, themeKey, resourceKey, out brush))
                    return true;
            }

            return false;
        }
    }
}
