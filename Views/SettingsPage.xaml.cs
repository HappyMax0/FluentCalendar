using CalendarWinUI3.Models.Accounts;
using CalendarWinUI3.Models.Utils;
using CalendarWinUI3.Views.Helpers;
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
            UpdateAccountUI();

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
            HolidayProvider.RemoveAllHolidayDataFiles();
            await HolidayProvider.ReloadAsync(DateTime.Today.Year);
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

            bool anyConnected = AccountManager.ConnectedProviders().Any();
            bool syncing = CalendarSyncService.IsSyncing;

            syncRing.IsActive = syncing;
            syncBtn.IsEnabled = anyConnected && !syncing;

            if (!anyConnected)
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
                    syncCard.Description = string.Format(Loc.Get("Sync_LastSynced", "Last synced: {0}"), formatted);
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

        }
    }
}
