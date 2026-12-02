# FluentScope

WPF (.NET 8) program showing at which **speed** and **USB standard** the machine's
USB devices are connected, with a live mode that detects connections/disconnections
and logs them.

![FluentScope screenshot](screenshot.png)

## Download

See the [Releases](https://github.com/ciskje/FluentScope/releases) page →
`FluentScope-Setup-X.Y.Z-win-x64.exe`
(self-contained, no .NET runtime needed — requires administrator rights).

> The setup is unsigned: on first run SmartScreen warns — click
> "More info" → "Run anyway".

## Run

```bash
dotnet run --project src/FluentScope.csproj          # development start (or debug.bat)
dotnet publish src/FluentScope.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish   # release build (or publish.bat)
```

## Installer (setup)

Run `setup.bat`: it publishes a self-contained single-file Release build
(no .NET runtime needed on the target machine) and creates
`installer\FluentScope-Setup-<version>-win-x64.exe` with Inno Setup 6 (auto-detected in the standard
locations). The setup installs per-machine to `C:\Program Files\FluentScope`
and requires administrator rights: Start Menu shortcut (+ optional Desktop shortcut),
Add/Remove Programs entry with uninstaller. The setup version is read
automatically from the published exe (see Versioning below).
The live-mode log file lives in
`%LOCALAPPDATA%\FluentScope\events.log` (the program folder is read-only).
The setup is unsigned, so on first run Windows SmartScreen shows a warning:
click "More info" → "Run anyway" to proceed.

## Versioning

Manual `X.Y.Z` version, single source in `<Version>` in `FluentScope.csproj`:
`Z` = bugfix/tweak, `Y` = new feature/behavior, `X` = upheaval.
Docs/refactor/build never change the version. It is shown in
`? → About FluentScope` and in the exe properties.
The Inno Setup script reads the version from the published exe, so the
installer always matches the build with no manual sync.

## What it shows

| Column | Meaning |
|---|---|
| Device | Marketing name (USB string descriptor), enriched with the PID database name when both exist and differ |
| Marca | Vendor brand from the offline VID database (`src\Data\usb.ids`, trimmed from linux-usb.org `usb.ids`) |
| VID / PID | Vendor/Product ID from the device descriptor |
| USB standard | USB 1.1 / 2.0 / 3.0 / 3.1-3.2 (SuperSpeed, SuperSpeed+) |
| Speed | Actual **negotiated** speed (1.5 Mbit/s … 20 Gbit/s) |
| Hub / Port | Parent hub and port number |
| Status | OK / bottleneck warning (USB 3.x hardware limited to a slower link) / firmware-only USB 3.x claim on a USB 2.0 link (likely USB 2.0 hardware) / unreadable hub (permissions) |

Rows are colored by speed: red = Low/Full-Speed, dark green = SuperSpeed+.

Tip: clicking any row (devices or events) copies it to the clipboard,
tab-separated, ready to paste into Excel.

## Live mode

Checking **Live mode** re-takes the snapshot every 2 seconds and, for every
connected/disconnected device, writes a row to the **Event log** and appends to
`events.log` (in `%LOCALAPPDATA%\FluentScope`), e.g.:

```
2026-09-24 18:02:11 | Connected | Western Digital | Western Digital My Passport | USB 3.1/3.2 (SuperSpeed+) | ≥ 10 Gbit/s
```

## VID/PID database (marca)

`src\Data\usb.ids` is an offline database trimmed from linux-usb.org `usb.ids`
(3.427 vendors, ~20.500 devices): vendor lines + device lines only
(comments, C and interface lines removed), embedded in the exe.
Every known VID resolves to the **Marca** column; every known VID/PID
enriches the **Device** column (used as fallback when the device reports
no `iProduct` string, appended as `Name (db name)` when both exist
and differ). Unknown IDs keep the previous behavior.
Run `src\tools\Update-UsbIds.ps1` to refresh it from upstream, then rebuild.

## Menu

- **File**: Refresh (`Ctrl+R`), Export HTML report, Exit.
- **Language**: English, Français, Italiano, Deutsch, Español (EFIGS).
- **View**: Live mode (same as the checkbox), Always on top.
- **Help**: Check for updates (opens the GitHub Releases page), About FluentScope.
- **File → Export HTML report**: saves the device table to an `.html` file
  (title, date/time, computer, per-standard summary, rows colored as in the window).
- **File → Exit**: closes the program.
- **? → About FluentScope**: program version and description.

## Language (EFIGS)

The whole interface (menus, labels, columns, status bar, device Status,
event log, HTML report, About window) is available in English, French,
Italian, German and Spanish: switch it from the **Language** menu.
On first run the system language is used when it is one of the five,
otherwise English. The choice (plus Always on top) is remembered in
`%LOCALAPPDATA%\FluentScope\settings.cfg`.

## How it works (technical detail)

Same approach as Microsoft's official **usbview** application:

1. SetupAPI: enumerate every device with interface
   `GUID_DEVINTERFACE_USB_HUB` (root hubs included).
2. `CreateFile` on each hub's interface.
3. `IOCTL_USB_GET_HUB_INFORMATION_EX` → port count.
4. For each port:
   - `IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX` → device, VID/PID, speed (up to High-Speed),
     plus active endpoint `wMaxPacketSize` cross-check (Bulk 1024 B = SuperSpeed);
   - `IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX_V2` → SuperSpeed / SuperSpeed+ flags
     (capable vs. actually operating);
   - `IOCTL_USB_GET_DESCRIPTOR_FROM_NODE_DEVICE` → marketing name (iProduct string)
     and BOS descriptor (USB 3.x capabilities, SuperSpeed+ lane rate).
   Cross-checking the three sources also detects bottlenecks: a USB 3.x-capable
   device running at USB 2.0 speed is flagged in the Status column. To avoid
   false alarms (devices whose firmware claims SuperSpeed in BOS while the
   hardware is USB 2.0-only, e.g. Insta360 GO Ultra), the strong "Limited to ..."
   warning requires corroboration from the device descriptor itself
   (`bcdUSB >= 0x0300` or `bMaxPacketSize0 == 9`, which describe the hardware,
   not the link); otherwise a hedged firmware-only message is shown.

Zero NuGet dependencies: only P/Invoke of `kernel32.dll` and `setupapi.dll`.

## Notes and limitations

- If a hub cannot be opened (some systems require elevation), the corresponding rows
  show "Speed unavailable": running the program as administrator fixes it.
- The speed shown is the currently negotiated one, not the device's advertised maximum:
  exactly the metric you need to understand "why is it slow".
- SuperSpeed+: the exact speed comes from the device's BOS descriptor
  (SuperSpeedPlus capability): if it reports at most 10 Gbit/s (Gen2x1, the most common case)
  it shows exact "10 Gbit/s"; if it reports 20 (Gen2x2) it shows "10-20 Gbit/s" since the
  actual rate also depends on the port; if BOS is unreadable it shows "≥ 10 Gbit/s".

## License

MIT — © 2026 Francesco Ferrara. See [LICENSE](LICENSE).
