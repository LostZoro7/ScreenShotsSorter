using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ScreenShotsSorter;

public partial class CloseDialog : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

    /// <summary>null = dialog dismissed (window stays open).</summary>
    public CloseMode? Choice { get; private set; }
    public bool Remember => RememberBox.IsChecked == true;

    public CloseDialog()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            int on = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, sizeof(int));
        };
    }

    void Keep_Click(object sender, RoutedEventArgs e) { Choice = CloseMode.Background; Close(); }
    void Quit_Click(object sender, RoutedEventArgs e) { Choice = CloseMode.Quit; Close(); }
}
