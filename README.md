# ISO Toolkit

A clean-room, plain C# (.NET Framework 4.8, WinForms) toolkit to slim down and
configure **Windows 10 and Windows 11** installation media (ISO images) before
install.

Everything runs on built-in Windows facilities: `dism.exe`, `reg.exe`, a built-in
UDF reader for extracting ISO contents, and Microsoft's official `oscdimg.exe`
(Windows ADK Deployment Tools) for building the final ISO. There is no PowerShell
script, no service hijack, no downloaded helper, no telemetry and no third-party
executable except Microsoft's own `oscdimg.exe` (see `Bin\PROVENANCE.txt`).

| Source | Slim |
|---|---|
| ![source](docs/screen-source.png) | ![slim](docs/screen-slim.png) |
| **Configure — Registry tweaks** | **Configure — Unattended setup** |
| ![configure](docs/screen-configure.png) | ![unattended](docs/screen-unattended.png) |
| **Apply & Build** | |
| ![apply](docs/screen-apply.png) | |

## Features

| Step | What it does |
|------|--------------|
| **1 Source** | Pick a Windows 10/11 `.iso` or an extracted media folder. The ISO **SHA256 hash is displayed** as soon as you browse to it and logged on extraction so you can verify the image. An ISO is read **directly through its UDF file system** (no virtual-disk mount, no admin rights needed for this step) and copied into `workspace\iso`; originals stay untouched. Lists every edition in `sources\install.wim` (index, name, description, size) and pre-selects *IoT Enterprise LTSC → Enterprise LTSC → Pro → first* (longest servicing first). Mounts the chosen edition read-write with DISM (requires administrator rights). Detects the image OS and build (Windows 10 vs 11). `install.esd` can be converted to `install.wim` (experimental). |
| **2 Slim** | Three full-page sub-tabs so every list uses the whole pane — tab labels show live counts. In every list a tick means **remove** and an empty box means **keep**: the first column is headed **Remove**, the toolbar reads *N to remove · N kept*, and every tab states it in one line. Nothing is pre-selected; tick only what you want removed. **Provisioned apps**: provisioned Appx packages with friendly names, categories, version and package name. **System apps**: all inbox folders under `Windows\SystemApps` (the apps LTSC-style images actually carry), shown with friendly name, status (`Remove (optional)` / `Caution (essential)` / `Caution (uncatalogued)`) and description; nothing is locked — any row can be ticked. Essential shell/setup components and uncatalogued folders are flagged **Caution** in orange and trigger an extra warning in the Apply confirmation and summary if you choose to remove them. **Optional capabilities** (`dism /Remove-Capability`) with friendly names and descriptions. Every listing has **Toggle all** (selects every row, or clears everything when all rows are already selected) and **Reload lists**. |
| **3 Configure** | Two sub-tabs with distinct jobs — there is nothing to apply twice. **Registry tweaks**: every image setting lives here (41 opt-in tweaks), applied offline to the mounted image's hives (SOFTWARE, SYSTEM, DEFAULT, default-user NTUSER.DAT) when you press Apply, with or without an answer file. Groups: **Privacy** (telemetry, ad ID, web search/Cortana, consumer features, suggestions, feedback, activity history, Delivery Optimization, Explorer ads), **Explorer / UX** (file extensions, hidden files, protected OS files, info tips, This PC, recent docs, classic context menu, taskbar left, Widgets, Task View, End task, taskbar search box, dark theme, Game DVR, BypassNRO), **Services & system** (8.3 names, long paths, last-access, automatic restart sign-on, device encryption, Fast Startup, Sync Center, optional services), **Windows Update** (manual approval, exclude drivers, disable Windows Update and its services), **Security** (disable Windows Defender, SmartScreen, UAC and Windows Firewall) and **Microsoft Edge**. Win11-only tweaks are filtered by the detected build; nothing is pre-selected. **Unattended setup**: only the `autounattend.xml` installer parameters — enable, UI/system/user language, keyboard layout, time zone, computer name, local admin account + password, UEFI GPT or BIOS MBR disk layout, optional **product key**, optional **Windows 11 requirement bypass** and optional **disable 8.3 short file names** (fsutil commands in the specialize pass). |
| **4 Apply & Build** | Shows a summary of pending changes. Applies app removals, capability removals, tweaks and `autounattend.xml` in one pass, then saves (commits) or discards the mounted image. Builds a dual-boot (BIOS + UEFI) ISO with `oscdimg.exe` and prints its SHA256. |

## About oscdimg.exe

`oscdimg.exe` is **Microsoft's CD/DVD Premastering Utility**, the official command-line
tool from the Windows ADK (Deployment Tools) that creates ISO-9660/UDF disc images.
Windows itself has no built-in command for producing a *bootable* ISO, so a tool is
needed only for the last step ("Build bootable ISO"). ISO Toolkit calls it as:

```
oscdimg.exe -bootdata:2#p0,e,b"<iso>\boot\etfsboot.com"#pEF,e,b"<iso>\efi\microsoft\boot\efisys.bin"
            -m -o -u2 -udfver102 -h -l"<label>" "<iso>" "<out.iso>"
```

The boot images (`boot\etfsboot.com` for BIOS, `efi\microsoft\boot\efisys.bin` for
UEFI) come from the Windows media itself; oscdimg embeds them as El Torito boot
entries and writes the ISO 9660 + UDF file system (UDF is required because
`install.wim` is larger than 4 GB).

The copy in `Bin\oscdimg.exe` was extracted from Microsoft's official Windows 11 ADK
download (version 10.1.26100.9457), is Authenticode-valid, signed by Microsoft
Corporation (2.56.0.1010, x64) and every download step is documented with hashes in
`Bin\PROVENANCE.txt`. The toolkit does not depend on that copy: it also auto-detects
an installed Windows ADK, a copy in `Bin\`, or any `oscdimg.exe` you browse to in
step 4 (the path is saved to `settings.json`).

## Clues and references

Ideas were taken from these public guides (no code was copied):

* [rentry.org/LTSC](https://rentry.org/LTSC) — verify the ISO hash, prefer *Windows 10/11 IoT Enterprise LTSC*,
  disable 8.3 names / Sync Center, manual control over Windows Update, optional background services.
* [schneegans.de/windows/unattend-generator](https://schneegans.de/windows/unattend-generator/) — Windows 11
  requirement bypass commands (`HKLM\SYSTEM\Setup\LabConfig` in the Windows PE pass), optional product key, and the
  File Explorer / Taskbar & Start / System setting ideas (hidden files, info tips, Task View, End task, taskbar search
  box, theme, device encryption, Fast Startup, Edge background mode, …). Those are implemented as offline image
  tweaks on the Registry tweaks tab so they work with or without an answer file.
* [schneegans.de/windows/no-8.3](https://schneegans.de/windows/no-8.3/) — background on 8.3 name creation. The
  `Disable 8.3 short file names (NTFS)` tweak sets `NtfsDisable8dot3NameCreation=1` in the offline SYSTEM hive.
  This stops *new* 8.3 names on all volumes; the short names that already exist inside `install.wim` are not
  stripped offline (Windows strips them during Setup only with a PE-stage script).

## Building

Requirements: Windows 10/11 x64 and the **Roslyn C# compiler** that ships with
Visual Studio 2022 Build Tools (or any VS 2022 edition). The .NET Framework 4.8
runtime is part of Windows 10 1903+ / Windows 11 and is all that is needed to run
the app.

```
build.cmd              # builds bin\IsoToolkit.exe and runs the test suite
build.cmd -SkipTests   # app only
```

The build script calls `csc.exe` directly (no NuGet, no dotnet SDK). Output:

```
bin\IsoToolkit.exe         the application (~200 KB)
bin\IsoToolkit.exe.config  long-path support for .NET Framework
bin\oscdimg.exe            official Microsoft ISO builder (see Bin\PROVENANCE.txt)
bin\PROVENANCE.txt         download chain and hashes for oscdimg.exe
tests\IsoToolkit.Tests\bin\IsoToolkit.Tests.exe   unit / integration tests
```

## Usage

1. Run `bin\IsoToolkit.exe`. It starts unelevated; **extracting an ISO works right
   away**. For DISM steps (listing editions, mounting, applying) click
   **Restart as Administrator** in the header.
2. **Source**: browse to a Windows 10/11 ISO and click *Extract ISO to workspace*.
   Extraction reads the UDF file system directly (works on hosts where virtual-disk
   ISO mounting is unavailable). After restarting as Administrator the workspace
   media loads automatically; choose an edition and click *Mount selected edition*
   (or go straight to step 4; *Apply changes* mounts automatically).
3. **Slim**: tick what should be **removed** (ticked = removed, unticked = kept) in
   the Provisioned apps, System apps and Optional capabilities sub-tabs. On LTSC
   media the Provisioned apps tab is empty (normal); the app switches to System
   apps automatically.
4. **Configure**: tick the tweaks to apply (opt-in), optionally enable the
   unattended answer file (including the optional 8.3-name disable).
5. **Apply & Build**: *Apply changes to mounted image* → review the log →
   *Save & unmount (commit)* → *Build bootable ISO* (oscdimg itself needs no admin
   rights).

Settings live in `settings.json` next to `bin` (workspace path, oscdimg path).
Workspace layout:

```
workspace\iso\       extracted media (install.wim, autounattend.xml, ...)
workspace\mount\     mounted image (while editing)
workspace\output\    built ISOs
workspace\logs\      itk_YYYYMMDD_HHmmss.log
workspace\state.json selected source / edition / mount state
```

## Safety design

* The original ISO or folder is never modified; all work happens in `workspace`.
* All external tools are started without a shell (`UseShellExecute = false`);
  arguments are built by the app, never from scripts found in media or packs.
* Registry tweaks are written to temporary keys (`HKLM\ITK_OFFLINE_<pid>_...`)
  after loading an image hive file, and the key is always unloaded afterwards.
  The host's own registry values are not edited.
* Security and update disabling tweaks (Windows Defender, SmartScreen, UAC,
  Windows Firewall, Windows Update) are available as opt-in Registry tweaks, just
  like MSMG Toolkit / NTLite / Optimize-Offline. Nothing is pre-selected; read each
  tweak's description before ticking it.
* `autounattend.xml` contains no script files and no PowerShell. The only commands
  it can carry are the three `reg add HKLM\SYSTEM\Setup\LabConfig` lines in the
  windowsPE pass (when *Bypass Windows 11 requirements check* is ticked) and two
  `fsutil.exe` lines in the specialize pass (when *Disable 8.3 short file names* is
  ticked). Everything else is plain settings XML; all tweaks are applied by the
  toolkit to the mounted image's offline hives instead.
* One setting, one place: image tweaks live only on the **Registry tweaks** tab,
  answer-file installer parameters only on the **Unattended setup** tab.
* Unattended mode wipes **disk 0**; the app warns about this on the checkbox,
  in the summary and in the annotation text.

## Limitations / roadmap

* Input ISO must contain a UDF file system (standard for Windows 10/11 media; the
  sector-by-sector reader supports UDF 1.02 with 2048-byte blocks).
* x64 (amd64) media only; ARM64 is not handled.
* `install.esd` → `install.wim` conversion relies on DISM `/Export-Image` and is
  marked experimental (encrypted Store ESD files are not supported).
* Only provisioned (new-user) apps, curated inbox system apps (`Windows\SystemApps`)
  and capabilities are removed; deep WinSxS component removal / component cleanup
  are not included. System app folders are deleted from the mounted image only when
  the change is committed. No system app is locked: essential shell/setup
  components and apps missing from the curated catalog are flagged *Caution* and
  warned about in the confirmation before removal.
* Windows 11 22H2+ OOBE may still require a network connection on some builds
  before the local account is picked up; enable the `BypassNRO` tweak or rely on
  the local account created by the unattended answer file (recent 24H2 builds may
  ignore `BypassNRO`).
* Existing 8.3 short names stored in the WIM are not removed offline; the
  `ntfs-8dot3` tweak disables creation of new ones, and the unattended setup option
  runs `fsutil.exe 8dot3name set C: 1` and `fsutil.exe behavior set disable8dot3 1`
  in the specialize pass (it does not strip existing names either).
* Integration of drivers, updates, language packs and inbox apps is planned for
  a later version (the UI leaves room for an *Integrate* step).
* DISM requires an elevated process even to list editions; unelevated, the app
  extracts media and (re)builds ISOs only.

## Source layout

```
src\IsoToolkit\Core\          engine (no WinForms references, unit-tested)
  CommandRunner.cs            shell-free process runner with streamed output
  DismParser.cs / Models.cs   DISM output parsers and data models
  ImageService.cs             DISM wrapper: editions, mount, apps, system apps, capabilities, ESD export
  UdfIso.cs                   read-only UDF 1.02 reader (no mounting, files > 4 GB)
  MediaExtractor.cs           media extraction / copy with progress, free-space check, long paths
  OfflineHive.cs              reg.exe load/unload of image hives under HKLM\ITK_OFFLINE_*
  TweakEngine.cs              applies tweaks, resolves CurrentControlSet, always unloads
  UnattendedBuilder.cs        autounattend.xml generator (UEFI GPT / BIOS MBR, local account,
                              product key, optional LabConfig bypass, optional fsutil 8.3 disable)
  IsoBuilder.cs               oscdimg discovery, arguments, build, SHA256
  Workspace.cs / Environment.cs / PathUtil.cs / Catalogs\*
src\IsoToolkit\UI\            WinForms UI (hand-coded layout, no designer files)
tests\IsoToolkit.Tests\       console test runner (no external packages)
```

Hidden switches used for development: `--screenshots <dir>` renders demo data of
all four steps to PNG files; `--selftest <file>` runs the real startup path
offscreen and writes a short status report.
