using System;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace ScreenShotsSorter;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    readonly Settings S = App.S;
    readonly ObservableCollection<string> _sources;
    readonly ObservableCollection<LogItem> _log = new();
    bool _silentClose;

    /// <summary>Read by App after the window closes: true = quit the whole app.</summary>
    public bool QuitOnClose { get; private set; }

    public MainWindow()
    {
        _sources = new ObservableCollection<string>(S.Sources);
        InitializeComponent();

        // fit small screens (e.g. 1366x768): never open larger than the usable desktop area
        var wa = SystemParameters.WorkArea;
        Height = Math.Min(Height, wa.Height - 12);
        Width = Math.Min(Width, wa.Width - 12);
        MinHeight = Math.Min(MinHeight, Height);
        MinWidth = Math.Min(MinWidth, Width);

        DataContext = S;
        ShowInTaskbar = !S.HideFromTaskbar;
        SourceList.ItemsSource = _sources;
        LogList.ItemsSource = _log;
        DestBox.Text = S.Destination;
        ExtBox.Text = S.Extensions;
        var ver = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 1, 0);
        // 4th number only shows when it isn't zero: 0.0.1.0 -> v0.0.1, 0.0.1.5 -> v0.0.1.5
        VersionText.Text = "v" + (ver.Revision > 0 ? ver.ToString(4) : ver.ToString(3));
        foreach (var rb in new[] { RbI0, RbI5, RbI10, RbI30, RbI60, RbI300 })
            rb.IsChecked = (string)rb.Tag == S.CheckSeconds.ToString();
        (S.OnClose switch { CloseMode.Background => RbBg, CloseMode.Quit => RbQuit, _ => RbAsk }).IsChecked = true;
        (S.Duplicates switch { DupMode.Skip => RbSkip, DupMode.Overwrite => RbOver, _ => RbRename }).IsChecked = true;

        SourceInitialized += (_, _) =>
        {
            int on = 1;   // dark title bar to match the content
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, sizeof(int));
        };
        Closed += (_, _) => App.Engine.Logged -= OnLog;
        StateChanged += (_, _) =>
        {
            // no taskbar button => minimizing would strand the window, so send it to the background
            if (WindowState == WindowState.Minimized && S.HideFromTaskbar) { _silentClose = true; Close(); }
        };

        // Show what was sorted while the window was closed, then follow new activity live.
        foreach (var item in App.Engine.Recent()) _log.Add(item);
        App.Engine.Logged += OnLog;

        Refresh();
    }

    void OnLog(LogItem item) => Dispatcher.BeginInvoke(new Action(() =>
    {
        _log.Insert(0, item);
        while (_log.Count > 500) _log.RemoveAt(_log.Count - 1);
        Refresh();
    }));

    public void Refresh()
    {
        int n = App.Engine.WatchCount;
        bool active = !S.Paused && n > 0 && S.Destination != "";
        StatusText.Text = S.Paused ? "Paused" : active ? $"Watching {n} folder{(n == 1 ? "" : "s")}" : "Setup needed";
        StatusDot.Fill = (Brush)new BrushConverter().ConvertFromString(active ? "#8FBFAA" : S.Paused ? "#D9B779" : "#A9B6B1")!;
        PauseBtn.Content = S.Paused ? "Resume" : "Pause";
        NoteText.Text = S.OnClose switch
        {
            CloseMode.Quit => "Closing this window quits ScreenShotsSorter.",
            _ => "Closing this window keeps ScreenShotsSorter running in the background."
        };
        MovedText.Text = $"{App.Engine.Moved} sorted this session";
        EmptyHint.Visibility = _sources.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Add_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Choose screenshot folders (subfolders are included)", Multiselect = true };
        if (d.ShowDialog(this) != true) return;
        foreach (var f in d.FolderNames)
            if (!_sources.Contains(f, StringComparer.OrdinalIgnoreCase)) _sources.Add(f);
        CommitSources();
    }

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        _sources.Remove((string)((Button)sender).Tag);
        CommitSources();
    }

    void CommitSources()
    {
        S.Sources = _sources.ToList();
        App.Apply();
        Refresh();
    }

    void Browse_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Where should screenshots go?" };
        if (d.ShowDialog(this) != true) return;
        S.Destination = d.FolderName;
        DestBox.Text = d.FolderName;
        App.Apply();
        Refresh();
    }

    /// <summary>Tray "Hide": close the window without the close prompt; the app keeps running.</summary>
    public void HideToBackground()
    {
        _silentClose = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (App.Quitting) return;                       // app is shutting down, don't ask
        if (_silentClose) { QuitOnClose = false; return; }

        var mode = S.OnClose;
        if (mode == CloseMode.Ask)
        {
            var d = new CloseDialog { Owner = this };
            d.ShowDialog();
            if (d.Choice == null) { e.Cancel = true; return; }   // dialog dismissed: stay open
            mode = d.Choice.Value;
            if (d.Remember) { S.OnClose = mode; S.Save(); }
        }
        QuitOnClose = mode == CloseMode.Quit;
    }

    void Interval_Click(object sender, RoutedEventArgs e)
    {
        S.CheckSeconds = int.Parse((string)((RadioButton)sender).Tag);
        App.Apply();
        Refresh();
    }

    void Close_Click(object sender, RoutedEventArgs e)
    {
        S.OnClose = Enum.Parse<CloseMode>((string)((RadioButton)sender).Tag);
        S.Save();
        Refresh();
    }

    void Dup_Click(object sender, RoutedEventArgs e)
    {
        S.Duplicates = Enum.Parse<DupMode>((string)((RadioButton)sender).Tag);
        App.Apply();
    }

    void Ext_LostFocus(object sender, RoutedEventArgs e)
    {
        S.Extensions = ExtBox.Text;
        App.Apply();
    }

    void Setting_Click(object sender, RoutedEventArgs e)
    {
        ShowInTaskbar = !S.HideFromTaskbar;
        App.Apply();
        Refresh();
    }

    void Pause_Click(object sender, RoutedEventArgs e)
    {
        S.Paused = !S.Paused;
        App.Apply();
        Refresh();
    }

    void Now_Click(object sender, RoutedEventArgs e) => App.Engine.ScanNow();
}
