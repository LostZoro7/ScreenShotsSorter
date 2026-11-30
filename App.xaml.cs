using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace ScreenShotsSorter;

public partial class App : Application
{
    public static Settings S { get; private set; } = new();
    public static readonly Sorter Engine = new();
    public static App Inst => (App)Current;
    public static bool Quitting { get; private set; }

    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    Mutex? _mutex;
    EventWaitHandle? _showEvt;
    System.Windows.Forms.NotifyIcon? _tray;
    System.Windows.Forms.NativeWindow? _helper;   // invisible window, only used so the tray menu can take focus
    MainWindow? _win;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single instance. Launching the exe again just asks the running copy to open its window,
        // which is how you reach the UI when the tray icon is turned off.
        _mutex = new Mutex(true, @"Local\ScreenShotsSorter.Instance", out bool first);
        _showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ScreenShotsSorter.Show");
        if (!first) { _showEvt.Set(); Shutdown(); return; }

        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

        S = Settings.Load();
        ApplyTray();
        Engine.Start(S);

        new Thread(() => { while (_showEvt.WaitOne()) Dispatcher.BeginInvoke(new Action(ShowWindow)); })
        { IsBackground = true }.Start();

        bool background = e.Args.Contains("--background");
        if (!(background && S.StartHidden)) ShowWindow();
        else Trim();
    }

    public void ShowWindow()
    {
        if (_win == null)
        {
            var w = _win = new MainWindow();
            w.Closed += (_, _) =>
            {
                _win = null;
                if (w.QuitOnClose) Quit();   // user chose to quit when closing the window
                else Trim();                 // window gone => UI memory released
            };
            _win.Show();
        }
        if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal;
        _win.Activate();
    }

    void Trim()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch { }
        }), DispatcherPriority.ApplicationIdle);
    }

    public static void Apply()
    {
        S.Save();
        AutoStart.Set(S.RunOnStartup);
        Inst.ApplyTray();
        Engine.Start(S);
    }

    void ApplyTray()
    {
        if (!S.ShowTray) { _tray?.Dispose(); _tray = null; return; }
        if (_tray != null) return;

        System.Drawing.Point menuPos = default;

        var menu = new System.Windows.Forms.ContextMenuStrip();
        var openItem = menu.Items.Add("Open", null, (_, _) => { if (_win != null) _win.HideToBackground(); else ShowWindow(); });
        var pauseItem = menu.Items.Add("Pause", null, (_, _) => { S.Paused = !S.Paused; Apply(); _win?.Refresh(); });
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Quit ScreenShotsSorter", null, (_, _) => Quit());
        menu.Opening += (_, _) =>
        {
            pauseItem.Text = S.Paused ? "Resume" : "Pause";   // label follows the current state
            openItem.Text = _win != null ? "Hide" : "Open";   // same idea for the window
            _fade?.Stop();
            menu.Opacity = 0;                                 // start invisible, fade in once it is shown
        };
        menu.Opened += (_, _) =>
        {
            try { int round = 2; DwmSetWindowAttribute(menu.Handle, 33, ref round, sizeof(int)); } catch { }   // rounded corners on Windows 11

            // Move directly to the cursor over the taskbar (bypassing WinForms' WorkingArea clamp)
            var bounds = System.Windows.Forms.Screen.FromPoint(menuPos).Bounds;
            int x = menuPos.X;
            int y = menuPos.Y - menu.Height;
            if (x + menu.Width > bounds.Right) x = menuPos.X - menu.Width;
            if (y < bounds.Top) y = menuPos.Y;

            // HWND_TOPMOST (-1) keeps the menu rendered on top of the taskbar; 0x0011 = SWP_NOSIZE | SWP_NOACTIVATE
            SetWindowPos(menu.Handle, new IntPtr(-1), x, y, 0, 0, 0x0011);

            FadeIn(menu);
        };
        StyleMenu(menu);

        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = "ScreenShotsSorter",
            Visible = true
        };
        // The stock NotifyIcon always opens its menu up-and-LEFT of the cursor. Native menus open up-and-RIGHT
        // when there is room, so the menu is shown manually.
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Right) return;
            if (_helper == null)
            {
                _helper = new System.Windows.Forms.NativeWindow();
                _helper.CreateHandle(new System.Windows.Forms.CreateParams());
            }
            SetForegroundWindow(_helper.Handle);   // otherwise the menu would not close when you click elsewhere
            menuPos = System.Windows.Forms.Cursor.Position;
            menu.Show(menuPos, System.Windows.Forms.ToolStripDropDownDirection.AboveRight);
        };
        _tray.DoubleClick += (_, _) => ShowWindow();
    }

    public static void Quit()
    {
        Quitting = true;
        Engine.Stop();
        Inst._tray?.Dispose();
        Inst._helper?.DestroyHandle();
        Inst.Shutdown();
    }

    // ---- dark tray menu: the standard menu, just recoloured ----
    System.Windows.Forms.Timer? _fade;

    /// <summary>Short fade-in (~130 ms, eased). The timer only exists while the fade runs.</summary>
    void FadeIn(System.Windows.Forms.ContextMenuStrip menu)
    {
        _fade?.Stop();
        _fade?.Dispose();
        var t0 = Environment.TickCount64;
        var timer = _fade = new System.Windows.Forms.Timer { Interval = 15 };
        timer.Tick += (_, _) =>
        {
            double t = Math.Min(1.0, (Environment.TickCount64 - t0) / 150.0);
            menu.Opacity = 1 - Math.Pow(1 - t, 2);
            if (t >= 1.0) timer.Stop();
        };
        timer.Start();
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    static void StyleMenu(System.Windows.Forms.ContextMenuStrip menu)
    {
        menu.Renderer = new DarkRenderer();
        menu.BackColor = DarkColors.Bg;
        menu.ForeColor = DarkColors.Text;
        menu.ShowImageMargin = false;   // no empty icon strip on the left
        menu.Padding = new System.Windows.Forms.Padding(0, 4, 0, 4);
        foreach (System.Windows.Forms.ToolStripItem item in menu.Items)
        {
            item.ForeColor = DarkColors.Text;
            if (item is System.Windows.Forms.ToolStripMenuItem) item.Padding = new System.Windows.Forms.Padding(30, 3, 10, 3);
            if (item is System.Windows.Forms.ToolStripSeparator) { item.AutoSize = false; item.Height = 9; }
        }
    }

    /// <summary>Paints the hover highlight itself, because the stock renderer draws the light-blue system one.</summary>
    sealed class DarkRenderer : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderMenuItemBackground(System.Windows.Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new System.Drawing.Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);   // inset, softly rounded
            const int d = 8;
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            using var b = new System.Drawing.SolidBrush(DarkColors.Hover);
            g.FillPath(b, path);
        }

        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = DarkColors.Text;
            base.OnRenderItemText(e);
        }
    }

    sealed class DarkColors : System.Windows.Forms.ProfessionalColorTable
    {
        public static readonly System.Drawing.Color Bg = System.Drawing.Color.FromArgb(0x2B, 0x2B, 0x2B);
        public static readonly System.Drawing.Color Text = System.Drawing.Color.FromArgb(0xF5, 0xF5, 0xF5);
        public static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(0x3C, 0x3C, 0x3C);
        static readonly System.Drawing.Color Line = System.Drawing.Color.FromArgb(0x45, 0x45, 0x45);

        public override System.Drawing.Color ToolStripDropDownBackground => Bg;
        public override System.Drawing.Color ImageMarginGradientBegin => Bg;
        public override System.Drawing.Color ImageMarginGradientMiddle => Bg;
        public override System.Drawing.Color ImageMarginGradientEnd => Bg;
        public override System.Drawing.Color MenuBorder => Line;
        public override System.Drawing.Color MenuItemBorder => Hover;
        public override System.Drawing.Color MenuItemSelected => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientBegin => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientEnd => Hover;
        public override System.Drawing.Color MenuItemPressedGradientBegin => Hover;
        public override System.Drawing.Color MenuItemPressedGradientMiddle => Hover;
        public override System.Drawing.Color MenuItemPressedGradientEnd => Hover;
        public override System.Drawing.Color SeparatorDark => Line;
        public override System.Drawing.Color SeparatorLight => Line;
    }
}