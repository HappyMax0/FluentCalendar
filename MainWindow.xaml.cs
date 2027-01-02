using CalendarWinUI3.Models;
using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.Views;
using CalendarWinUI3.Views.Helpers;
using CalendarWinUI3.Views.Styles;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using Windows.Storage;
using Windows.UI.ViewManagement;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace CalendarWinUI3
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private UISettings _settings;
        public Microsoft.UI.Dispatching.DispatcherQueue dispatcherQueue;
        public Frame ContentFrame;

        public ObservableCollection<Subscription> Subscriptions { get; set; } = new ObservableCollection<Subscription>();

        private bool _suppressNavSelection;

        public void NavigateToCalendar(DateTime date)
        {
            SelectNavItemByTag("Calendar");
            contentFrame.Navigate(typeof(MainPage), date, new DrillInNavigationTransitionInfo());
        }

        public void NavigateToAlmanac(DateTime date)
        {
            SelectNavItemByTag("OldAlmanac");
            contentFrame.Navigate(typeof(OldAlmanacPage), date, new DrillInNavigationTransitionInfo());
        }

        public void NavigateToHolidays()
        {
            SelectNavItemByTag("Holidays");
            contentFrame.Navigate(typeof(HolidaysPage), null, new DrillInNavigationTransitionInfo());
        }

        /// <summary>
        /// 处理来自 Windows 11 小组件的 fluentcalendar:// 深层链接导航。
        /// 支持：fluentcalendar://calendar?date=yyyy-MM-dd、fluentcalendar://almanac?date=yyyy-MM-dd、fluentcalendar://holidays
        /// </summary>
        public void HandleProtocolUri(Uri uri)
        {
            if (uri == null || !string.Equals(uri.Scheme, "fluentcalendar", StringComparison.OrdinalIgnoreCase))
                return;

            string host = (uri.Host ?? string.Empty).ToLowerInvariant();
            DateTime targetDate = DateTime.Today;

            string query = uri.Query?.TrimStart('?') ?? string.Empty;
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && string.Equals(pair.Substring(0, eq), "date", StringComparison.OrdinalIgnoreCase))
                {
                    string val = Uri.UnescapeDataString(pair.Substring(eq + 1));
                    if (DateTime.TryParseExact(val, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed))
                        targetDate = parsed;
                }
            }

            switch (host)
            {
                case "almanac":
                    NavigateToAlmanac(targetDate);
                    break;
                case "holidays":
                    NavigateToHolidays();
                    break;
                default:
                    NavigateToCalendar(targetDate);
                    break;
            }
        }

        private void NavSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;

            string text = sender.Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                sender.ItemsSource = null;
                return;
            }

            sender.ItemsSource = CalendarSearchService.Search(text);
        }

        private void NavSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            if (args.SelectedItem is SearchResultItem item && !item.IsPlaceholder)
            {
                sender.Text = item.Title;
            }
        }

        private void NavSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            SearchResultItem selected = args.ChosenSuggestion as SearchResultItem;
            if (selected == null && !string.IsNullOrWhiteSpace(args.QueryText))
            {
                var matches = CalendarSearchService.Search(args.QueryText);
                selected = matches.FirstOrDefault(m => !m.IsPlaceholder);
            }

            if (selected == null || selected.IsPlaceholder) return;

            ExecuteSearchResult(selected);

            sender.Text = string.Empty;
            sender.ItemsSource = null;

            // 窄/紧凑模式下选中搜索结果后自动收起覆盖抽屉
            if (navigationView.IsPaneOpen && navigationView.DisplayMode != NavigationViewDisplayMode.Expanded)
            {
                navigationView.IsPaneOpen = false;
            }
        }

        private void ExecuteSearchResult(SearchResultItem item)
        {
            switch (item.Kind)
            {
                case SearchResultKind.AlmanacDate when item.TargetDate.HasValue:
                    NavigateToAlmanac(item.TargetDate.Value);
                    break;

                case SearchResultKind.Date:
                case SearchResultKind.Holiday:
                case SearchResultKind.SolarTerm:
                case SearchResultKind.Festival:
                case SearchResultKind.Event:
                    if (item.TargetDate.HasValue)
                        NavigateToCalendar(item.TargetDate.Value);
                    break;

                case SearchResultKind.Navigation:
                    switch (item.NavigationTag)
                    {
                        case "OldAlmanac":
                            SelectNavItemByTag("OldAlmanac");
                            NavView_Navigate(typeof(OldAlmanacPage), new DrillInNavigationTransitionInfo());
                            break;
                        case "Holidays":
                            SelectNavItemByTag("Holidays");
                            NavView_Navigate(typeof(HolidaysPage), new DrillInNavigationTransitionInfo());
                            break;
                        case "IntervalCalculate":
                            SelectNavItemByTag("Toolbox");
                            NavView_Navigate(typeof(IntervalCalculatePage), new DrillInNavigationTransitionInfo());
                            break;
                        case "LunarConversion":
                            SelectNavItemByTag("Toolbox");
                            NavView_Navigate(typeof(LunarConversionPage), new DrillInNavigationTransitionInfo());
                            break;
                        case "Settings":
                            _suppressNavSelection = true;
                            try { navigationView.SelectedItem = navigationView.SettingsItem; }
                            finally { _suppressNavSelection = false; }
                            NavView_Navigate(typeof(SettingsPage), new DrillInNavigationTransitionInfo());
                            break;
                    }
                    break;
            }
        }

        private void SelectNavItemByTag(string tag)
        {
            _suppressNavSelection = true;
            try
            {
                var item = navigationView.MenuItems
                    .OfType<NavigationViewItem>()
                    .FirstOrDefault(i => tag.Equals(i.Tag?.ToString()));
                if (item != null)
                    navigationView.SelectedItem = item;
            }
            finally
            {
                _suppressNavSelection = false;
            }
        }

        private static readonly HashSet<Type> TopLevelPages = new()
{
    typeof(MainPage),
    typeof(OldAlmanacPage),
    typeof(HolidaysPage),
    typeof(ToolboxPage),
    typeof(SettingsPage)
};

        public MainWindow()
        {
            this.InitializeComponent();

            ContentFrame = contentFrame;

            dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

            this.ExtendsContentIntoTitleBar = true;
            this.SetTitleBar(AppTitleBar);

            navigationView.Loaded += (s, e) => UpdateAppTitleBarMargin();
            this.SizeChanged += (s, e) => UpdateAppTitleBarMargin();

            _settings = new UISettings();
            _settings.ColorValuesChanged += _settings_ColorValuesChanged; // cannot use FrameworkElement.ActualThemeChanged event because the triggerTitleBarRepaint workaround no longer works

            if (Application.Current.RequestedTheme == ApplicationTheme.Dark)
            {
                TitleBarHelper.SetCaptionButtonColors(this, Colors.White);
            }
            else
            {
                TitleBarHelper.SetCaptionButtonColors(this, Colors.Black);
            }

            contentFrame.Navigated += ContentFrame_Navigated;
        }

        private void ContentFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            var pageType = e.SourcePageType;
            if (TopLevelPages.Contains(pageType)) 
            {
                navigationView.IsBackEnabled = false;
            }
            else
            {
                navigationView.IsBackEnabled = ContentFrame.CanGoBack;
            }
        }


        // this handles updating the caption button colors correctly when indows system theme is changed
        // while the app is open
        private void _settings_ColorValuesChanged(UISettings sender, object args)
        {
            // This calls comes off-thread, hence we will need to dispatch it to current app's thread
            dispatcherQueue.TryEnqueue(() =>
            {
                _ = TitleBarHelper.ApplySystemThemeToCaptionButtons(this);
            });
        }

        private void navigationView_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
        {
            UpdateAppTitleBarMargin();
        }

        private void UpdateAppTitleBarMargin()
        {
            if (AppTitleBar == null || navigationView == null) return;

            double compactWidth = navigationView.CompactPaneLength > 0 ? navigationView.CompactPaneLength : 48;
            bool backVisible = navigationView.IsBackButtonVisible != NavigationViewBackButtonVisible.Collapsed;

            double leftMargin = navigationView.DisplayMode == NavigationViewDisplayMode.Minimal
                ? (backVisible ? compactWidth * 2 : compactWidth)
                : (backVisible ? compactWidth : 0);

            double rightMargin = 138;
            try
            {
                double scale = AppTitleBar.XamlRoot?.RasterizationScale ?? 1.0;
                if (scale > 0 && this.AppWindow?.TitleBar?.RightInset > 0)
                {
                    rightMargin = this.AppWindow.TitleBar.RightInset / scale;
                }
            }
            catch (Exception)
            {
            }

            AppTitleBar.Margin = new Thickness(leftMargin, 0, rightMargin, 0);
        }

        private void navigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (_suppressNavSelection) return;

            if (args.IsSettingsSelected)
            {
                NavView_Navigate(typeof(SettingsPage), args.RecommendedNavigationTransitionInfo);
            }
            else
            {
                if (args.SelectedItem != null && args.SelectedItem is NavigationViewItem navigationViewItem && navigationViewItem.Tag != null)
                {
                    if (navigationViewItem.Tag.Equals("Calendar"))
                    {
                        NavView_Navigate(typeof(MainPage), args.RecommendedNavigationTransitionInfo);

                    }
                  
                }
            }
        }

        private void navigationView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (args.IsSettingsInvoked == true)
            {
                NavView_Navigate(typeof(SettingsPage), args.RecommendedNavigationTransitionInfo);
            }
            else if (args.InvokedItemContainer != null && args.InvokedItemContainer.Tag != null)
            {
                if("Calendar".Equals(args.InvokedItemContainer.Tag))
                {
                    NavView_Navigate(typeof(MainPage), args.RecommendedNavigationTransitionInfo);
                }
                else if ("OldAlmanac".Equals(args.InvokedItemContainer.Tag))
                {
                    NavView_Navigate(typeof(OldAlmanacPage), args.RecommendedNavigationTransitionInfo);
                }
                else if ("Holidays".Equals(args.InvokedItemContainer.Tag))
                {
                    NavView_Navigate(typeof(HolidaysPage), args.RecommendedNavigationTransitionInfo);
                }
                else if ("Toolbox".Equals(args.InvokedItemContainer.Tag))
                {
                    NavView_Navigate(typeof(ToolboxPage), args.RecommendedNavigationTransitionInfo);
                }
            }
        }

        private void NavView_Navigate(
    Type navPageType,
    NavigationTransitionInfo transitionInfo)
        {
           
            // Only navigate if the selected page isn't currently loaded.
            if (navPageType is not null)
            {
                contentFrame.Navigate(navPageType, null, transitionInfo);
            }
        }

        private void navigationView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
        {
            TryGoBack();
        }

        private bool TryGoBack()
        {
            if (!contentFrame.CanGoBack)
                return false;

            // Don't go back if the nav pane is overlayed.
            if (navigationView.IsPaneOpen &&
                (navigationView.DisplayMode == NavigationViewDisplayMode.Compact ||
                 navigationView.DisplayMode == NavigationViewDisplayMode.Minimal))
                return false;

            contentFrame.GoBack();
            return true;
        }
    }
}
