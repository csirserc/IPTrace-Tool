using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IPtrace.WinUI3;

public sealed partial class ToolsView : UserControl
{
    private CancellationTokenSource? _traceCts;

    public ToolsView()
    {
        InitializeComponent();
        ApplyProtoUi();
    }

    private string ProtoSelected() =>
        (ProtoCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "HTTPS";

    private void Proto_Changed(object sender, SelectionChangedEventArgs e) => ApplyProtoUi();

    private void ApplyProtoUi()
    {
        // RDP / SSH / Radmin / RustDesk carry their own port conventions.
        string p = ProtoSelected().ToLowerInvariant();
        bool showPort = p is "http" or "https" or "ftp" or "telnet";
        ToolPort.IsEnabled = showPort;
        PortPanel.Opacity = showPort ? 1.0 : 0.5;
        ToolPort.PlaceholderText = p switch
        {
            "http" => "80",
            "https" => "443",
            "ftp" => "21",
            "telnet" => "23",
            _ => ""
        };
    }

    private void ToolConnect_Click(object sender, RoutedEventArgs e)
    {
        string host = ToolHost.Text.Trim();
        if (host.Length == 0)
        {
            ToolStatus.Text = "Enter a host or IP address first.";
            return;
        }

        string proto = ProtoSelected().ToLowerInvariant();
        int port = (int)ToolPort.Value;
        if (port <= 0)
            port = proto switch
            {
                "http" => 80,
                "https" => 443,
                "ftp" => 21,
                "ssh" => 22,
                "telnet" => 23,
                "radmin" => 4899,
                _ => 0
            };

        var r = RemoteLauncher.Launch(host, proto, port);
        ToolStatus.Text = r.Msg;
    }

    private async void PingRun_Click(object sender, RoutedEventArgs e)
    {
        string host = PingHost.Text.Trim();
        if (host.Length == 0)
        {
            PingStatus.Text = "Enter a host or IP address first.";
            return;
        }

        PingRunBtn.IsEnabled = false;
        PingStatus.Text = $"Pinging {host}\u2026";
        try
        {
            int count = (int)PingCount.Value;
            var (lines, summary) = await DiagnosticsTools.PingAsync(host, count, 1500, CancellationToken.None);
            PingOutput.Text = string.Join(Environment.NewLine, lines);
            PingStatus.Text = summary;
        }
        catch (Exception ex)
        {
            PingStatus.Text = "Ping failed: " + ex.Message;
        }
        finally
        {
            PingRunBtn.IsEnabled = true;
        }
    }

    private async void TraceRun_Click(object sender, RoutedEventArgs e)
    {
        string host = TraceHost.Text.Trim();
        if (host.Length == 0)
        {
            TraceStatus.Text = "Enter a host or IP address first.";
            return;
        }

        TraceRunBtn.IsEnabled = false;
        TraceStopBtn.IsEnabled = true;
        TraceOutput.Text = $"Tracing route to {host} (max 20 hops)\u2026";
        _traceCts = new CancellationTokenSource();

        try
        {
            await DiagnosticsTools.TracerouteAsync(host, line => DispatcherQueue.TryEnqueue(
                () => TraceOutput.Text += (TraceOutput.Text.EndsWith("\u2026") ? "" : Environment.NewLine) + line),
                _traceCts.Token);
            TraceStatus.Text = "Trace finished.";
        }
        catch (OperationCanceledException)
        {
            TraceStatus.Text = "Trace stopped.";
        }
        catch (Exception ex)
        {
            TraceStatus.Text = "Trace failed: " + ex.Message;
        }
        finally
        {
            TraceRunBtn.IsEnabled = true;
            TraceStopBtn.IsEnabled = false;
            _traceCts?.Dispose();
            _traceCts = null;
        }
    }

    private void TraceStop_Click(object sender, RoutedEventArgs e) => _traceCts?.Cancel();

    private async void WolSend_Click(object sender, RoutedEventArgs e)
    {
        string mac = WolMac.Text.Trim();
        if (!WakeOnLan.TryParseMac(mac, out _))
        {
            WolStatus.Text = "Enter a valid MAC address, e.g. AA-BB-CC-DD-EE-FF.";
            return;
        }
        string? target = WolTarget.Text.Trim();
        if (target.Length == 0) target = null;

        WolSendBtn.IsEnabled = false;
        WolStatus.Text = "Sending magic packet\u2026";
        try
        {
            var (sent, msg) = await Task.Run(() => WakeOnLan.Send(mac, target));
            WolStatus.Text = sent > 0 ? msg : msg;
        }
        finally
        {
            WolSendBtn.IsEnabled = true;
        }
    }

    private async void SharesRun_Click(object sender, RoutedEventArgs e)
    {
        string host = SharesHost.Text.Trim();
        if (host.Length == 0)
        {
            SharesStatus.Text = "Enter a host or IP address first.";
            return;
        }

        SharesRunBtn.IsEnabled = false;
        SharesStatus.Text = $"Enumerating shares on {host}\u2026";
        SharesList.ItemsSource = null;
        try
        {
            var (shares, err) = await Task.Run(() => ShareEnumerator.Enumerate(host));
            if (err is not null) { SharesStatus.Text = err; return; }
            if (shares.Count == 0) { SharesStatus.Text = "No shares are exposed by this machine."; return; }
            SharesList.ItemsSource = shares;
            SharesStatus.Text = $"{shares.Count} share(s) found. Double-click one to open it in Explorer.";
        }
        finally
        {
            SharesRunBtn.IsEnabled = true;
        }
    }

    private void Share_Open(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ShareInfo sh)
        {
            var r = ShareEnumerator.Open(SharesHost.Text.Trim(), sh.Name);
            SharesStatus.Text = r.Msg;
        }
    }
}
