using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Numerics;

namespace IPtrace.WinUI3;

public static class IpUtil
{
    public static ulong Parse(string input)
    {
        string s = (input ?? "").Trim();
        if (!IPAddress.TryParse(s, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork ||
            s.Split('.').Length != 4)
            throw new ArgumentException($"Invalid IPv4 address: \"{s}\"");
        byte[] b = ip.GetAddressBytes();
        return ((ulong)b[0] << 24) | ((ulong)b[1] << 16) | ((ulong)b[2] << 8) | b[3];
    }

    public static string Text(ulong n) =>
        $"{(n >> 24) & 255}.{(n >> 16) & 255}.{(n >> 8) & 255}.{n & 255}";
}

public static class SubnetDetector
{
    public sealed record Subnet(ulong First, ulong Last, string Cidr);

    /// <summary>
    /// Picks the best active IPv4 adapter (Ethernet/Wi-Fi preferred, non-APIPA preferred)
    /// and returns its full subnet (network address .. broadcast address).
    /// </summary>
    public static Subnet? Detect()
    {
        Subnet? best = null;
        int bestScore = -1;

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            NetworkInterfaceType type = ni.NetworkInterfaceType;
            if (type is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Unknown)
                continue;

            int score = type is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 ? 2 : 0;

            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                byte[] ipBytes = ua.Address.GetAddressBytes();
                byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
                ulong ip = ((ulong)ipBytes[0] << 24) | ((ulong)ipBytes[1] << 16) | ((ulong)ipBytes[2] << 8) | ipBytes[3];
                ulong mask = ((ulong)maskBytes[0] << 24) | ((ulong)maskBytes[1] << 16) | ((ulong)maskBytes[2] << 8) | maskBytes[3];
                if (mask == 0 || mask == 0xFFFFFFFFul) continue;

                ulong network = ip & mask;
                ulong broadcast = network | (~mask & 0xFFFFFFFFul);
                bool apipa = (ip >> 24) == 169 && ((ip >> 16) & 255) == 254; // 169.254.x = no DHCP
                if (!apipa) score += 3;

                int prefix = BitOperations.PopCount(mask);
                var candidate = new Subnet(network, broadcast, $"{IpUtil.Text(network)}/{prefix}");
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
        }
        return best;
    }
}

public static class ArpCache
{
    /// <summary>
    /// Reads the local ARP table (arp -a). Our pings populate it for every online host on
    /// the same L2 segment; hosts behind a router usually have no entry.
    /// </summary>
    public static Dictionary<string, string> Read()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var proc = Process.Start(new ProcessStartInfo("arp", "-a")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            });
            if (proc == null) return map;
            string output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(3000)) proc.Kill();

            foreach (string line in output.Split('\n'))
            {
                string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 2) continue;
                if (!IPAddress.TryParse(f[0], out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) continue;
                // Windows format: "  192.168.1.5     aa-bb-cc-dd-ee-ff     dynamic"
                string mac = f[1];
                if (mac.Length == 17 && mac[2] == '-' && mac[5] == '-' && mac[8] == '-' && mac[11] == '-' && mac[14] == '-')
                    map.TryAdd(f[0], mac);
            }
        }
        catch { /* ARP is best-effort */ }
        return map;
    }
}

public sealed class NetworkScanner
{
    private readonly ScanOptions _opt;
    public List<HostRow> OnlineRows { get; } = new();

    public NetworkScanner(ScanOptions opt) => _opt = opt;

    /// <summary>Phase 1 — parallel ICMP echo across the whole range (like Advanced IP Scanner).</summary>
    public async Task PingPhase(IProgress<ScanTick> progress, CancellationToken ct)
    {
        int total = (int)(_opt.Last - _opt.First + 1);
        int scanned = 0;
        int online = 0;

        using var sem = new SemaphoreSlim(_opt.Threads);
        var tasks = new List<Task>(total);

        for (ulong n = _opt.First; n <= _opt.Last; n++)
        {
            if (ct.IsCancellationRequested) break;
            await sem.WaitAsync(ct);
            ulong num = n;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    string ip = IpUtil.Text(num);
                    var row = new HostRow(ip);
                    try
                    {
                        using var ping = new Ping();
                        PingReply reply = await ping.SendPingAsync(ip, _opt.TimeoutMs).WaitAsync(ct);
                        if (reply.Status == IPStatus.Success)
                        {
                            row.Online = true;
                            row.LatencyMs = reply.RoundtripTime;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { /* no reply (timeout, unreachable, filtered) -> offline */ }

                    int s = Interlocked.Increment(ref scanned);
                    int o;
                    if (row.Online)
                    {
                        o = Interlocked.Increment(ref online);
                        lock (OnlineRows) OnlineRows.Add(row);
                    }
                    else
                    {
                        o = Volatile.Read(ref online);
                    }
                    progress.Report(new ScanTick(s, o, total, "ping", Row: row));
                }
                finally { sem.Release(); }
            }));
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Phase 2 — for every online host: reverse DNS + TCP port probes in parallel.
    /// Results are reported back and applied on the UI thread by the caller.
    /// </summary>
    public async Task AnalyzePhase(IProgress<ScanTick> progress, CancellationToken ct)
    {
        int onlineTotal = OnlineRows.Count;
        int analyzed = 0;

        using var sem = new SemaphoreSlim(_opt.Threads);
        var tasks = new List<Task>(onlineTotal);

        foreach (var row in OnlineRows)
        {
            if (ct.IsCancellationRequested) break;
            await sem.WaitAsync(ct);
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    string? hostname = null;
                    string portsText = "";

                    if (!ct.IsCancellationRequested)
                    {
                        // Reverse DNS (PTR). Bounded so a slow resolver can't stall the phase.
                        try
                        {
                            IPHostEntry host = await Dns.GetHostEntryAsync(row.Ip)
                                .WaitAsync(TimeSpan.FromMilliseconds(900), ct);
                            string name = host.HostName ?? "";
                            if (name.Length > 0
                                && !name.Equals(row.Ip, StringComparison.OrdinalIgnoreCase)
                                && !name.EndsWith(".in-addr.arpa", StringComparison.OrdinalIgnoreCase))
                                hostname = name;
                        }
                        catch { /* no PTR / timeout -> leave blank */ }

                        // TCP port probes, all ports of one host in parallel.
                        if (_opt.PortScan && _opt.Ports.Count > 0)
                        {
                            var portTasks = _opt.Ports
                                .Select(p => Task.Run(() => ProbePortAsync(row.Ip, p, ct)))
                                .ToArray();
                            try
                            {
                                (bool Open, int Port)[] results = await Task.WhenAll(portTasks).WaitAsync(ct);
                                portsText = string.Join(", ", results.Where(r => r.Open).Select(r => r.Port.ToString()));
                            }
                            catch (OperationCanceledException) { /* keep whatever finished */ }
                        }
                    }

                    int a = Interlocked.Increment(ref analyzed);
                    progress.Report(new ScanTick(0, 0, 0, "analyze", Row: row,
                        Hostname: hostname, PortsText: portsText, Analyzed: a, OnlineTotal: onlineTotal));
                }
                finally { sem.Release(); }
            }));
        }

        await Task.WhenAll(tasks);
    }

    private static async Task<(bool Open, int Port)> ProbePortAsync(string ip, int port, CancellationToken ct)
    {
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(ip, port).WaitAsync(TimeSpan.FromMilliseconds(600), ct);
            return (client.Connected, port);
        }
        catch { return (false, port); }
    }
}