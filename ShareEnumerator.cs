using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IPtrace.WinUI3;

/// <summary>One network share (SMB) as returned by NetShareEnum level 1.</summary>
public sealed record ShareInfo(string Name, int Type, string Remark)
{
    public string TypeText => Type switch
    {
        0 => "Disk",
        1 => "Printer",
        2 => "Device",
        3 => "IPC",
        _ => $"Type {Type}",
    };
}

/// <summary>Enumerates SMB shares on a remote host via netapi32 NetShareEnum (no external tools needed).</summary>
public static class ShareEnumerator
{
    // x64 layout of a SHARE_INFO_1 entry: LPWSTR name (0), DWORD type (8), pad, LPWSTR remark (16) = 24 bytes.
    private const int EntrySize = 24;

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint NetShareEnum(string serverName, int lvl, ref IntPtr bufPtr,
        uint prefmaxlen, out uint entriesread, out uint totalentries, ref uint resumehandle);

    [DllImport("netapi32.dll", SetLastError = true)]
    private static extern uint NetApiBufferFree(IntPtr buf);

    public static (List<ShareInfo> Shares, string? Error) Enumerate(string host)
    {
        var list = new List<ShareInfo>();
        IntPtr buf = IntPtr.Zero;
        uint read = 0, total = 0, resume = 0;

        uint rc = NetShareEnum(host, 1, ref buf, uint.MaxValue, out read, out total, ref resume);
        if (rc != 0)
            return (list, ErrorText(rc));

        try
        {
            for (int i = 0; i < read; i++)
            {
                int off = i * EntrySize;
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(buf, off)) ?? string.Empty;
                int type = Marshal.ReadInt32(buf, off + 8);
                string remark = Marshal.PtrToStringUni(Marshal.ReadIntPtr(buf, off + 16)) ?? string.Empty;
                list.Add(new ShareInfo(name, type, remark));
            }
        }
        finally
        {
            NetApiBufferFree(buf);
        }
        return (list, list.Count == 0 ? "The host answered, but no shares are published." : null);
    }

    /// <summary>Opens a share in Explorer. Returns (ok, message) for status display.</summary>
    public static (bool Ok, string Msg) Open(string host, string share)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $@"\\{host}\{share}") { UseShellExecute = true });
            return (true, $@"Opening \\{host}\{share} in Explorer…");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string ErrorText(uint rc) => rc switch
    {
        5 => "Access denied — the host may require authenticated credentials or blocks anonymous share enumeration.",
        53 => "Network path not found — the host is unreachable or file sharing (SMB) is disabled.",
        64 => "The specified network name is no longer available.",
        67 => "Network name not found — verify the address and that it is a Windows/SMB machine.",
        1219 => "Multiple connections with conflicting credentials exist to this server — remove them first (net use /delete).",
        1326 => "Logon failure — the supplied username or password is invalid on the target.",
        224 => "A session with the server does not exist or has ended.",
        _ => $"Share enumeration failed (NetShareEnum code {rc}).",
    };
}
