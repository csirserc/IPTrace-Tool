using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace IPtrace.WinUI3;

/// <summary>
/// One scanned host. Rows are created on worker threads but every property that the UI
/// binds to is only mutated on the UI thread (see MainWindow.ApplyTick), so x:Bind + INPC
/// updates stay safe.
/// </summary>
public sealed class HostRow : INotifyPropertyChanged
{
    private static SolidColorBrush? _onlineBrush;
    private static SolidColorBrush? _offlineBrush;

    private string _hostname = "\u2014";
    private string _mac = "\u2014";
    private string _vendor = "\u2014";
    private string _ports = "\u2014";
    private bool _online;
    private long _latencyMs = -1;

    public HostRow(string ip) => Ip = ip;

    public string Ip { get; }

    public bool Online
    {
        get => _online;
        set
        {
            if (_online == value) return;
            _online = value;
            OnChanged(nameof(Online));
            OnChanged(nameof(Status));
            OnChanged(nameof(StatusText));
            OnChanged(nameof(StatusBrush));
        }
    }

    public string Status => Online ? "Online" : "Offline";

    /// <summary>Alias of <see cref="Status"/> used by the results grid binding.</summary>
    public string StatusText => Status;

    /// <summary>
    /// Brushes come from App.xaml resources (avoids the WinRT Color API entirely).
    /// First read happens on the UI thread during template rendering.
    /// </summary>
    public SolidColorBrush StatusBrush => Online
        ? (_onlineBrush ??= (SolidColorBrush)Application.Current!.Resources["HostOnlineBrush"]!)
        : (_offlineBrush ??= (SolidColorBrush)Application.Current!.Resources["HostOfflineBrush"]!);

    public string Hostname { get => _hostname; set { if (value is null || value == _hostname) return; _hostname = value; OnChanged(); } }
    public string Mac      { get => _mac;      set { if (value is null || value == _mac) return; _mac = value; OnChanged(); } }
    public string Vendor   { get => _vendor;   set { if (value is null || value == _vendor) return; _vendor = value; OnChanged(); } }
    public string Ports    { get => _ports;    set { if (value is null || value == _ports) return; _ports = value; OnChanged(); } }

    public long LatencyMs
    {
        get => _latencyMs;
        set { if (value == _latencyMs) return; _latencyMs = value; OnChanged(nameof(LatencyText)); }
    }

    public string LatencyText => _latencyMs >= 0 ? _latencyMs.ToString() : "\u2014";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnChanged(string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ScanOptions
{
    public required ulong First { get; init; }
    public required ulong Last { get; init; }
    public int TimeoutMs { get; init; } = 400;
    public int Threads { get; init; } = 32;
    public bool PortScan { get; init; } = true;
    public IReadOnlyList<int> Ports { get; init; } = new[] { 21, 22, 23, 25, 53, 80, 135, 139, 443, 445, 3389 };
}

/// <summary>Progress report from the scanner. Always consumed on the UI thread.</summary>
public sealed record ScanTick(
    int Scanned,
    int Online,
    int Total,
    string Phase,             // "ping" | "analyze"
    HostRow? Row = null,      // ping: newly scanned host; analyze: host whose DNS/ports finished
    string? Hostname = null,  // analyze result for Row
    string? PortsText = null, // analyze result for Row
    int Analyzed = 0,
    int OnlineTotal = 0);