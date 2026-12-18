using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IPtrace.WinUI3;

public sealed partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        try
        {
            var logoPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "logo.png");
            if (System.IO.File.Exists(logoPath))
                AboutLogo.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new System.Uri(logoPath));
        }
        catch { }
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeRadio?.SelectedItem is RadioButton rb && rb.Tag is string tag)
        {
            Application.Current.RequestedTheme = tag switch
            {
                "Light" => ApplicationTheme.Light,
                "Dark" => ApplicationTheme.Dark,
                _ => SystemIsLightTheme() ? ApplicationTheme.Light : ApplicationTheme.Dark
            };
        }
    }

    /// <summary>Reads the Windows personalization setting ("Use app mode in light theme") for the System option.</summary>
    private static bool SystemIsLightTheme()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int i && i != 0;
        }
        catch { return true; }
    }

    private async void Eula_Click(object sender, RoutedEventArgs e)
        => await Dialogs.ShowEulaAsync(XamlRoot);
}
