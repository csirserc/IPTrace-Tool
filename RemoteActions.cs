using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace IPtrace.WinUI3;

/// <summary>Launches external connection tools (browser, RDP, Radmin, RustDesk, SSH, Telnet, FTP).</summary>
public static class RemoteLauncher
{
    private static string SysDir => Environment.GetFolderPath(Environment.SpecialFolder.System);
    public static bool IsOpenSshAvailable => File.Exists(Path.Combine(SysDir, "OpenSSH", "ssh.exe"));
    public static bool IsTelnetAvailable => File.Exists(Path.Combine(SysDir, "telnet.exe"));

    private static string? FindProgram(params string[] candidates)
    {
        foreach (string c in candidates)
        {
            try { if (File.Exists(c)) return c; } catch { }
        }
        return null;
    }

    public static string? FindRustDesk() => FindProgram(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RustDesk", "rustdesk.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RustDesk", "rustdesk.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Rustdesk", "rustdesk.exe"));

    public static string? FindRadmin() => FindProgram(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Radmin", "radmin.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Radmin", "Radmin Viewer", "radmin.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Radmin", "radmin.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Radmin", "Radmin Viewer", "radmin.exe"));

    /// <summary>proto: http | https | ftp | rdp | radmin | rustdesk | ssh | telnet. port 0 = protocol default.</summary>
    public static (bool Ok, string Msg) Launch(string host, string proto, int port = 0)
    {
        try
        {
            switch (proto.Trim().ToLowerInvariant())
            {
                case "http":
                case "https":
                case "ftp":
                {
                    string url = proto == "ftp" ? $"ftp://{host}" : $"{proto.ToLowerInvariant()}://{host}" + (port > 0 ? $":{port}" : "");
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    return (true, $"Opening {url} \u2026");
                }
                case "rdp":
                    Process.Start(new ProcessStartInfo(Path.Combine(SysDir, "mstsc.exe"), $"/v:{host}") { UseShellExecute = true });
                    return (true, $"Starting Remote Desktop to {host} \u2026");
                case "radmin":
                {
                    string? exe = FindRadmin();
                    if (exe is null) return (false, "Radmin Viewer was not found on this PC. Install Radmin, or use the RDP option instead.");
                    int p = port > 0 ? port : 4899;
                    Process.Start(new ProcessStartInfo(exe, $"/connect:{host}:{p}") { UseShellExecute = true });
                    return (true, $"Starting Radmin session to {host}:{p} \u2026");
                }
                case "rustdesk":
                {
                    string? exe = FindRustDesk();
                    if (exe is null) return (false, "RustDesk was not found on this PC. Install it from rustdesk.com, or use the RDP option instead.");
                    Process.Start(new ProcessStartInfo(exe, $"--connect {host}") { UseShellExecute = true });
                    return (true, $"Starting RustDesk session to {host} \u2026");
                }
                case "ssh":
                {
                    if (!IsOpenSshAvailable)
                        return (false, "OpenSSH client is not installed. Enable it under Settings \u2192 Apps \u2192 Optional features.");
                    string user = Environment.UserName;
                    Process.Start(new ProcessStartInfo(Path.Combine(SysDir, "OpenSSH", "ssh.exe"), $"{user}@{host}") { UseShellExecute = true });
                    return (true, $"Opening SSH console (ssh {user}@{host}) \u2026");
                }
                case "telnet":
                {
                    if (!IsTelnetAvailable)
                        return (false, "Telnet Client is disabled on this PC. Enable it under \u2018Turn Windows features on or off\u2019.");
                    int tp = port > 0 ? port : 23;
                    Process.Start(new ProcessStartInfo(Path.Combine(SysDir, "telnet.exe"), $"{host} {tp}") { UseShellExecute = true });
                    return (true, $"Opening Telnet console to {host}:{tp} \u2026");
                }
                default:
                    return (false, $"Unsupported protocol \u2018{proto}\u2019.");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Could not start {proto}: {ex.Message}");
        }
    }
}

/// <summary>Wake-on-LAN magic packet sender.</summary>
public static class WakeOnLan
{
    public static bool TryParseMac(string text, out byte[] mac)
    {
        mac = Array.Empty<byte>();
        string s = (text ?? "").Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s[2..];
        s = new string(s.Where(char.IsAsciiHexDigit).ToArray());
        if (s.Length != 12) return false;
        var b = new byte[6];
        for (int i = 0; i < 6; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
        mac = b;
        return true;
    }

    /// <summary>Sends the magic packet to the global broadcast, every local subnet broadcast, and an optional directed address.</summary>
    public static (int Sent, string Msg) Send(string mac, string? targetIp = null)
    {
        if (!TryParseMac(mac, out byte[] macBytes))
            return (0, "Invalid MAC address \u2014 use the format AA-BB-CC-DD-EE-FF.");

        var packet = new byte[102]; // 6 \u00D7 0xFF + 16 \u00D7 MAC
        for (int i = 0; i < 6; i++) packet[i] = 0xFF;
        for (int r = 0; r < 16; r++) Buffer.BlockCopy(macBytes, 0, packet, 6 + r * 6, 6);

        var targets = new List<string> { "255.255.255.255" };
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask is null) continue;
                    uint ip = BitConverter.ToUInt32(ua.Address.GetAddressBytes());
                    uint mask = BitConverter.ToUInt32(ua.IPv4Mask.GetAddressBytes());
                    string b = IpUtil.Text((ip & ~mask) | mask);
                    if (!targets.Contains(b)) targets.Add(b);
                }
            }
        }
        catch { /* broadcast targets are best-effort */ }

        if (!string.IsNullOrWhiteSpace(targetIp)
            && IPAddress.TryParse(targetIp.Trim(), out var t)
            && t.AddressFamily == AddressFamily.InterNetwork
            && !targets.Contains(t.ToString()))
            targets.Add(t.ToString());

        int sent = 0;
        var errs = new StringBuilder();
        foreach (string target in targets)
        {
            foreach (int port in new[] { 7, 9 })
            {
                try
                {
                    using var udp = new UdpClient();
                    udp.EnableBroadcast = true;
                    udp.Send(packet, packet.Length, target, port);
                    sent++;
                }
                catch (Exception ex) { errs.Append(ex.Message).Append(' '); }
            }
        }

        if (sent == 0)
            return (0, "No magic packet could be sent: " + errs.ToString().Trim());
        return (sent, $"Magic packet sent to {sent} endpoint(s) via: {string.Join(", ", targets)}");
    }
}

public enum PowerOp { PowerOff, Restart }

/// <summary>
/// Remote power control via WMI (Win32_OperatingSystem.Win32Shutdown).
/// Flags: 8|4 = forced power off, 2|4 = forced reboot (see MSDN Win32Shutdown).
/// Requires RPC/DCOM access to the target and an account with admin rights there.
/// </summary>
public static class RemotePower
{
    public static async Task<(bool Ok, bool NeedCreds, string Msg)> SendAsync(
        string host, PowerOp op, NetworkCredential? cred, CancellationToken ct = default)
    {
        return await Task.Run(async () =>
        {
            string verb = op == PowerOp.PowerOff ? "Power off" : "Restart";
            try
            {
                var opts = new ConnectionOptions { Timeout = TimeSpan.FromSeconds(6) };
                if (cred is not null)
                {
                    string u = cred.UserName.Contains('\\') ? cred.UserName : host + "\\" + cred.UserName;
                    opts.Username = u;
                    opts.Password = cred.Password;
                }

                var scope = new ManagementScope($@"\\{host}\root\cimv2", opts);
                scope.Connect();

                using var os = new ManagementObject(scope, new ManagementPath("Win32_OperatingSystem"), null);
                int flags = op == PowerOp.PowerOff ? 12 : 6; // forced power off / forced reboot
                var call = Task.Run(() => os.InvokeMethod("Win32Shutdown", new object[] { flags, 0 }), ct);

                Task done = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(8), ct));
                if (done != call)
                    return (false, false, $"No confirmation within 8 s. With forced flags the target may already be {(op == PowerOp.PowerOff ? "powering off" : "rebooting")} \u2014 verify manually.");

                uint? ret = call.Result as uint?;
                if (ret == 0)
                    return (true, false, $"{verb} command accepted by {host} (WMI return 0).");
                return (false, false, $"WMI returned code {ret ?? uint.MaxValue} \u2014 the target refused the {verb.ToLowerInvariant()} command.");
            }
            catch (Exception ex)
            {
                int code = ex is COMException cx ? cx.HResult & 0xFFFF : 0;
                if (code == 5
                    || ex.Message.Contains("Access is denied", StringComparison.OrdinalIgnoreCase)
                    || ex.Message.Contains("logon failure", StringComparison.OrdinalIgnoreCase))
                    return (false, true, "Access denied. An account with administrator rights on the target is required.");
                if (ex is TimeoutException || ex.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase))
                    return (false, false, "Connection to WMI timed out. Check that the target is reachable and that RPC/DCOM (TCP 135 + dynamic ports) is allowed through its firewall.");
                return (false, false, $"{verb} failed: {ex.Message} \u2014 the target must run WMI (Windows Remote Management) and allow remote DCOM.");
            }
        }, ct);
    }
}
