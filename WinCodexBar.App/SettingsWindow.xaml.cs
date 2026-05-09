using System.Windows;
using WinCodexBar.Core;

namespace WinCodexBar.App;

public partial class SettingsWindow : Window
{
    private readonly ProviderSettingsViewModel[] providerViewModels;

    public SettingsWindow(AppSettings settings, IReadOnlyList<IUsageProvider> providers)
    {
        InitializeComponent();

        Settings = new AppSettings
        {
            RefreshFrequency = settings.RefreshFrequency,
            StayOnTop = settings.StayOnTop,
            Theme = settings.Theme,
            CodexUsageSource = settings.CodexUsageSource,
            Providers = settings.Providers.Select(provider => new ProviderSettings(provider.Id, provider.Enabled)).ToList()
        };

        RefreshFrequencyComboBox.ItemsSource = Enum.GetValues<RefreshFrequency>()
            .Select(value => new RefreshFrequencyOption(value.ToDisplayName(), value))
            .ToArray();
        RefreshFrequencyComboBox.SelectedValue = Settings.RefreshFrequency;
        ThemeComboBox.ItemsSource = Enum.GetValues<AppTheme>()
            .Select(value => new ThemeOption(value.ToDisplayName(), value))
            .ToArray();
        ThemeComboBox.SelectedValue = Settings.Theme;
        CodexSourceComboBox.ItemsSource = Enum.GetValues<CodexUsageSource>()
            .Select(value => new CodexSourceOption(value.ToDisplayName(), value))
            .ToArray();
        CodexSourceComboBox.SelectedValue = Settings.CodexUsageSource;
        StayOnTopCheckBox.IsChecked = Settings.StayOnTop;

        providerViewModels = providers.Select(provider => new ProviderSettingsViewModel
        {
            Id = provider.Id,
            DisplayName = provider.DisplayName,
            Enabled = Settings.IsProviderEnabled(provider.Id),
            PathsText = string.Join(Environment.NewLine, provider.CandidatePaths)
        }).ToArray();
        ProviderItems.ItemsSource = providerViewModels;
    }

    public AppSettings Settings { get; private set; }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Settings.RefreshFrequency = (RefreshFrequency)(RefreshFrequencyComboBox.SelectedValue ?? RefreshFrequency.FiveMinutes);
        Settings.Theme = (AppTheme)(ThemeComboBox.SelectedValue ?? AppTheme.Light);
        Settings.CodexUsageSource = (CodexUsageSource)(CodexSourceComboBox.SelectedValue ?? CodexUsageSource.Auto);
        Settings.StayOnTop = StayOnTopCheckBox.IsChecked == true;

        foreach (var provider in providerViewModels)
        {
            Settings.SetProviderEnabled(provider.Id, provider.Enabled);
        }

        DialogResult = true;
    }

    private sealed record RefreshFrequencyOption(string Name, RefreshFrequency Value);

    private sealed record ThemeOption(string Name, AppTheme Value);

    private sealed record CodexSourceOption(string Name, CodexUsageSource Value);

    private sealed class ProviderSettingsViewModel
    {
        public required string Id { get; init; }

        public required string DisplayName { get; init; }

        public bool Enabled { get; set; }

        public required string PathsText { get; init; }
    }
}
