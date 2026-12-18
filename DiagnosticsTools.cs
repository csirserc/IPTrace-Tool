using System.Diagnostics;
using System.Net.NetworkInformation;

namespace IPtrace.WinUI3;

/// <summary>Ping and traceroute helpers used by the Tools page.</summary>
public static class DiagnosticsTools
{
    /// <summary>ICMP echo via the framework Ping class; returns per-attempt lines plus a summary.</summary>
    public static async Task<(List<string> Lines, string Summary)> PingAsync(
        string host, int count, int timeoutMs, CancellationToken ct)
    {
        var lines = new List<string>();
        var rtts = new List<long>();
        int lost = 0;

        using var ping = new Ping();
        for (int i = 1; i <= count; i++)
        {
            ct.ThrowIfCancellationRequested();
            string line;
            try
            {
                PingReply r = await ping.SendPingAsync(host, timeoutMs, new byte[32], new PingOptions());
                if (r.Status == IPStatus.Success)
                {
                    rtts.Add(r.RoundtripTime);
                    line = $"Reply from {r.Address}: bytes=32 time={r.RoundtripTime}ms TTL={r.Options?.Ttl ?? 0}";
                }
                else
                {
                    lost++;
                    line = $"Reply from {host}: status={r.Status}";
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { lost++; line = $"Ping error: {ex.Message}"; }
            lines.Add(line);
        }

        string summary = rtts.Count == 0
            ? $"Ping failed — no reply ({lost}/{count} lost, 100% loss)."
            : $"Minimum = {rtts.Min()}ms, Maximum = {rtts.Max()}ms, Average = {(int)rtts.Average()}ms " +
              $"({count - lost}/{count} received, {lost * 100 / count}% loss)";
        return (lines, summary);
    }

    /// <summary>Streams `tracert -d` output line by line; returns the process exit code.</summary>
    public static async Task<int> TracerouteAsync(string host, Action<string> onLine, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("tracert.exe", $"-d -h 20 -w 600 \"{host}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        proc.OutputDataReceived += (_, e) => { if (e.Data is not null) onLine(e.Data.TrimEnd()); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) onLine(e.Data.TrimEnd()); };

        var tcs = new TaskCompletionSource<int>();
        proc.Exited += (_, _) => tcs.TrySetResult(SafeExitCode(proc));

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        using var reg = ct.Register(() => { try { proc.Kill(true); } catch { /* already gone */ } });

        int exit = await tcs.Task;
        // Give the async output reader a moment to flush trailing lines.
        await Task.Delay(150);
        return exit;
    }

    private static int SafeExitCode(Process p)
    {
        try { return p.ExitCode; } catch { return -1; }
    }
}
