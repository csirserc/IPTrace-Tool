using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Runtime.InteropServices;

namespace IPtrace.WinUI3;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Product logo in the header (copied to the output folder as Assets\logo.png)
        try
        {
            var logoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
            if (System.IO.File.Exists(logoPath))
                HeaderLogo.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new System.Uri(logoPath));
        }
        catch { }

        var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(
            Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)));
        appWindow.Resize(new Windows.Graphics.SizeInt32(1280, 820));

        // WinUI 3 look: Mica backdrop on Windows 11 (transparent surfaces),
        // solid base fill on Windows 10 where Mica is unavailable.
        try
        {
            if (IsWin11())
            {
                SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
                RootGrid.Background = null;
                NavView.Background = null;
            }
            else
            {
                RootGrid.Background = (Microsoft.UI.Xaml.Media.Brush)
                    Microsoft.UI.Xaml.Application.Current.Resources["SolidBackgroundFillColorBaseBrush"];
            }
        }
        catch { }

        NavView.SelectedItem = NavView.MenuItems[0];
    }

    private static bool IsWin11()
    {
        try
        {
            var vi = new OSVERSIONINFOEXW { dwOSVersionInfoSize = (uint)Marshal.SizeOf<OSVERSIONINFOEXW>() };
            if (RtlGetVersion(ref vi) == 0)
                return vi.dwMajorVersion > 10 || (vi.dwMajorVersion == 10 && vi.dwBuildNumber >= 22000);
        }
        catch { }
        return Environment.OSVersion.Version.Build >= 22000;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OSVERSIONINFOEXW
    {
        public uint dwOSVersionInfoSize;
        public uint dwMajorVersion;
        public uint dwMinorVersion;
        public uint dwBuildNumber;
        public uint dwPlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szCSDVersion;
        public ushort wServicePackMajor;
        public ushort wServicePackMinor;
        public ushort wSuiteMask;
        public byte wProductType;
        public byte wReserved;
    }

    [DllImport("ntdll.dll")]
    private static extern int RtlGetVersion(ref OSVERSIONINFOEXW pv);

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        string page = item.Tag as string ?? "scan";
        ScanPage.Visibility = page == "scan" ? Visibility.Visible : Visibility.Collapsed;
        ToolsPage.Visibility = page == "tools" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Eula_Click(object sender, RoutedEventArgs e)
        => await Dialogs.ShowEulaAsync(NavView.XamlRoot);
}
