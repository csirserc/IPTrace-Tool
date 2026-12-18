# IPtrace — Local Network Scanner & Toolbox

**Fast LAN discovery, remote access and diagnostics for Windows — built with WinUI 3.**

*Made by CSIR-SERC.*

<p align="center">
  <img src="Assets/logo.png" alt="IPtrace logo" width="120"><br>
  <b>Version 2.1.0</b> &nbsp;|&nbsp; Windows 10 (1809+) / Windows 11 x64 &nbsp;|&nbsp; Portable, no install
</p>

IPtrace is a portable, self-contained network utility that scans IP ranges on your local network and reports host status, hostnames (reverse DNS), MAC addresses, hardware vendors (offline IEEE OUI database) and open TCP ports — a modern alternative to the classic Advanced IP Scanner. Every discovered host becomes a one-click target for shares browsing, RDP / SSH / RustDesk / Radmin sessions, remote power control (WMI + Wake-on-LAN), Ping/Traceroute diagnostics and CSV export for logs or audits.

---

## Screenshots

| | |
|:--:|:--:|
| <img src="docs/screenshots/01_main_window.png" width="460"> | <img src="docs/screenshots/02_scan_running.png" width="460"> |
| *Network Scan page — range, threads, ports* | *Live scan progress with speed statistics* |
| <img src="docs/screenshots/03_scan_results.png" width="460"> | <img src="docs/screenshots/04_tools_page.png" width="460"> |
| *Discovered hosts — IP, hostname, MAC, vendor, ports* | *Tools page — connections & diagnostics* |
| <img src="docs/screenshots/05_settings_page.png" width="460"> | <img src="docs/screenshots/06_settings_dark.png" width="460"> |
| *Settings (light theme)* | *Settings (dark theme, Mica backdrop on Win11)* |

<p align="center"><img src="docs/screenshots/07_eula_dialog.png" width="520"><br><i>End-User License Agreement dialog</i></p>

---

## Features

- **⚡ Fast LAN & IP scanning** — multi-threaded ping sweep over a subnet or custom start/end range (up to 512 threads) identifies active and inactive hosts, with parallel hostname (reverse DNS) and vendor resolution and automatic local-subnet detection.
- **🔎 MAC address detection** — ARP neighbour-cache based hardware address detection with an offline IEEE OUI vendor database, so you can track and inventory connected gear without any online lookup.
- **📂 Network shares access** — browse SMB shares on any discovered host and open shared folders in Explorer with one click.
- **🖥️ Remote control & connections** — launch RDP (`mstsc`), RustDesk (`--connect`) and Radmin (`/connect:`) sessions, plus connect via HTTP, HTTPS, FTP, Telnet or SSH (OpenSSH).
- **⏻ Remote power & Wake-on-LAN** — remote shutdown/restart via WMI (with an admin credentials dialog) and WoL magic packets (broadcast + unicast) where supported and permitted.
- **🩺 Diagnostics & exporting** — live Ping and streaming Traceroute dialogs, plus one-click CSV export of scan results for logs or audits.
- **📦 Portable mode** — self-contained, unpackaged executable; runs directly from a USB drive with no installation, handy for quick troubleshooting.
- **🎨 Native WinUI 3 fluent UI** — NavigationView shell, Mica backdrop, light/dark/system themes, Segoe Fluent Icons, branded header with logo, and a CSIR-SERC license footer with in-app EULA dialog.

## Quick start

1. Download the latest portable package from [`releases/`](releases/) (e.g. `IPtrace-v2.1.0-win-x64-portable.zip`).
2. Extract it anywhere — a USB drive works fine.
3. Double-click **`IPtrace.WinUI3.exe`** and click **Start Scan**.

**Requirements:** Windows 10 version 1809+ or Windows 11, x64. No installer, no prerequisites — the package is fully self-contained (bundles its own .NET runtime).

## Using IPtrace

### Scanning
- The local subnet is auto-detected on start; override it with **Start IP** / **End IP**.
- Tune **ping timeout**, **thread count** and the **port list** (comma separated); enable *Port-scan online hosts* to probe ports only on live machines.
- Use the filter box (IP, hostname, MAC, vendor or port) and the *Online only* toggle while results stream in.
- Double-click a row to open the host in your browser; right-click for all actions.

### Per-host actions
| Action | What it does |
|---|---|
| Open in browser | `http://<ip>` in the default browser |
| RDP | Launches `mstsc /v:<ip>` |
| Shares | Enumerates SMB shares, opens them in Explorer |
| SSH | Opens an OpenSSH session to the host |
| HTTP / HTTPS / FTP / Telnet | Launches the matching client (Telnet requires the optional Windows *Telnet Client* feature) |
| RustDesk / Radmin | Launches a remote-control session if the tool is installed |
| Wake-on-LAN | Sends a WoL magic packet to the host's MAC |
| Power | Remote shutdown/restart via WMI (asks for admin credentials) |
| Ping / Traceroute | Live diagnostic dialogs for that host |

### Tools page
Standalone diagnostics and connection launchers — run Ping/Traceroute against any target, open protocol sessions with sensible port presets, and send Wake-on-LAN packets without running a full scan.

### Settings
Choose the app theme (System / Light / Dark), review scan defaults, and open the About / EULA dialog from the footer link.

## Build from source

Requires **Visual Studio 2026 (v18)** with the Windows App SDK / WinUI 3 workload. See **[docs/DOCUMENTATION.md](docs/DOCUMENTATION.md)** for full build, release and troubleshooting instructions.

```powershell
powershell -ExecutionPolicy Bypass -File build-portable.ps1   # → releases/IPtrace-vX.Y.Z-win-x64-portable.zip
```

## Project layout

| Path | Description |
|---|---|
| `App.xaml`, `ScanView*`, `ToolsView*`, `SettingsView*` | WinUI 3 application shell and pages (XAML + C#) |
| `Assets/` | Logo, icon and branding assets |
| `docs/` | Full documentation (`DOCUMENTATION.md`) and screenshots |
| `build-portable.ps1` | One-command release packaging script |
| `releases/` | Versioned portable packages (release artifacts) |

## Releases

| Version | Date | Package | Notes |
|---|---|---|---|
| **v2.1.0** | 17 Dec 2026 | [`IPtrace-v2.1.0-win-x64-portable.zip`](releases/IPtrace-v2.1.0-win-x64-portable.zip) | Full feature set; startup crash fixes (below) |
| v2.0.x | — | — | Initial build line, superseded by v2.1.0 |

### v2.1.0 — stability notes
The v2.0.x published build crashed shortly after launch (`0xC000027B`, faults in `Microsoft.UI.Xaml.dll` / `combase.dll`). Two root causes were identified via systematic bisection and fixed:

1. **Unresolved `StaticResource`** — `SubtleButtonStyle` was referenced in `ScanView.xaml` but never defined, crashing the native XBF loader. Fixed by defining the style in `App.xaml`.
2. **Parse-time event firing** — `<ComboBox SelectedIndex="1" SelectionChanged="…">` in `ToolsView.xaml` fired the handler *during XAML parse*, before sibling fields were assigned → `NullReferenceException` inside native event dispatch. Fixed by removing the XAML wiring and applying initial UI state in code-behind after `InitializeComponent()`.

> Rule of thumb: never set an initial value (`SelectedIndex`, `IsChecked`, `Text`) on a control that has a change handler wired in the same XAML — apply initial state in code-behind.

## Troubleshooting

- **No hosts found** — ICMP may be filtered by your firewall/network; try widening the range or raising the ping timeout.
- **WMI power control fails** — requires valid admin credentials on the target and DCOM/WMI access from your machine.
- **WoL does nothing** — the target NIC must support Wake-on-LAN and the packet must reach it (same L2 segment, or a router that forwards directed broadcasts).
- **Telnet unavailable** — enable the optional Windows feature *Telnet Client*.
- **RustDesk / Radmin launchers do nothing** — those sessions open only if the respective client is installed.

## License

© 2026 CSIR-SERC. All Rights Reserved. | [EULA](LICENSE)

**Made by CSIR-SERC.**
