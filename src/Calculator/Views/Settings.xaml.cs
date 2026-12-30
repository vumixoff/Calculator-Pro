using CalculatorApp.Utils;
using CalculatorApp.ViewModel.Common;
using CalculatorApp.ViewModel.Common.Automation;

using System;
using System.Diagnostics;
using System.Linq;

using Windows.ApplicationModel;
using Windows.ApplicationModel.Core;
using Windows.Data.Json;
using Windows.Globalization;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Automation.Provider;
using Windows.UI.Xaml.Controls;
using Windows.Web.Http;

// The User Control item template is documented at https://go.microsoft.com/fwlink/?LinkId=234236

namespace CalculatorApp
{
    public sealed partial class Settings : UserControl
    {
        private const string BUILD_YEAR = "2025";

        public event Windows.UI.Xaml.RoutedEventHandler BackButtonClick;

        public GridLength TitleBarHeight
        {
            get => (GridLength)GetValue(TitleBarHeightProperty);
            set => SetValue(TitleBarHeightProperty, value);
        }
        public static readonly DependencyProperty TitleBarHeightProperty =
            DependencyProperty.Register(nameof(TitleBarHeight), typeof(GridLength), typeof(Settings), new PropertyMetadata(default(GridLength)));

        // The language this run of the app started with; changing it needs a restart.
        private static readonly string s_startLanguage = ApplicationLanguages.PrimaryLanguageOverride;

        public Settings()
        {
            var locService = LocalizationSettings.GetInstance();
            var resourceLoader = AppResourceProvider.GetInstance();

            InitializeComponent();

            Language = locService.GetLanguage();
            AddPackagedLanguages();

            InitializeAboutContentTextBlock();

            var copyrightText =
                LocalizationStringUtil.GetLocalizedString(resourceLoader.GetResourceString("AboutControlCopyright"), BUILD_YEAR);
            AboutExpander.Description = copyrightText;

            InitializeContributeTextBlock();
        }

        // Russian and English come first in the XAML; every other language in the package follows.
        private void AddPackagedLanguages()
        {
            var others = ApplicationLanguages.ManifestLanguages
                .Where(tag => !LanguageBox.Items.Cast<ComboBoxItem>().Any(
                    item => string.Equals((string)item.Tag, tag, StringComparison.OrdinalIgnoreCase)))
                .Select(tag => new { Tag = tag, Name = new Windows.Globalization.Language(tag).NativeName })
                .OrderBy(language => language.Name, StringComparer.CurrentCultureIgnoreCase);
            foreach (var language in others)
            {
                LanguageBox.Items.Add(new ComboBoxItem { Content = language.Name, Tag = language.Tag });
            }
        }

        private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count > 0 && e.AddedItems[0] is RadioButton selectItem)
            {
                ThemeHelper.RootTheme = ThemeHelper.GetEnum<ElementTheme>(selectItem.Tag.ToString());
            }
        }

        public void SetDefaultFocus()
        {
            AppThemeExpander.Focus(FocusState.Programmatic);
        }

        // OnLoaded would be invoked by Popup several times while contructed once
        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            SystemNavigationManager.GetForCurrentView().BackRequested += System_BackRequested;

            AnnouncePageOpened();

            var currentTheme = ThemeHelper.RootTheme.ToString();
            (ThemeRadioButtons.Items.Cast<RadioButton>().FirstOrDefault(c => c?.Tag?.ToString() == currentTheme)).IsChecked = true;

            BinaryUnitsSwitch.IsOn = DataUnits.Binary;

            string language = ApplicationLanguages.PrimaryLanguageOverride;
            LanguageBox.SelectedItem = LanguageBox.Items.Cast<ComboBoxItem>().FirstOrDefault(
                item => (string)item.Tag == language) ?? LanguageBox.Items[0];

            SetDefaultFocus();
        }

        private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(LanguageBox.SelectedItem is ComboBoxItem item))
            {
                return;
            }

            // Windows keeps this setting for the app between launches. An empty value follows the system.
            string language = (string)item.Tag;
            if (language != ApplicationLanguages.PrimaryLanguageOverride)
            {
                ApplicationLanguages.PrimaryLanguageOverride = language;
            }

            bool changed = language != s_startLanguage;
            LanguageCard.Description = changed
                ? AppResourceProvider.GetInstance().GetResourceString("LanguageRestartNote")
                : null;
            RestartButton.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void RestartButton_Click(object sender, RoutedEventArgs e)
        {
            // Returns only if Windows refused; the note already asks to restart the app.
            await CoreApplication.RequestRestartAsync(string.Empty);
        }

        private void BinaryUnitsSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            DataUnits.Binary = BinaryUnitsSwitch.IsOn;
        }

        private void AnnouncePageOpened()
        {
            string announcementText = AppResourceProvider.GetInstance().GetResourceString("SettingsPageOpenedAnnouncement");
            NarratorAnnouncement announcement = CalculatorAnnouncement.GetSettingsPageOpenedAnnouncement(announcementText);
            NarratorNotifier.Announce(announcement);
        }

        // OnUnloaded would be invoked by Popup several times while contructed once
        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            // back to the default state
            AppThemeExpander.IsExpanded = false;

            SystemNavigationManager.GetForCurrentView().BackRequested -= System_BackRequested;
        }

        private const string LatestReleaseApi = "https://api.github.com/repos/vumixoff/Calculator-Pro/releases/latest";

        // Set once a newer release is found; the button then downloads it.
        private Uri m_updateUri;

        private async void UpdateButton_Click(object sender, RoutedEventArgs e)
        {
            if (m_updateUri != null)
            {
                // A packaged app cannot run an .exe, so the browser downloads the installer.
                _ = Launcher.LaunchUriAsync(m_updateUri);
                return;
            }

            var resources = AppResourceProvider.GetInstance();
            UpdateButton.IsEnabled = false;
            UpdateCard.Description = resources.GetResourceString("UpdateChecking");
            try
            {
                using (var client = new HttpClient())
                {
                    // GitHub rejects requests without a user agent.
                    client.DefaultRequestHeaders.UserAgent.TryParseAdd("CalculatorPro");
                    var release = JsonObject.Parse(await client.GetStringAsync(new Uri(LatestReleaseApi)));
                    string tag = release.GetNamedString("tag_name");
                    PackageVersion installed = Package.Current.Id.Version;

                    if (ReleaseVersion.IsNewer(tag, installed.Major, installed.Minor, installed.Build))
                    {
                        // The release page lists the installer; it is also the fallback if no asset is found.
                        string url = release.GetNamedString("html_url");
                        foreach (var item in release.GetNamedArray("assets"))
                        {
                            var asset = item.GetObject();
                            if (asset.GetNamedString("name").EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                url = asset.GetNamedString("browser_download_url");
                            }
                        }
                        m_updateUri = new Uri(url);
                        UpdateCard.Description = resources.GetResourceString("UpdateAvailable") + " " + tag;
                        UpdateButton.Content = resources.GetResourceString("UpdateDownload");
                    }
                    else
                    {
                        UpdateCard.Description = resources.GetResourceString("UpdateNone");
                    }
                }
            }
            catch (Exception)
            {
                // No network, GitHub rate limit, or an unexpected reply.
                UpdateCard.Description = resources.GetResourceString("UpdateFailed");
            }
            finally
            {
                UpdateButton.IsEnabled = true;
            }
        }

        private void FeedbackButton_Click(object sender, RoutedEventArgs e)
        {
            PackageVersion version = Package.Current.Id.Version;
            string versionNumber = "Version ";
            versionNumber = versionNumber + version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;
            _ = Launcher.LaunchUriAsync(new Uri("windows-feedback:?contextid=130&metadata=%7B%22Metadata%22:[%7B%22AppBuild%22:%22" + versionNumber + "%22%7D]%7D"));
        }

        private void InitializeAboutContentTextBlock()
        {
            SetVersionString();
        }

        private void SetVersionString()
        {
            PackageVersion version = Package.Current.Id.Version;
            AboutExpander.Header = Package.Current.DisplayName;
            AboutBuildVersion.Text = version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;
        }

        private void InitializeContributeTextBlock()
        {
            var resProvider = AppResourceProvider.GetInstance();
            string contributeHyperlinkText = resProvider.GetResourceString("AboutControlContribute");

            // The resource string has the 'GitHub' hyperlink wrapped with '%HL%'.
            // Break the string and assign pieces appropriately.
            string delimiter = "%HL%";
            int delimiterLength = delimiter.Length;

            // Find the delimiters.
            int firstSplitPosition = contributeHyperlinkText.IndexOf(delimiter, 0);
            Debug.Assert(firstSplitPosition != -1);
            int secondSplitPosition = contributeHyperlinkText.IndexOf(delimiter, firstSplitPosition + 1);
            Debug.Assert(secondSplitPosition != -1);
            int hyperlinkTextLength = secondSplitPosition - (firstSplitPosition + delimiterLength);

            // Assign pieces.
            var contributeTextBeforeHyperlink = contributeHyperlinkText.Substring(0, firstSplitPosition);
            var contributeTextLink = contributeHyperlinkText.Substring(firstSplitPosition + delimiterLength, hyperlinkTextLength);
            var contributeTextAfterHyperlink = contributeHyperlinkText.Substring(secondSplitPosition + delimiterLength);

            ContributeRunBeforeLink.Text = contributeTextBeforeHyperlink;
            ContributeRunLink.Text = contributeTextLink;
            ContributeRunAfterLink.Text = contributeTextAfterHyperlink;
        }

        private void System_BackRequested(object sender, BackRequestedEventArgs e)
        {
            if (!e.Handled && BackButton.IsEnabled)
            {
                var buttonPeer = new ButtonAutomationPeer(BackButton);
                IInvokeProvider invokeProvider = buttonPeer.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                invokeProvider.Invoke();

                e.Handled = true;
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            BackButtonClick?.Invoke(this, e);
        }
    }
}
