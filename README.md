# ISO Toolkit

A clean-room C# WinForms tool (.NET Framework 4.8) to slim and configure Windows 10/11 installation media before install.

It uses built-in Windows tools (`dism.exe`, `reg.exe`), a built-in UDF reader, and Microsoft's official `oscdimg.exe` (see `Bin\PROVENANCE.txt`).

| Source | Slim |
|---|---|
| ![source](docs/screen-source.png) | ![slim](docs/screen-slim.png) |
| **Configure — Registry tweaks** | **Configure — Unattended setup** |
| ![configure](docs/screen-configure.png) | ![unattended](docs/screen-unattended.png) |
| **Apply & Build** | |
| ![apply](docs/screen-apply.png) | |

## Requirements

- Windows 10/11 x64
- Administrator rights for DISM steps (the app offers **Restart as Administrator**)
- About 15–20 GB free disk space for extracted media, the mounted image and the output ISO

## Usage

Run `bin\IsoToolkit.exe`. No installer is needed.

1. **Source** — pick an ISO, check the displayed SHA256, extract it to `workspace\iso`, choose an edition and mount it.
2. **Slim** — tick provisioned apps, system apps or capabilities to remove. Nothing is pre-selected; **Caution** items can still be removed but may break Windows.
3. **Configure** — tick registry tweaks (applied offline to the image) and optionally enable `autounattend.xml` generation.
4. **Apply & Build** — apply changes, save & unmount (commit), then build a bootable BIOS/UEFI ISO into `workspace\output`.

The original ISO is never modified. Settings live in `settings.json`; work files and logs stay in `workspace\`.

## Build

Requires the Roslyn C# compiler from Visual Studio 2022 Build Tools (or any VS 2022 edition). No NuGet or .NET SDK is needed.

```
build.cmd              # build bin\IsoToolkit.exe and run tests
build.cmd -SkipTests   # build only
```

## Safety design

- The original ISO or folder is never modified; all work happens in `workspace\`.
- External tools run without a shell; arguments are built by the app.
- Registry tweaks are applied offline to loaded image hives under a temporary key, which is always unloaded; the host registry is untouched.
- Nothing is pre-selected. Security/update disabling tweaks (Defender, SmartScreen, UAC, firewall, Windows Update) are opt-in.
- `autounattend.xml` contains no script files; only optional LabConfig `reg add` commands and `fsutil` 8.3-name commands.
- Unattended setup wipes disk 0 and warns about it.

## Notes

- x64 media only; the input ISO must use UDF (standard for Windows 10/11 media).
- `install.esd` → `install.wim` conversion is experimental.
- Only provisioned apps, `Windows\SystemApps` folders and capabilities are removed; deep WinSxS cleanup is not included.
- Existing 8.3 short names inside `install.wim` are not stripped.
- Drivers, updates and language packs are not integrated yet.

## Credits

Ideas from [rentry.org/LTSC](https://rentry.org/LTSC), [schneegans.de/windows/unattend-generator](https://schneegans.de/windows/unattend-generator/) and [schneegans.de/windows/no-8.3](https://schneegans.de/windows/no-8.3/). No code was copied.

Development switches: `--screenshots <dir>` renders demo screenshots; `--selftest <file>` writes a startup report.
