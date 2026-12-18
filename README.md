# IPtrace v2.1

**LAN scanner, network toolbox & remote-access suite for Windows — WinUI 3, made by CSIR-SERC.**

IPtrace scans IP ranges on your local network and reports host status, hostnames
(reverse DNS), MAC addresses, hardware vendors (offline IEEE OUI database) and
open TCP ports — a modern alternative to the classic Advanced IP Scanner, plus
shares browsing, remote control launchers, remote power control and diagnostics.

![IPtrace](docs/screenshots/01_main_window.png)

## Highlights
- ⚡ **Fast LAN & IP scanning** — parallel multi-threaded engine (up to 512 threads), subnets or custom ranges, active/inactive hosts, hostnames, vendors
- 🔎 **MAC address detection** — ARP neighbour-cache resolution + offline IEEE OUI vendor database
- 📂 **Network shares access** — browse SMB shares on any reachable host, open in Explorer
- 🖥️ **Remote control & connections** — launch RDP, RustDesk, Radmin, HTTP/HTTPS/FTP, SSH and Telnet sessions
- ⏻ **Remote power & Wake-on-LAN** — WMI shutdown/restart (with credentials) and WoL magic packets
- 🩺 **Diagnostics & exporting** — built-in Ping and Traceroute; one-click CSV export of scan results
- 📦 **Portable mode** — self-contained, click-and-run; no installer, no store, no prerequisites
- 🎨 Native WinUI 3 fluent UI — NavigationView shell, Mica material, light/dark/system themes, custom branding

## Quick start
Download `IPtrace-v2.1.0-win-x64-portable.zip`, extract, and double-click
`IPtrace.WinUI3.exe`. Works on Windows 10 (1809+) / 11 x64.

## Build from source
Requires Visual Studio 2026 (v18). See **[docs/DOCUMENTATION.md](docs/DOCUMENTATION.md)**
for full build, release and troubleshooting instructions.

```powershell
powershell -ExecutionPolicy Bypass -File build-portable.ps1   # → ZIP
```

## License
© 2026 CSIR-SERC. All Rights Reserved. — see the [EULA](LICENSE).
**Made by CSIR-SERC.**


---

## Release v2.1.0 - CSIR-SERC build (17 Dec 2026)

### New in this release
- **Fast LAN & IP scanning** - multi-threaded ping sweep over a subnet or custom range (up to 512 threads) with parallel hostname / vendor resolution and auto-detection of the local subnet.
- **MAC address detection** - ARP-cache based hardware address detection with IEEE OUI vendor database lookup.
- **Network shares access** - browse SMB shares on discovered hosts (`NetShareEnum`) and open them in Explorer with one click.
- **Remote control & connections** - launch HTTP/HTTPS/FTP, RDP (`mstsc`), SSH (OpenSSH), Telnet (feature-checked), RustDesk (`--connect`) and Radmin (`/connect:`).
- **Remote power & Wake-on-LAN** - WoL magic packets (broadcast + unicast); remote shutdown / restart via WMI (admin credentials dialog).
- **Diagnostics & exporting** - live Ping and streaming Traceroute dialogs; CSV export of scan results for logs / audits.
- **Portable mode** - self-contained unpackaged exe; runs from a USB drive with no installation.
- **WinUI 3 Fluent UI** - NavigationView shell, Mica backdrop (Win11), light/dark/system themes, Segoe Fluent Icons, branded header + logo.
- **License footer** - "(c) 2026 CSIR-SERC. All Rights Reserved. | EULA" with an in-app EULA dialog.

### Stability fixes (v2.0.0 -> v2.1.0)
The published build previously crashed shortly after launch (`0xC000027B`, faults in `Microsoft.UI.Xaml.dll` / `combase.dll`). Two root causes were identified via 15 bisect cycles and fixed:

1. **Unresolved `StaticResource`** - `SubtleButtonStyle` was referenced in `ScanView.xaml` but never defined, crashing the native XBF loader. Fixed by defining the style in `App.xaml`.
2. **Parse-time event firing** - `<ComboBox SelectedIndex="1" SelectionChanged="Proto_Changed">` in `ToolsView.xaml` fired the handler *during XAML parse*, before sibling fields (`ToolPort`, `PortPanel`) were assigned -> `NullReferenceException` inside native event dispatch. Fixed by removing the XAML wiring; initial UI state is applied via `ApplyProtoUi()` in the constructor after `InitializeComponent()`.

> Rule of thumb: never set an initial value (`SelectedIndex`, `IsChecked`, `Text`) on a control that has a change handler wired in the same XAML - apply initial state in code-behind after `InitializeComponent()`.

### Verification
- Full app launches and stays stable after the fixes (window title + liveness verified on both Debug and the published self-contained win-x64 build).
- Portable package: `IPtrace-v2.1.0-win-x64-portable.zip`.

### License
Proprietary - (c) 2026 CSIR-SERC. All Rights Reserved. See `LICENSE` / `EULA.txt`.
