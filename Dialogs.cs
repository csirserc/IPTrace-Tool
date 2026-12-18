using System.Net;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IPtrace.WinUI3;

/// <summary>Reusable ContentDialog helpers. Call on the UI thread with a valid XamlRoot.</summary>
public static class Dialogs
{
    public static async Task ShowAsync(XamlRoot xr, string title, string body)
    {
        var dlg = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 },
            CloseButtonText = "OK",
            XamlRoot = xr,
        };
        await dlg.ShowAsync();
    }

    public static async Task<bool> ConfirmAsync(XamlRoot xr, string title, string body, string confirmText = "Continue")
    {
        var dlg = new ContentDialog
        {
            Title = title,
            Content = new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 },
            PrimaryButtonText = confirmText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = xr,
        };
        return await dlg.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Asks for remote administrator credentials (used for WMI power actions). Null = cancelled.</summary>
    public static async Task<NetworkCredential?> PromptCredentialsAsync(XamlRoot xr, string host)
    {
        var user = new TextBox { Header = "Username", PlaceholderText = @"DOMAIN\user or host\user", Width = 320 };
        var pass = new PasswordBox { Header = "Password", Width = 320 };
        var dlg = new ContentDialog
        {
            Title = $"Credentials required \u2014 {host}",
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Remote power operations need an account with administrator rights on the target machine.", TextWrapping = TextWrapping.Wrap, MaxWidth = 420, Opacity = 0.8 },
                    user, pass
                }
            },
            PrimaryButtonText = "Connect",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xr,
        };
        if (await dlg.ShowAsync() != ContentDialogResult.Primary) return null;
        string u = user.Text.Trim();
        if (u.Length == 0)
        {
            await ShowAsync(xr, "IPtrace", "Username is required.");
            return null;
        }
        return new NetworkCredential(u, pass.Password);
    }

    public static async Task ShowEulaAsync(XamlRoot xr)
    {
        var dlg = new ContentDialog
        {
            Title = "End-User License Agreement",
            Content = new EulaContent(),
            PrimaryButtonText = "Close",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xr,
        };
        await dlg.ShowAsync();
    }
}
