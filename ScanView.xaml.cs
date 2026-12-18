using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace IPtrace.WinUI3;

public sealed partial class ScanView : UserControl
{
    private readonly ObservableCollection<HostRow> _all = new();
    private readonly ObservableCollection<HostRow> _visible = new();
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _sw = new();
    private int _scanned, _online, _total;
    private bool _scanning;

    public ScanView()
    {
        InitializeComponent();
        ResultsList.ItemsSource = _visible;
        UpdateActionBar();
        _ = AutoDetectAsync();
    }

    private HostRow? SelectedRow => ResultsList.SelectedItem as HostRow;

    private async Task AutoDetectAsync()
    {
        try
        {
            var subnet = await Task.Run(() => SubnetDetector.Detect());
            if (subnet is null) return;
            StartIp.Text = IpUtil.Text(subnet.First);
            EndIp.Text = IpUtil.Text(subnet.Last);
            SubnetLabel.Text = $"Detected {subnet.Cidr}";
            SubnetPill.Visibility = Visibility.Visible;
            StatusLabel.Text = $"Ready \u2014 detected subnet {subnet.Cidr} ({subnet.Last - subnet.First + 1:N0} addresses). Press Start Scan.";
        }
        catch { /* No usable adapter; type the range manually. */ }
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        if (_scanning) return;

        ScanOptions opts;
        try
        {
            ulong first = IpUtil.Parse(StartIp.Text);
            ulong last = IpUtil.Parse(EndIp.Text);
            if (last < first) throw new ArgumentException("End IP must not be before Start IP.");
            long count = (long)(last - first + 1);
            if (count > 65536) throw new ArgumentException($"Range too large ({count:N0} addresses); maximum is 65,536.");

            int timeout = (int)TimeoutBox.Value;
            int threads = (int)ThreadsBox.Value;
            if (threads < 1 || threads > 512) throw new ArgumentException("Threads must be 1\u2013512.");

            bool portScan = PortScanChk.IsChecked == true;
            var ports = new List<int>();
            if (portScan)
            {
                foreach (string part in PortsBox.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (!int.TryParse(part, out int p) || p is < 1 or > 65535)
                        throw new ArgumentException($"Invalid port \"{part}\" (use 1\u201365535).");
                    ports.Add(p);
                }
                ports = ports.Distinct().OrderBy(p => p).ToList();
                if (ports.Count == 0) portScan = false;
                if (ports.Count > 64) throw new ArgumentException("Maximum 64 ports per scan.");
            }

            opts = new ScanOptions { First = first, Last = last, TimeoutMs = timeout, Threads = threads, PortScan = portScan, Ports = ports };
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Invalid settings: " + ex.Message;
            return;
        }

        _total = (int)(opts.Last - opts.First + 1);
        _scanned = 0;
        _online = 0;
        _all.Clear();
        _visible.Clear();
        Progress.Maximum = _total;
        Progress.Value = 0;
        Progress.IsIndeterminate = false;
        ScannedLabel.Text = "0";
        OnlineLabel.Text = "0";
        TimeLabel.Text = "00:00";
        SpeedLabel.Text = "\u2014";

        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        var progress = new Progress<ScanTick>(tick => DispatcherQueue.TryEnqueue(() => ApplyTick(tick)));

        _scanning = true;
        SetBusy(true);
        StatusLabel.Text = "Scanning\u2026";
        _sw.Restart();

        try
        {
            var scanner = new NetworkScanner(opts);
            await scanner.PingPhase(progress, token);

            if (!token.IsCancellationRequested && scanner.OnlineRows.Count > 0)
            {
                Progress.IsIndeterminate = true;
                StatusLabel.Text = $"Ping phase done \u2014 {_online:N0} online. Resolving DNS, ports, MAC & vendor\u2026";
                var arp = await Task.Run(() => ArpCache.Read(), token);
                await scanner.AnalyzePhase(progress, token);
                if (!token.IsCancellationRequested)
                    ApplyMacAndVendor(arp);
            }

            StatusLabel.Text = token.IsCancellationRequested
                ? "Scan stopped."
                : $"Scan completed \u2014 {_online:N0} of {_total:N0} hosts online.";
        }
        catch (OperationCanceledException)
        {
            StatusLabel.Text = "Scan stopped.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Scan error: " + ex.Message;
        }
        finally
        {
            _scanning = false;
            SetBusy(false);
            Progress.IsIndeterminate = false;
            _sw.Stop();
            _cts?.Dispose();
            _cts = null;
            UpdateCounters();
            UpdateActionBar();
        }
    }

    private void SetBusy(bool busy)
    {
        StartButton.IsEnabled = !busy;
        StopButton.IsEnabled = busy;
        AutoDetectButton.IsEnabled = !busy;
        StartIp.IsEnabled = !busy;
        EndIp.IsEnabled = !busy;
        TimeoutBox.IsEnabled = !busy;
        ThreadsBox.IsEnabled = !busy;
        PortsBox.IsEnabled = !busy;
        PortScanChk.IsEnabled = !busy;
    }

    /// <summary>Runs on the UI thread (enqueued from the scanner).</summary>
    private void ApplyTick(ScanTick t)
    {
        if (t.Phase == "ping")
        {
            if (t.Row is not null)
            {
                _all.Add(t.Row);
                if (MatchesFilter(t.Row)) _visible.Add(t.Row);
            }
            _scanned = t.Scanned;
            _online = t.Online;
            Progress.Value = Math.Min(_scanned, (int)Progress.Maximum);
        }
        else // "analyze"
        {
            if (t.Row is not null)
            {
                t.Row.Hostname = string.IsNullOrWhiteSpace(t.Hostname) ? "\u2014" : t.Hostname!;
                t.Row.Ports = string.IsNullOrWhiteSpace(t.PortsText) ? "\u2014" : t.PortsText!;
            }
            StatusLabel.Text = $"Analyzing online hosts\u2026 {t.Analyzed}/{t.OnlineTotal}";
        }
        UpdateCounters();
    }

    private void ApplyMacAndVendor(Dictionary<string, string> arp)
    {
        foreach (var row in _all)
        {
            if (!row.Online || !arp.TryGetValue(row.Ip, out string? mac)) continue;
            row.Mac = mac;
            row.Vendor = OuiDatabase.Lookup(mac);
        }
    }

    private void UpdateCounters()
    {
        ScannedLabel.Text = $"{_scanned:N0} / {_total:N0}";
        OnlineLabel.Text = _online.ToString("N0");
        if (_sw.Elapsed > TimeSpan.Zero)
        {
            TimeLabel.Text = _sw.Elapsed.ToString(@"mm\:ss");
            double seconds = Math.Max(_sw.Elapsed.TotalSeconds, 0.5);
            SpeedLabel.Text = $"{_scanned / seconds:0} hosts/s";
        }
    }

    private bool MatchesFilter(HostRow row)
    {
        if (OnlineOnlyChk.IsChecked == true && !row.Online) return false;
        string q = SearchBox.Text?.Trim() ?? "";
        if (q.Length == 0) return true;
        return row.Ip.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Hostname.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Mac.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Vendor.Contains(q, StringComparison.OrdinalIgnoreCase)
            || row.Ports.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildVisible()
    {
        _visible.Clear();
        foreach (var row in _all)
            if (MatchesFilter(row)) _visible.Add(row);
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) => RebuildVisible();

    private void Filter_Changed(object sender, RoutedEventArgs e) => RebuildVisible();

    private void AutoDetect_Click(object sender, RoutedEventArgs e) => _ = AutoDetectAsync();

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        if (!_scanning) return;
        StatusLabel.Text = "Stopping\u2026";
        StopButton.IsEnabled = false;
        _cts?.Cancel();
    }

    private void Results_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var row = SelectedRow;
        SelectedIpLabel.Text = row?.Ip ?? "\u2014";
        UpdateActionBar();
    }

    private void UpdateActionBar()
    {
        bool has = SelectedRow is not null;
        foreach (var b in new[] { ActWeb, ActRdp, ActShares, ActSsh, ActPing, ActTrace, ActWol, ActRestart, ActShutdown, ActCopy })
            b.IsEnabled = has;
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_all.Count == 0)
        {
            StatusLabel.Text = "No scan results to export yet.";
            return;
        }
        try
        {
            var picker = new FileSavePicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(Window.Current));
            picker.SuggestedFileName = $"iptrace_scan_{DateTime.Now:yyyyMMdd_HHmmss}";
            picker.FileTypeChoices.Add("CSV file", new List<string> { ".csv" });

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
            var lines = new List<string>(_all.Count + 1) { "IP,Status,Hostname,MAC,Vendor,OpenPorts,LatencyMs" };
            foreach (var r in _all)
                lines.Add(string.Join(",", Csv(r.Ip), Csv(r.Status), Csv(r.Hostname),
                    Csv(r.Mac), Csv(r.Vendor), Csv(r.Ports),
                    r.LatencyMs >= 0 ? r.LatencyMs.ToString() : ""));

            await File.WriteAllLinesAsync(file.Path, lines, new UTF8Encoding(true));
            StatusLabel.Text = "Exported: " + file.Path;
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Export error: " + ex.Message;
        }
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string act }) return;
        var row = SelectedRow;
        if (row is null) return;
        await RunActionAsync(act, row);
    }

    private async Task RunActionAsync(string act, HostRow row)
    {
        switch (act)
        {
            case "web":
                if (!RequireOnline(row)) break;
                string proto = row.Ports.Contains("443") ? "https" : "http";
                var w = RemoteLauncher.Launch(row.Ip, proto);
                StatusLabel.Text = w.Msg;
                if (!w.Ok) await Dialogs.ShowAsync(XamlRoot, "IPtrace", w.Msg);
                break;

            case "rdp":
                if (!RequireOnline(row)) break;
                var r = RemoteLauncher.Launch(row.Ip, "rdp");
                StatusLabel.Text = r.Msg;
                if (!r.Ok) await Dialogs.ShowAsync(XamlRoot, "IPtrace", r.Msg);
                break;

            case "radmin":
            case "rustdesk":
            case "telnet":
                if (!RequireOnline(row)) break;
                var x = RemoteLauncher.Launch(row.Ip, act);
                StatusLabel.Text = x.Msg;
                if (!x.Ok) await Dialogs.ShowAsync(XamlRoot, "IPtrace", x.Msg);
                break;

            case "ssh":
                if (!RequireOnline(row)) break;
                var s = RemoteLauncher.Launch(row.Ip, "ssh");
                StatusLabel.Text = s.Msg;
                if (!s.Ok) await Dialogs.ShowAsync(XamlRoot, "IPtrace", s.Msg);
                break;

            case "shares":
                await OpenSharesAsync(row.Ip);
                break;

            case "copy":
                var dp = new Windows.ApplicationModel.DataTransfer.DataPackage();
                dp.SetText(row.Ip);
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
                StatusLabel.Text = $"Copied {row.Ip} to the clipboard.";
                break;

            case "ping":
                await RunPingDialogAsync(row.Ip);
                break;

            case "trace":
                await RunTraceDialogAsync(row.Ip);
                break;

            case "wol":
                await RunWakeOnLanAsync(row);
                break;

            case "restart":
                await RunPowerAsync(row, PowerOp.Restart);
                break;

            case "shutdown":
                await RunPowerAsync(row, PowerOp.PowerOff);
                break;
        }
    }

    private bool RequireOnline(HostRow row)
    {
        if (row.Online) return true;
        StatusLabel.Text = $"{row.Ip} appears offline \u2014 action not started.";
        return false;
    }

    private async Task RunPingDialogAsync(string ip)
    {
        var output = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
            FontSize = 12.5,
            Width = 560,
            Height = 240,
            Text = $"Pinging {ip} with 4 packets\u2026"
        };
        var dlg = new ContentDialog
        {
            Title = $"Ping \u2014 {ip}",
            Content = output,
            CloseButtonText = "Close",
            XamlRoot = XamlRoot
        };
        _ = dlg.ShowAsync();

        var (lines, summary) = await DiagnosticsTools.PingAsync(ip, 4, 1500, CancellationToken.None);
        output.Text = string.Join(Environment.NewLine, lines) + Environment.NewLine + Environment.NewLine + summary;
    }

    private async Task RunTraceDialogAsync(string ip)
    {
        var output = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
            FontSize = 12.5,
            Width = 620,
            Height = 300,
            Text = $"Tracing route to {ip}\u2026"
        };
        var dlg = new ContentDialog
        {
            Title = $"Traceroute \u2014 {ip}",
            Content = output,
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };
        using var cts = new CancellationTokenSource();
        dlg.Closed += (_, _) => cts.Cancel();
        _ = dlg.ShowAsync();

        try
        {
            await DiagnosticsTools.TracerouteAsync(ip, line => DispatcherQueue.TryEnqueue(
                () => output.Text += (output.Text.EndsWith("\u2026") ? "" : Environment.NewLine) + line), cts.Token);
            DispatcherQueue.TryEnqueue(() => output.Text += Environment.NewLine + "Trace finished.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            DispatcherQueue.TryEnqueue(() => output.Text += Environment.NewLine + "Error: " + ex.Message);
        }
    }

    private async Task RunWakeOnLanAsync(HostRow row)
    {
        string mac = row.Mac != "\u2014" ? row.Mac : "";
        if (mac.Length == 0)
        {
            var box = new TextBox { Header = "MAC address of " + row.Ip, PlaceholderText = "AA-BB-CC-DD-EE-FF", Width = 320 };
            var dlg = new ContentDialog
            {
                Title = "Wake-on-LAN",
                Content = new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = "No MAC address is known for this host. Enter it manually to send a magic packet.", TextWrapping = TextWrapping.Wrap, MaxWidth = 420, Opacity = 0.8 },
                        box
                    }
                },
                PrimaryButtonText = "Send magic packet",
                CloseButtonText = "Cancel",
                XamlRoot = XamlRoot
            };
            if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;
            mac = box.Text.Trim();
        }

        StatusLabel.Text = $"Sending Wake-on-LAN magic packet to {row.Ip}\u2026";
        var (sent, msg) = await Task.Run(() => WakeOnLan.Send(mac, row.Online ? row.Ip : null));
        StatusLabel.Text = msg;
        if (sent == 0) await Dialogs.ShowAsync(XamlRoot, "Wake-on-LAN", msg);
    }

    private async Task RunPowerAsync(HostRow row, PowerOp op)
    {
        string verb = op == PowerOp.Restart ? "Restart" : "Shut down";
        bool ok = await Dialogs.ConfirmAsync(XamlRoot,
            $"{verb} {row.Ip}?",
            $"This sends a remote {verb.ToLowerInvariant()} command to {row.Ip} via WMI.\n\n" +
            "The target must be reachable over the network, have Windows Management Instrumentation " +
            "(RPC/DCOM, TCP 135 + dynamic ports) enabled, and you need an account with administrator rights on it.\n\n" +
            "Continue?", verb);
        if (!ok) return;

        StatusLabel.Text = $"Sending {verb.ToLowerInvariant()} command to {row.Ip}\u2026";
        var res = await RemotePower.SendAsync(row.Ip, op, null);
        if (res.NeedCreds)
        {
            var cred = await Dialogs.PromptCredentialsAsync(XamlRoot, row.Ip);
            if (cred is not null)
                res = await RemotePower.SendAsync(row.Ip, op, cred);
            else
            {
                StatusLabel.Text = $"{verb} cancelled \u2014 no credentials provided.";
                return;
            }
        }
        StatusLabel.Text = res.Msg;
        if (!res.Ok) await Dialogs.ShowAsync(XamlRoot, $"{verb} {row.Ip}", res.Msg);
    }

    private async Task OpenSharesAsync(string ip)
    {
        var status = new TextBlock { Text = $"Enumerating shares on {ip}\u2026", Opacity = 0.7 };
        var list = new ListView { Height = 300, Width = 620 };
        list.DoubleTapped += async (_, _) =>
        {
            if (list.SelectedItem is ShareInfo sh)
            {
                var r = ShareEnumerator.Open(ip, sh.Name);
                status.Text = r.Msg;
            }
        };
        var hint = new TextBlock { Text = "Double-click a share to open it in Explorer.", Opacity = 0.8 };
        var panel = new StackPanel { Spacing = 8, Children = { hint, status, list } };
        var dlg = new ContentDialog
        {
            Title = $"Network shares \u2014 {ip}",
            Content = panel,
            CloseButtonText = "Close",
            XamlRoot = XamlRoot
        };
        _ = dlg.ShowAsync();

        var (shares, err) = await Task.Run(() => ShareEnumerator.Enumerate(ip));
        if (err is not null)
        {
            status.Text = err;
            return;
        }
        if (shares.Count == 0)
        {
            status.Text = "No shares are exposed by this machine (or enumeration is blocked).";
            return;
        }
        list.ItemsSource = shares;
        status.Text = $"{shares.Count} share(s) found. Double-click one to open it.";
    }

    private static HostRow? RowFrom(object? src)
    {
        DependencyObject? d = src as DependencyObject;
        while (d is not null)
        {
            if (d is FrameworkElement fe && fe.DataContext is HostRow row) return row;
            d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    private void Results_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
    {
        if (RowFrom(e.OriginalSource) is { } row)
        {
            ResultsList.SelectedItem = row;
            _ = RunActionAsync("web", row);
        }
    }

    private void Results_RightTapped(object sender, Microsoft.UI.Xaml.Input.RightTappedRoutedEventArgs e)
    {
        var row = RowFrom(e.OriginalSource);
        if (row is null) return;
        ResultsList.SelectedItem = row;

        var flyout = new MenuFlyout();
        void Add(string text, string act, string? glyph = null)
        {
            var mi = new MenuFlyoutItem { Text = text, Tag = act };
            if (glyph is not null) mi.Icon = new FontIcon { Glyph = glyph };
            mi.Click += Action_Click;
            flyout.Items.Add(mi);
        }
        Add("Open in browser", "web", "\uE774");
        Add("Open network shares", "shares", "\uE8B7");
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add("Connect via RDP", "rdp", "\uE7F4");
        Add("Radmin session", "radmin");
        Add("RustDesk session", "rustdesk");
        Add("SSH", "ssh", "\uE756");
        Add("Telnet", "telnet");
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add("Ping", "ping", "\uE701");
        Add("Traceroute", "trace", "\uE895");
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add("Wake-on-LAN", "wol", "\uE945");
        Add("Restart\u2026", "restart", "\uE72C");
        Add("Shut down\u2026", "shutdown", "\uE7E8");
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add("Copy IP address", "copy", "\uE8C8");

        var container = FindContainer(e.OriginalSource);
        if (container is not null) flyout.ShowAt(container);
        else flyout.ShowAt(ResultsList);
    }

    private static FrameworkElement? FindContainer(object? src)
    {
        DependencyObject? d = src as DependencyObject;
        while (d is not null)
        {
            if (d is ListViewItem li) return li;
            d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d);
        }
        return null;
    }
}
