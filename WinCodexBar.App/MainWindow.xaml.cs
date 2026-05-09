using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WinCodexBar.Core;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace WinCodexBar.App;

public partial class MainWindow : Window, IDisposable
{
    private readonly SettingsService settingsService;
    private readonly UsageRefreshService refreshService;
    private readonly NotifyIcon notifyIcon;
    private readonly DispatcherTimer refreshTimer = new();
    private readonly SemaphoreSlim refreshLock = new(1, 1);
    private AppSettings settings;
    private bool exitRequested;
    private IReadOnlyList<UsageSnapshot> snapshots = [];
    private string lastRenderedLimitsKey = string.Empty;

    public MainWindow(SettingsService settingsService, AppSettings settings, UsageRefreshService refreshService)
    {
        this.settingsService = settingsService;
        this.settings = settings;
        this.refreshService = refreshService;

        InitializeComponent();

        Topmost = settings.StayOnTop;
        ApplyTheme();
        StayOnTopCheckBox.IsChecked = settings.StayOnTop;
        notifyIcon = CreateNotifyIcon();
        ConfigureRefreshTimer();
        _ = RefreshAsync();
    }

    public void Dispose()
    {
        refreshTimer.Stop();
        notifyIcon.Visible = false;
        notifyIcon.Dispose();
        refreshLock.Dispose();
    }

    private NotifyIcon CreateNotifyIcon()
    {
        var stayOnTopItem = new ToolStripMenuItem("Stay on top") { Checked = settings.StayOnTop, CheckOnClick = true };
        stayOnTopItem.CheckedChanged += async (_, _) =>
        {
            settings.StayOnTop = stayOnTopItem.Checked;
            Topmost = settings.StayOnTop;
            StayOnTopCheckBox.IsChecked = settings.StayOnTop;
            await settingsService.SaveAsync(settings);
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => ShowFromTray());
        menu.Items.Add("Refresh now", null, async (_, _) => await RefreshAsync());
        menu.Items.Add(stayOnTopItem);
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());

        var icon = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "WINCODEXBAR",
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.DoubleClick += (_, _) => ShowFromTray();
        return icon;
    }

    private async Task RefreshAsync()
    {
        if (!await refreshLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            snapshots = await refreshService.RefreshAsync(settings);
            var snapshot = snapshots.FirstOrDefault();
            var viewModel = snapshot is null ? null : UsageSnapshotViewModel.FromSnapshot(snapshot);
            var limits = viewModel?.Limits ?? [];
            var limitsKey = string.Join("|", limits.Select(limit => $"{limit.Name}:{limit.UsedPercent:0.###}:{limit.LeftSummary}:{limit.ResetSummary}"));
            var changed = !string.Equals(limitsKey, lastRenderedLimitsKey, StringComparison.Ordinal);
            if (changed)
            {
                LimitItems.ItemsSource = limits;
                lastRenderedLimitsKey = limitsKey;
            }

            if (changed || string.IsNullOrWhiteSpace(LastRefreshText.Text))
            {
                LastRefreshText.Text = $"UPDATED {DateTimeOffset.Now:t}";
            }

            notifyIcon.Text = BuildTrayText();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "REFRESH FAILED", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private string BuildTrayText()
    {
        if (snapshots.Count == 0)
        {
            return "WINCODEXBAR";
        }

        var text = "WINCODEXBAR - " + snapshots.First().Summary.ToUpperInvariant();
        return text.Length > 63 ? string.Concat(text.AsSpan(0, 60), "...") : text;
    }

    private void ConfigureRefreshTimer()
    {
        refreshTimer.Stop();
        refreshTimer.Tick -= RefreshTimer_Tick;

        var interval = settings.RefreshFrequency.ToInterval();
        if (interval is null)
        {
            return;
        }

        refreshTimer.Interval = interval.Value;
        refreshTimer.Tick += RefreshTimer_Tick;
        refreshTimer.Start();
    }

    private async void RefreshTimer_Tick(object? sender, EventArgs e)
    {
        await RefreshAsync();
    }

    private async void StayOnTopCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        settings.StayOnTop = StayOnTopCheckBox.IsChecked == true;
        Topmost = settings.StayOnTop;
        await settingsService.SaveAsync(settings);
        SyncTrayStayOnTop();
    }

    private void SyncTrayStayOnTop()
    {
        if (notifyIcon.ContextMenuStrip?.Items.OfType<ToolStripMenuItem>().FirstOrDefault(item => item.Text == "Stay on top") is { } item)
        {
            item.Checked = settings.StayOnTop;
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAsync();
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        OpenSettings();
    }

    private void HideButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OpenSettings()
    {
        var window = new SettingsWindow(settings, refreshService.Providers) { Owner = this };
        if (window.ShowDialog() != true)
        {
            return;
        }

        settings = window.Settings;
        Topmost = settings.StayOnTop;
        ApplyTheme();
        StayOnTopCheckBox.IsChecked = settings.StayOnTop;
        SyncTrayStayOnTop();
        ConfigureRefreshTimer();
        _ = settingsService.SaveAsync(settings);
        _ = RefreshAsync();
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ApplyTheme()
    {
        var isDark = settings.Theme == AppTheme.Dark;
        Resources["PanelBackgroundBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(
            isDark ? (byte)32 : (byte)255,
            isDark ? (byte)32 : (byte)255,
            isDark ? (byte)32 : (byte)255));
        Resources["TextPrimary"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(243, 243, 243) : System.Windows.Media.Color.FromRgb(31, 31, 31));
        Resources["TextSecondary"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(190, 190, 190) : System.Windows.Media.Color.FromRgb(102, 102, 102));
        Resources["PanelBorder"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(70, 70, 70) : System.Windows.Media.Color.FromRgb(218, 218, 218));
        Resources["TrackBrush"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(62, 62, 62) : System.Windows.Media.Color.FromRgb(231, 231, 231));
        Resources["AccentBrush"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(96, 205, 255) : System.Windows.Media.Color.FromRgb(0, 103, 192));
        Resources["ButtonBackgroundBrush"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(43, 43, 43) : System.Windows.Media.Color.FromRgb(255, 255, 255));
        Resources["ButtonBorderBrush"] = new SolidColorBrush(isDark ? System.Windows.Media.Color.FromRgb(79, 79, 79) : System.Windows.Media.Color.FromRgb(216, 216, 216));
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (exitRequested)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void ExitApplication()
    {
        exitRequested = true;
        Application.Current.Shutdown();
    }
}
