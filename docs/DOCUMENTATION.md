# IPtrace v2.1.0 — Documentation

**LAN scanner, network toolbox & remote-access suite built with WinUI 3**
Made by **CSIR-SERC** · © 2026 CSIR-SERC. All Rights Reserved · See [LICENSE](../LICENSE) (EULA)

![Main window](screenshots/01_main_window.png)

---

## 1. Overview

IPtrace is a production-ready, portable Windows desktop application in the spirit of
Advanced IP Scanner, extended with a network toolbox and remote-access features:

| Feature | Description |
|---|---|
| ⚡ Fast LAN & IP scanning | Multi-threaded scan of subnets or custom IP ranges; active/inactive hosts, IP, hostname (reverse DNS), MAC address and manufacturer/vendor |
| 🔎 MAC address detection | Windows neighbour-cache (ARP) resolution + offline IEEE OUI vendor database (~10k vendors, no internet needed) |
| 📂 Network shares access | Enumerate SMB shares on any reachable host (`NetShareEnum`) and open them in Explorer, with friendly error mapping |
| 🖥️ Remote control & connections | Launch RDP (`mstsc`), RustDesk (`--connect`), Radmin (`/connect:`), and HTTP/HTTPS/FTP (browser/shell), SSH (OpenSSH console) and Telnet sessions |
| ⏻ Remote power & Wake-on-LAN | WMI shutdown/restart of remote machines (with admin credentials prompt) and WoL magic packets (broadcast + directed) |
| 🩺 Diagnostics & exporting | Real-time Ping and streaming Traceroute dialogs; one-click CSV export of scan results |
| 📦 Portable mode | Self-contained click-and-run EXE — no installer, no store, no prerequisites; runs from a USB stick |
| 🎨 Native WinUI 3 UI | NavigationView shell, Mica material (Win 11), accent-styled cards, light/dark/system themes, product branding in header + taskbar icon |

Scan engine details:

| Capability | Detail |
|---|---|
| Discovery | Parallel pool (up to 512 workers, default 32); ICMP echo when permitted + TCP 80/443 fallback; configurable timeout |
| Ports | TCP connect scan of 21, 22, 23, 25, 53, 80, 135, 139, 443, 445, 3389 (editable list) |
| rDNS | `Dns.GetHostEntry` with short timeout, concurrent |
| Live UI | Progress bar, scanned/online counters, elapsed time, hosts/second, live text filter, "Online only" toggle |
| Auto-detect | Detects the local subnet from the active adapter and pre-fills the range |

## 2. Product assets & branding

- **Logo / icon**: `Assets/app.ico` (multi-resolution 16–256 px) — embedded in the EXE,
  shown in the taskbar/Alt-Tab, and used in the in-app header next to the title.
- **In-app logo**: `Assets/logo.png` (256 px), copied to the output folder.
- **Footer**: `© 2026 CSIR-SERC. All Rights Reserved.  |  EULA` — the **EULA** link opens
  a full-text ContentDialog (`EulaContent.xaml` + `Dialogs.ShowEulaAsync`).

## 3. Project structure

```
IPtrace_WinUI3_Source/
├── App.xaml / App.xaml.cs        Application entry; merges XamlControlsResources;
│                                 shared SubtleButtonStyle resource
├── MainWindow.xaml / .cs         NavigationView shell (header, footer, EULA link,
│                                 page switching, theme via SettingsView)
├── ScanView.xaml / .cs           Scan page: range/timeout/threads controls, progress,
│                                 results grid, action buttons (web/RDP/shares/SSH/ping),
│                                 CSV export, filtering
├── ToolsView.xaml / .cs          Toolbox page: Quick Connect (HTTP/HTTPS/FTP/SSH/Telnet/
│                                 RDP/RustDesk/Radmin), Ping, Traceroute, Wake-on-LAN,
│                                 network shares browser, remote power (WMI)
├── SettingsView.xaml / .cs       Theme (System/Light/Dark) + About card
├── EulaContent.xaml / .cs        Full EULA text shown in the footer-link dialog
├── Dialogs.cs                    ContentDialog helpers (info, confirm, credentials, EULA)
├── NetworkScanner.cs             Parallel scan engine (ping, ARP, rDNS, TCP ports)
├── RemoteActions.cs              Protocol launchers, WoL packets, WMI power actions
├── ShareEnumerator.cs            NetShareEnum P/Invoke + friendly error mapping
├── DiagnosticsTools.cs           Ping / Traceroute workers
├── Models.cs                     HostRow models + INotifyPropertyChanged
├── OuiDatabase.cs                Embedded IEEE OUI vendor table
├── app.manifest                  DPI awareness, Windows 10/11 compatibility, v2.1.0.0
├── Assets/                       app.ico, logo.png
├── build-portable.ps1            Official release pipeline (publish + XBF/PRI copy + ZIP)
├── runtest.ps1 / shot.ps1        Smoke-test (20 s alive check) and screenshot harness
├── docs/                         This file + screenshots
├── IPtrace.WinUI3.csproj         Project file (WinAppSDK 1.7, System.Management 8.0)
└── LICENSE                       CSIR-SERC End-User License Agreement (EULA)
```

## 4. Technology

- **WinUI 3** (Windows App SDK 1.7.250401001), **unpackaged** (`WindowsPackageType=None`)
- **.NET 8** (`net8.0-windows10.0.19041.0`), **x64**, `System.Management` (WMI power control)
- **Self-contained**: .NET runtime *and* Windows App SDK runtime ship inside the app folder →
  runs on a clean Windows 10 (1809+) / 11 x64 machine with **zero prerequisites**
- Theming: full fluent light/dark/system via `XamlControlsResources`; Mica backdrop on Win 11
  (solid fluent base on Win 10)

## 5. Building from source

**Prerequisites:** Visual Studio 2026 (v18) with the .NET desktop workload, or any
MSBuild 18 + Windows 11 SDK. *Do not use plain `dotnet publish`* — it lacks the
PRI/Appx packaging tasks needed by WinUI 3.

```powershell
# Development build
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" `
  IPtrace.WinUI3.csproj -p:Configuration=Release -p:Platform=x64 -restore
# Output: bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\IPtrace.WinUI3.exe

# Official portable release (publish + resource copy + ZIP)
powershell -ExecutionPolicy Bypass -File build-portable.ps1
```

> **Known quirk:** the MSBuild `-t:Publish` target does not copy the compiled XAML
> (`*.xbf`) and `IPtrace.WinUI3.pri` into the publish folder. Without them the EXE
> crashes at startup (fail-fast `0xC000002B`). `build-portable.ps1` copies them
> automatically — always release through that script.

Smoke test after build:

```powershell
powershell -ExecutionPolicy Bypass -File runtest.ps1   # expect: ALIVE t=20s, DUMP: none
```

## 6. Portable deployment (click-and-run)

1. Copy `IPtrace-v2.1.0-win-x64-portable.zip` to the target machine.
2. Extract the folder (extraction required — runtime DLLs must sit next to the EXE).
3. Double-click **`IPtrace.WinUI3.exe`**. No installer, no store, no downloads.

The package is fully self-contained and can run from a USB stick, network share, or any
folder. Remote power (WMI) needs admin rights on the *target*; RDP/RustDesk/Radmin need
the respective client installed locally; everything else is dependency-free.

## 7. Using the app

**Network Scan page**
1. **Auto-detect subnet** (recommended) — fills Start/End IP from the local adapter.
2. Set **ping timeout** and **worker threads**; optionally toggle **port-scan online hosts**.
3. Press **▶ Start Scan** — watch the progress bar and live counters; **Stop** any time.
4. Filter with the search box / **Online only**, then **Export CSV**.
5. Select a host → action buttons: web, RDP, shares, SSH, ping, plus right-click menu.

**Tools page**
- **Quick Connect**: type host + port, pick protocol (HTTP/HTTPS/FTP/SSH/Telnet/RDP/
  RustDesk/Radmin) → Launch.
- **Ping / Traceroute**: live streaming diagnostics dialogs.
- **Wake-on-LAN**: MAC address → send magic packet (broadcast or directed).
- **Network shares**: host → enumerate SMB shares → open in Explorer.
- **Remote power**: shutdown / restart via WMI (asks for target admin credentials).

**Settings page** — theme (System default / Light / Dark) and About.
**Footer** — © 2026 CSIR-SERC + **EULA** link (full agreement in a dialog).

## 8. How the scanner works

- The IP range is expanded to a work list, processed by a bounded parallel pool
  (`Parallel.ForEach`, configurable workers, default 32).
- **Liveness**: ICMP echo when permitted, plus TCP probes to 80/443 as fallback;
  configurable timeout per host.
- **MAC**: read from the Windows neighbour cache (`arp -a` equivalent) for on-link
  addresses after the ping sweep.
- **Vendor**: MAC prefix (first 3 bytes) → OUI table lookup (no internet needed).
- **Ports**: `TcpClient.BeginConnect` with the scan timeout; only online hosts are probed.
- **rDNS**: `Dns.GetHostEntry` with a short timeout, run concurrently.
- UI updates are marshalled to the UI thread through the dispatcher; results are
  bound to a `ListView` via `ObservableCollection`.

## 9. Troubleshooting (engineering notes)

Crashes found and fixed during hardening — documented so they are not reintroduced:

1. **`0xC000027B` stowed exception / MRM `0x80070002`** — the app PRI
   (`IPtrace.WinUI3.pri`) was missing from the output because PRI generation had been
   disabled. **Fix:** keep `AppxGeneratePriEnabled` at default and build with VS MSBuild.
2. **`0x802B000A` E_XAMLPARSEFAILED** — UI referenced `AccentButtonStyle` /
   `CardBackgroundFillColorDefaultBrush` without merging the WinUI control theme.
   **Fix:** `App.xaml` merges `XamlControlsResources`.
3. **Publish crash `0xC000002B`** — publish output missing XBF/PRI files (see §5 quirk).
4. **Startup crash `0xC000027B` (Microsoft.UI.Xaml.dll / combase.dll) — undefined
   `StaticResource`.** `ScanView.xaml` used `SubtleButtonStyle` in ~10 places but the
   style was never defined; an unresolved `StaticResource` key hard-crashes the native
   XBF loader at page construction. **Fix:** define the style in `App.xaml`.
   *Lesson: every `StaticResource` key must exist before the page that uses it is parsed.*
5. **Crash ~9 s after launch — change-handler fired during XAML parse.**
   `ToolsView.xaml` had `<ComboBox SelectedIndex="1" SelectionChanged="Proto_Changed">`.
   Setting an initial value (`SelectedIndex`, `IsChecked`, `Text`) fires the handler
   *during parsing*, before fields for later-declared controls are assigned →
   `NullReferenceException` inside native load dispatch → `0xC000027B`.
   **Fix:** removed the XAML wiring; the constructor calls `ApplyProtoUi()` after
   `InitializeComponent()`, and the handler delegates to it.
   *Lesson: never wire a change-handler to a control whose initial value is set in the
   same XAML — initial UI state belongs in the constructor.*
6. **Cosmetic:** `\u2026` inside `PlaceholderText` renders literally — XAML attribute
   values do not process `\u` escapes. Use the real character (…) or plain text.

**Bisect methodology** that isolated #4/#5: stub pages one at a time (all-grid stubs →
ALIVE; single real page → DEAD/ALIVE), toggle one attribute at a time, and confirm with
a 20-second alive check (`runtest.ps1` + WER LocalDumps). 15 cycles (A–O) pinpointed
both faults; the final full build passes.

## 10. Version history

| Version | Changes |
|---|---|
| v2.0.0 | Initial release: scan engine, results grid, CSV export, branding, portable pipeline |
| v2.1.0 | NavigationView redesign (Scan/Tools/Settings), shares browser, remote control launchers (RDP/RustDesk/Radmin/SSH/Telnet/HTTP), WMI remote power + WoL, Ping/Traceroute diagnostics, theme switcher, EULA dialog in footer; fixed crashes #4 and #5 above |

## 11. License

Proprietary — © 2026 CSIR-SERC. All Rights Reserved.
Full terms in the in-app **EULA** dialog and in [LICENSE](../LICENSE)
(Council of Scientific & Industrial Research – Structural Engineering Research
Centre, Chennai, India). **Made by CSIR-SERC.**
