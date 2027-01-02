using CalendarWinUI3.Models.Accounts;
using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.Views.Helpers;
using CalendarWinUI3.Widgets;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Globalization;
using Windows.Storage;
using Windows.System;
using Windows.UI.ViewManagement;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace CalendarWinUI3.Views
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class SettingsPage : Page
    {
        public string Version
        {
            get
            {
                var version = Package.Current.Id.Version;
                return string.Format("{0}.{1}.{2}.{3}", version.Major, version.Minor, version.Build, version.Revision);
            }
        }

        public SettingsPage()
        {
            this.InitializeComponent();
            Loaded += OnSettingsPageLoaded;
            ActualThemeChanged += (s, e) => RefreshIcsSubscriptionsUI();

            ApplicationDataContainer localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
            if (localSettings.Values["ShowClockSeconds"] is bool showClockSeconds)
            {
                ShowClockSeconedSwitch.IsOn = showClockSeconds;
            }
            else
            {
                ShowClockSeconedSwitch.IsOn = true; // default value
            }

            if (localSettings.Values["StartDay"] is string startDay)
            {
                firstDayComboBox.SelectedItem = firstDayComboBox.Items.FirstOrDefault(item => ((ComboBoxItem)item).Tag.ToString() == startDay);
            }
            else
            {
                firstDayComboBox.SelectedIndex = 1; // default value
            }

            if (localSettings.Values["ShowWeekNo"] is bool showWeekNo)
            {
                ShowWeekNoSwitch.IsOn = showWeekNo;
            }
            else
            {
                ShowWeekNoSwitch.IsOn = false; // default value
            }

            holidayRegionComboBox.SelectedItem = holidayRegionComboBox.Items
                .Cast<ComboBoxItem>()
                .FirstOrDefault(item => item.Tag.ToString() == HolidayProvider.Region.ToCode());

            microsoftClientIdBox.Text = AccountManager.GetClientId(AccountProviderType.Microsoft);
            googleClientIdBox.Text = AccountManager.GetClientId(AccountProviderType.Google);
            googleClientSecretBox.Password = AccountManager.GetClientSecret(AccountProviderType.Google);

            Unloaded += (s, e) =>
            {
                AccountManager.AccountsChanged -= OnAccountStateChanged;
                CalendarSyncService.StatusChanged -= OnAccountStateChanged;
                IcsSubscriptionManager.Changed -= OnIcsChanged;
            };
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            var lang = ApplicationData.Current.LocalSettings.Values["AppLanguage"] as string;
            if (!string.IsNullOrEmpty(lang))
            {
                if(lang == "auto")
                {
                    displayLang.SelectedIndex = 0;
                }
                else
                {
                    displayLang.SelectedItem = displayLang.Items.Cast<ComboBoxItem>().FirstOrDefault(item => item.Tag.ToString() == lang);
                }
            }
            else
            {
                displayLang.SelectedIndex = 0;
            }
        }

        private void OnSettingsPageLoaded(object sender, RoutedEventArgs e)
        {
            AccountManager.AccountsChanged += OnAccountStateChanged;
            CalendarSyncService.StatusChanged += OnAccountStateChanged;
            IcsSubscriptionManager.Changed += OnIcsChanged;
            UpdateAccountUI();
            RefreshIcsSubscriptionsUI();

            var currentTheme = ThemeHelper.RootTheme;
            switch (currentTheme)
            {
                case ElementTheme.Light:
                    themeMode.SelectedIndex = 0;
                    break;
                case ElementTheme.Dark:
                    themeMode.SelectedIndex = 1;
                    break;
                case ElementTheme.Default:
                    themeMode.SelectedIndex = 2;
                    break;
            }
        }

        private void themeMode_SelectionChanged(object sender, RoutedEventArgs e)
        {
            var selectedTheme = ((ComboBoxItem)themeMode.SelectedItem)?.Tag?.ToString();
            var window = WindowHelper.GetWindowForElement(this);
            string color;
            if (selectedTheme != null)
            {
                ThemeHelper.RootTheme = CommonHelper.GetEnum<ElementTheme>(selectedTheme);
                if (selectedTheme == "Dark")
                {
                    TitleBarHelper.SetCaptionButtonColors(window, Colors.White);
                    color = selectedTheme;
                }
                else if (selectedTheme == "Light")
                {
                    TitleBarHelper.SetCaptionButtonColors(window, Colors.Black);
                    color = selectedTheme;                   
                }
                else
                {
                    var uiSettings = new UISettings();
                    var backgroundColor = uiSettings.GetColorValue(UIColorType.Background);
                   
                    color = backgroundColor == Colors.White ? "Dark" : "Light";

                    TitleBarHelper.SetCaptionButtonColors(window, backgroundColor == Colors.White ? Colors.Black : Colors.White);
                }
                // announce visual change to automation
                UIHelper.AnnounceActionForAccessibility(sender as UIElement, $"Theme changed to {color}",
                                                                                "ThemeChangedNotificationActivityId");
            }
        }

        private async void bugRequestCard_Click(object sender, RoutedEventArgs e)
        {
            await Launcher.LaunchUriAsync(new Uri("https://github.com/HappyMax0/FluentCalendar/issues"));

        }

        private void ShowClockSeconedSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            ApplicationDataContainer localSettings = ApplicationData.Current.LocalSettings;

            if (sender is ToggleSwitch toggleSwitch)
            {
                localSettings.Values["ShowClockSeconds"] = toggleSwitch.IsOn;
            }
        }

        private void firstDayComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplicationDataContainer localSettings = ApplicationData.Current.LocalSettings;
            
            if (sender is ComboBox comboBox)
            {
                if (comboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    localSettings.Values["StartDay"] = selectedItem.Tag.ToString();
                    _ = FluentCalendarWidgetProvider.RefreshAllWidgetsAsync();
                }                
            }
        }

        private void ShowWeekNoSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            ApplicationDataContainer localSettings = ApplicationData.Current.LocalSettings;

            if (sender is ToggleSwitch toggleSwitch)
            {
                localSettings.Values["ShowWeekNo"] = toggleSwitch.IsOn;
            }
        }

        private async void ResetHolidayDataBtn_Click(object sender, RoutedEventArgs e)
        {
            ResetHolidayDataBtn.IsEnabled = false;
            try
            {
                HolidayProvider.RemoveAllHolidayDataFiles();
                await HolidayProvider.ReloadAsync(DateTime.Today.Year);
                resetHolidayCard.Description = Loc.Get("Settings_CacheRefreshed", "节假日缓存已刷新");
            }
            finally
            {
                ResetHolidayDataBtn.IsEnabled = true;
            }
        }

        private void holidayRegionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (holidayRegionComboBox.SelectedItem is ComboBoxItem item)
            {
                HolidayProvider.SetRegion(HolidayRegionExtensions.FromCode(item.Tag.ToString()));
                UpdateAccountUI();
            }
        }

        #region 账户与同步

        private void OnAccountStateChanged()
        {
            // 事件可能来自后台线程
            DispatcherQueue.TryEnqueue(UpdateAccountUI);
        }

        private void UpdateAccountUI()
        {
            UpdateProviderUI(AccountProviderType.Microsoft, microsoftExpander, microsoftConnectBtn);
            UpdateProviderUI(AccountProviderType.Google, googleExpander, googleConnectBtn);

            bool anySource = CalendarSyncService.HasAnySyncSource();
            bool syncing = CalendarSyncService.IsSyncing;

            syncRing.IsActive = syncing;
            syncBtn.IsEnabled = anySource && !syncing;

            if (!anySource)
            {
                syncCard.Description = Loc.Get("Sync_NoAccounts", "No account connected");
            }
            else if (syncing)
            {
                syncCard.Description = Loc.Get("Sync_Syncing", "Syncing...");
            }
            else
            {
                var errors = CalendarSyncService.LastErrors;
                if (!errors.IsEmpty)
                {
                    var first = errors.First();
                    syncCard.Description = string.Format(Loc.Get("Sync_Failed", "Sync failed: {0}"), $"{first.Key}: {first.Value}");
                }
                else if (CalendarSyncService.LastSyncUtc is DateTime last)
                {
                    var localTime = last.ToLocalTime();
                    string formatted = Helper.AppendRocYear(localTime.ToString("g"), localTime.Year);
                    int count = CalendarSyncService.TotalEventCount;
                    syncCard.Description = string.Format(Loc.Get("Sync_LastSyncedCount", "上次同步：{0}（共 {1} 条日程）"), formatted, count);
                }
                else
                {
                    syncCard.Description = Loc.Get("Sync_NeverSynced", "Not synced yet");
                }
            }
        }

        private static void UpdateProviderUI(AccountProviderType type, CommunityToolkit.WinUI.Controls.SettingsExpander expander, Button button)
        {
            if (AccountManager.IsConnected(type))
            {
                expander.Description = string.Format(Loc.Get("Account_ConnectedAs", "Connected: {0}"), AccountManager.GetAccountName(type));
                button.Content = Loc.Get("Account_Disconnect", "Disconnect");
            }
            else
            {
                expander.Description = Loc.Get("Account_NotConnected", "Not connected");
                button.Content = Loc.Get("Account_Connect", "Connect");
            }
        }

        private async void microsoftConnectBtn_Click(object sender, RoutedEventArgs e) =>
            await ToggleAccountAsync(AccountProviderType.Microsoft, microsoftConnectBtn, microsoftExpander);

        private async void googleConnectBtn_Click(object sender, RoutedEventArgs e) =>
            await ToggleAccountAsync(AccountProviderType.Google, googleConnectBtn, googleExpander);

        private async Task ToggleAccountAsync(AccountProviderType type, Button button, CommunityToolkit.WinUI.Controls.SettingsExpander expander)
        {
            if (AccountManager.IsConnected(type))
            {
                AccountManager.Disconnect(type);
                return;
            }

            if (!AccountManager.IsConfigured(type))
            {
                // 还没有填写 OAuth 客户端 ID：展开设置项并提示
                expander.IsExpanded = true;
                await ShowMessageAsync(Loc.Get("Account_ConnectFailed", "Unable to connect"), Loc.Get("Account_NotConfigured", "Please enter the OAuth client ID first."));
                return;
            }

            button.IsEnabled = false;
            button.Content = Loc.Get("Account_Connecting", "Waiting for browser sign-in...");
            try
            {
                await AccountManager.ConnectAsync(type);
                _ = CalendarSyncService.SyncAsync();
            }
            catch (Exception ex)
            {
                await ShowMessageAsync(Loc.Get("Account_ConnectFailed", "Unable to connect"), ex.Message);
            }
            finally
            {
                button.IsEnabled = true;
                UpdateAccountUI();
            }
        }

        private async void syncBtn_Click(object sender, RoutedEventArgs e)
        {
            await CalendarSyncService.SyncAsync();
        }

        private void OnIcsChanged()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                RefreshIcsSubscriptionsUI();
                UpdateAccountUI();
            });
        }

        private void RefreshIcsSubscriptionsUI()
        {
            if (icsSubscriptionsPanel == null || icsExpander == null) return;

            var subs = IcsSubscriptionManager.GetAll();
            icsSubscriptionsPanel.Children.Clear();

            if (subs.Count == 0)
            {
                icsExpander.Description = Loc.Get("Ics_Empty", "尚未添加 ICS 订阅");
                icsSubscriptionsPanel.Children.Add(new TextBlock
                {
                    Text = Loc.Get("Ics_Empty", "尚未添加 ICS 订阅"),
                    Foreground = ThemeHelper.GetThemeBrush("TextFillColorSecondaryBrush", Windows.UI.Color.FromArgb(158, 0, 0, 0), Windows.UI.Color.FromArgb(197, 255, 255, 255)),
                });
                return;
            }

            int enabledCount = subs.Count(s => s.IsEnabled);
            icsExpander.Description = string.Format(Loc.Get("Ics_CountSummary", "已启用 {0} / 共 {1} 个订阅"), enabledCount, subs.Count);

            foreach (var sub in subs)
            {
                var row = new Grid { ColumnSpacing = 12 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = sub.Name,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                info.Children.Add(new TextBlock
                {
                    Text = sub.Url,
                    FontSize = 12,
                    Foreground = ThemeHelper.GetThemeBrush("TextFillColorSecondaryBrush", Windows.UI.Color.FromArgb(158, 0, 0, 0), Windows.UI.Color.FromArgb(197, 255, 255, 255)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                Grid.SetColumn(info, 0);
                row.Children.Add(info);

                var toggle = new ToggleSwitch
                {
                    IsOn = sub.IsEnabled,
                    MinWidth = 0,
                    OnContent = "",
                    OffContent = "",
                    VerticalAlignment = VerticalAlignment.Center,
                };
                string subId = sub.Id;
                toggle.Toggled += (s, args) =>
                {
                    IcsSubscriptionManager.SetEnabled(subId, toggle.IsOn);
                    _ = CalendarSyncService.SyncAsync();
                };
                Grid.SetColumn(toggle, 1);
                row.Children.Add(toggle);

                var deleteBtn = new Button
                {
                    Content = new FontIcon { Glyph = "\uE74D", FontSize = 14 },
                    VerticalAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(8),
                };
                deleteBtn.Click += (s, args) =>
                {
                    IcsSubscriptionManager.Remove(subId);
                    _ = CalendarSyncService.SyncAsync();
                };
                Grid.SetColumn(deleteBtn, 2);
                row.Children.Add(deleteBtn);

                icsSubscriptionsPanel.Children.Add(row);
            }
        }

        private async void addIcsBtn_Click(object sender, RoutedEventArgs e)
        {
            var nameBox = new TextBox
            {
                Header = Loc.Get("Ics_Dialog_NameHeader", "日历名称"),
                PlaceholderText = Loc.Get("Ics_Dialog_NameHint", "例如：工作日历"),
            };
            var urlBox = new TextBox
            {
                Header = Loc.Get("Ics_Dialog_UrlHeader", "ICS 订阅地址"),
                PlaceholderText = "https://example.com/calendar.ics",
            };

            var panel = new StackPanel { Spacing = 12 };
            panel.Children.Add(nameBox);
            panel.Children.Add(urlBox);

            var dialog = new ContentDialog
            {
                Title = Loc.Get("Ics_Dialog_Title", "添加 ICS 日历订阅"),
                Content = panel,
                PrimaryButtonText = Loc.Get("Dialog_Add", "添加"),
                CloseButtonText = Loc.Get("Dialog_Cancel", "取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot,
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                string url = urlBox.Text?.Trim() ?? string.Empty;
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    IcsSubscriptionManager.Add(nameBox.Text, url);
                    icsExpander.IsExpanded = true;
                    _ = CalendarSyncService.SyncAsync();
                }
                else
                {
                    await ShowMessageAsync(
                        Loc.Get("Ics_Dialog_Title", "添加 ICS 日历订阅"),
                        Loc.Get("Ics_InvalidUrl", "请输入有效的 http:// 或 https:// 订阅地址。"));
                }
            }
        }

        private void microsoftClientIdBox_TextChanged(object sender, TextChangedEventArgs e) =>
            AccountManager.SetClientId(AccountProviderType.Microsoft, microsoftClientIdBox.Text);

        private void googleClientIdBox_TextChanged(object sender, TextChangedEventArgs e) =>
            AccountManager.SetClientId(AccountProviderType.Google, googleClientIdBox.Text);

        private void googleClientSecretBox_PasswordChanged(object sender, RoutedEventArgs e) =>
            AccountManager.SetClientSecret(AccountProviderType.Google, googleClientSecretBox.Password);

        private async Task ShowMessageAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords, IsTextSelectionEnabled = true },
                CloseButtonText = Loc.Get("Dialog_OK", "OK"),
                XamlRoot = this.XamlRoot,
            };
            await dialog.ShowAsync();
        }

        #endregion

        private void displayLang_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = (ComboBoxItem)((ComboBox)sender).SelectedItem;
            var lang = item.Tag.ToString();

            // 保存用户选择
            ApplicationData.Current.LocalSettings.Values["AppLanguage"] = lang;

            // 设置语言
            if (lang == "auto")
            {
                ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
            }
            else
            {
                ApplicationLanguages.PrimaryLanguageOverride = lang;
            }

            _ = FluentCalendarWidgetProvider.RefreshAllWidgetsAsync();

        }
    }
}
