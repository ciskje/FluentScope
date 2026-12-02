using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using FluentScope.Live;
using FluentScope.Usb;

namespace FluentScope;

public partial class MainWindow : Window
{
    private static readonly RoutedUICommand RefreshCommand = new("Refresh", "Refresh", typeof(MainWindow));

    private readonly ObservableCollection<FluentScopeInfo> _devices = new();
    private readonly ObservableCollection<UsbEventInfo> _events = new();
    private readonly LiveMonitor _monitor = new();
    private readonly DispatcherTimer _timer;
    private bool _refreshing;
    private bool _syncingLiveCheck;

    public MainWindow()
    {
        AppSettings.Load();

        InitializeComponent();
        DevicesGrid.ItemsSource = _devices;
        EventsGrid.ItemsSource = _events;

        Topmost = AppSettings.AlwaysOnTop;

        InputBindings.Add(new KeyBinding(RefreshCommand, new KeyGesture(Key.R, ModifierKeys.Control)));
        CommandBindings.Add(new CommandBinding(RefreshCommand, async (_, _) => await RefreshAsync(logEvents: false)));

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += async (_, _) => await RefreshAsync(logEvents: true);

        ApplyLanguage();

        Loaded += async (_, _) => await RefreshAsync(logEvents: false);
    }

    /// <summary>Applies the current language to every menu, label, column and button.</summary>
    private void ApplyLanguage()
    {
        FileMenu.Header = Localization.Get("MenuFile");
        RefreshMenuItem.Header = Localization.Get("MenuRefresh");
        ExportHtmlMenuItem.Header = Localization.Get("MenuExportHtml");
        ExitMenuItem.Header = Localization.Get("MenuExit");
        LanguageMenu.Header = Localization.Get("MenuLanguage");
        ViewMenu.Header = Localization.Get("MenuView");
        LiveModeMenuItem.Header = Localization.Get("MenuLiveMode");
        AlwaysOnTopMenuItem.Header = Localization.Get("MenuAlwaysOnTop");
        HelpMenu.Header = Localization.Get("MenuHelp");
        CheckUpdatesMenuItem.Header = Localization.Get("MenuCheckUpdates");
        AboutMenuItem.Header = Localization.Get("MenuAbout");

        RefreshButton.Content = Localization.Get("MenuRefresh");
        LiveCheck.Content = Localization.Get("ChkLive");
        DevicesLabel.Text = Localization.Get("LblDevices");
        EventsLabel.Text = Localization.Get("LblEvents");

        SetHeaders(DevicesGrid, "ColDevice", "ColVendor", "ColVidPid", "ColStandard", "ColSpeed", "ColLocation", "ColStatus");
        SetHeaders(EventsGrid, "ColTime", "ColEvent", "ColDevice", "ColVendor", "ColStandard", "ColSpeed");

        LangEnMenuItem.IsChecked = AppSettings.Lang == AppLang.En;
        LangFrMenuItem.IsChecked = AppSettings.Lang == AppLang.Fr;
        LangItMenuItem.IsChecked = AppSettings.Lang == AppLang.It;
        LangDeMenuItem.IsChecked = AppSettings.Lang == AppLang.De;
        LangEsMenuItem.IsChecked = AppSettings.Lang == AppLang.Es;
        LiveModeMenuItem.IsChecked = LiveCheck.IsChecked == true;
        AlwaysOnTopMenuItem.IsChecked = Topmost;

        if (!_refreshing)
            StatusText.Text = Localization.Get("StatusReady");
    }

    private static void SetHeaders(DataGrid grid, params string[] keys)
    {
        for (int i = 0; i < keys.Length && i < grid.Columns.Count; i++)
            grid.Columns[i].Header = Localization.Get(keys[i]);
    }

    private async Task RefreshAsync(bool logEvents)
    {
        if (_refreshing)
            return;
        _refreshing = true;
        RefreshButton.IsEnabled = false;
        StatusText.Text = Localization.Get("StatusReading");

        try
        {
            // Blocking enumeration (P/Invoke): runs off the UI thread.
            List<FluentScopeInfo> current = await Task.Run(UsbEnumerator.Enumerate);

            if (logEvents)
            {
                foreach (var e in _monitor.Refresh(current))
                {
                    _events.Insert(0, e);
                    EventLogWriter.Append(e);
                }
            }
            else
            {
                _monitor.SyncOnly(current);
            }

            _devices.Clear();
            foreach (var d in current
                         .OrderByDescending(d => d.SpeedRank)
                         .ThenBy(d => d.DeviceName, StringComparer.CurrentCulture))
            {
                _devices.Add(d);
            }

            int unreadable = current.Count(d => !d.Available);
            StatusText.Text = unreadable > 0
                ? Localization.Get("StatusUnreadable", _devices.Count, unreadable)
                : Localization.Get("StatusDone", _devices.Count);
        }
        catch (Exception ex)
        {
            StatusText.Text = Localization.Get("StatusError", ex.Message);
        }
        finally
        {
            _refreshing = false;
            RefreshButton.IsEnabled = true;
        }
    }

    private void ExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "HTML file (*.html)|*.html",
            FileName = $"FluentScope-{DateTime.Now:yyyyMMdd-HHmm}.html",
        };
        if (dlg.ShowDialog(this) != true)
            return;
        try
        {
            File.WriteAllText(dlg.FileName, HtmlReport.Build(_devices, DateTime.Now));
            StatusText.Text = Localization.Get("StatusHtmlSaved", dlg.FileName);
        }
        catch (Exception ex)
        {
            StatusText.Text = Localization.Get("StatusHtmlError", ex.Message);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void About_Click(object sender, RoutedEventArgs e)
        => new AboutWindow { Owner = this }.ShowDialog();

    private void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://github.com/ciskje/FluentScope/releases") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText.Text = Localization.Get("StatusError", ex.Message);
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        => await RefreshAsync(logEvents: false);

    private async void RefreshMenu_Click(object sender, RoutedEventArgs e)
        => await RefreshAsync(logEvents: false);

    private async void LanguageMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item || item.Tag is not string tag)
            return;
        AppSettings.Lang = tag.ToLowerInvariant() switch
        {
            "fr" => AppLang.Fr,
            "it" => AppLang.It,
            "de" => AppLang.De,
            "es" => AppLang.Es,
            _ => AppLang.En,
        };
        AppSettings.Save();
        ApplyLanguage();
        // Re-enumerate so device Status and column data use the new language.
        // No event logging: language switch must not fake connections.
        await RefreshAsync(logEvents: false);
    }

    private void LiveCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox box)
            return;
        if (box.IsChecked == true)
            _timer.Start();
        else
            _timer.Stop();

        if (!_syncingLiveCheck)
            LiveModeMenuItem.IsChecked = box.IsChecked == true;
    }

    private void LiveModeMenu_Click(object sender, RoutedEventArgs e)
    {
        _syncingLiveCheck = true;
        try
        {
            LiveCheck.IsChecked = LiveModeMenuItem.IsChecked;
        }
        finally
        {
            _syncingLiveCheck = false;
        }
    }

    private void AlwaysOnTopMenu_Click(object sender, RoutedEventArgs e)
    {
        Topmost = AlwaysOnTopMenuItem.IsChecked;
        AppSettings.AlwaysOnTop = Topmost;
        AppSettings.Save();
    }

    /// <summary>
    /// Clicking a row copies it to the clipboard (tab-separated, pastes into Excel).
    /// Header clicks (sorting) and empty areas have no DataGridRow ancestor and are ignored.
    /// </summary>
    private void CopyRow_Click(object sender, MouseButtonEventArgs e)
    {
        if (RowItem(e.OriginalSource as DependencyObject) is not { } item)
            return;
        string text = item switch
        {
            FluentScopeInfo d => string.Join("\t",
                d.DeviceName, d.Vendor, d.VidPid, d.Standard, d.SpeedText, d.Location, d.Status),
            UsbEventInfo ev => string.Join("\t",
                ev.TimeText, ev.EventKind, ev.DeviceName, ev.Vendor, ev.Standard, ev.SpeedText),
            _ => "",
        };
        if (text.Length == 0)
            return;
        try
        {
            Clipboard.SetText(text);
            StatusText.Text = Localization.Get("StatusRowCopied");
        }
        catch
        {
            StatusText.Text = Localization.Get("StatusCopyFailed");
        }
    }

    private static object? RowItem(DependencyObject? el)
    {
        while (el is not null && el is not DataGridRow)
            el = VisualTreeHelper.GetParent(el);
        return (el as DataGridRow)?.Item;
    }
}
