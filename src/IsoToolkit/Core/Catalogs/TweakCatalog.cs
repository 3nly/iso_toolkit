using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace IsoToolkit.Core
{
    public enum TweakOsScope { All, Win10Only, Win11Only }

    public sealed class RegistryEdit
    {
        public HiveKind Hive { get; set; }
        public string KeyPath { get; set; }
        public string ValueName { get; set; }
        public RegistryValueKind Kind { get; set; }
        public object Value { get; set; }

        public RegistryEdit(HiveKind hive, string keyPath, string valueName, RegistryValueKind kind, object value)
        {
            Hive = hive; KeyPath = keyPath; ValueName = valueName; Kind = kind; Value = value;
        }
    }

    public sealed class TweakDefinition
    {
        public string Id { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public TweakOsScope Scope { get; set; }
        public RegistryEdit[] Edits { get; set; }

        public bool AppliesTo(int buildNumber)
        {
            if (Scope == TweakOsScope.All) return true;
            if (Scope == TweakOsScope.Win11Only) return buildNumber >= 22000;
            return buildNumber > 0 && buildNumber < 22000;
        }

        public string ScopeDisplay
        {
            get
            {
                switch (Scope)
                {
                    case TweakOsScope.Win10Only: return "Win 10 only";
                    case TweakOsScope.Win11Only: return "Win 11 only";
                    default: return "Win 10 / 11";
                }
            }
        }
    }

    /// <summary>
    /// Curated, opt-in offline registry tweaks. Each tweak is applied to offline image hives only.
    /// </summary>
    public static class TweakCatalog
    {
        private const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string ContentDelivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private static RegistryEdit Dword(HiveKind hive, string key, string name, int value)
        {
            return new RegistryEdit(hive, key, name, RegistryValueKind.DWord, value);
        }

        private static RegistryEdit Str(HiveKind hive, string key, string name, string value)
        {
            return new RegistryEdit(hive, key, name, RegistryValueKind.String, value);
        }

        /// <summary>Applies an edit to both the default-user hive and every new user's profile hive.</summary>
        private static RegistryEdit[] ForUsers(string key, string name, RegistryValueKind kind, object value)
        {
            return new[]
            {
                new RegistryEdit(HiveKind.DefaultProfile, key, name, kind, value),
                new RegistryEdit(HiveKind.DefaultUser, key, name, kind, value)
            };
        }

        private static RegistryEdit[] Concat(params RegistryEdit[][] groups)
        {
            return groups.SelectMany(g => g).ToArray();
        }

        private static RegistryEdit[] One(params RegistryEdit[] edits) { return edits; }

        public static readonly TweakDefinition[] All = BuildAll();

        private static TweakDefinition[] BuildAll()
        {
            var list = new List<TweakDefinition>();

            // ------------------------------------------------------------------ Privacy
            list.Add(new TweakDefinition
            {
                Id = "telemetry",
                Category = "Privacy",
                Title = "Disable telemetry and DiagTrack",
                Description = "Sets AllowTelemetry to 0 (Security) by policy and disables the DiagTrack service.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\DiagTrack", "Start", 4))
            });

            list.Add(new TweakDefinition
            {
                Id = "ad-id",
                Category = "Privacy",
                Title = "Disable advertising ID and tailored experiences",
                Description = "Turns off the per-user advertising ID used across Windows apps.",
                Scope = TweakOsScope.All,
                Edits = Concat(
                    ForUsers(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", RegistryValueKind.DWord, 0),
                    ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", RegistryValueKind.DWord, 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "web-search",
                Category = "Privacy",
                Title = "Disable web search, Bing and Cortana in Start/Search",
                Description = "Keeps search local: no Bing web results, no Cortana, no search-location tracking.",
                Scope = TweakOsScope.All,
                Edits = Concat(
                    One(
                        Dword(HiveKind.Software, @"Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1),
                        Dword(HiveKind.Software, @"Policies\Microsoft\Windows\Windows Search", "ConnectedSearchUseWeb", 0),
                        Dword(HiveKind.Software, @"Policies\Microsoft\Windows\Windows Search", "AllowCortana", 0),
                        Dword(HiveKind.Software, @"Policies\Microsoft\Windows\Windows Search", "AllowSearchToUseLocation", 0)),
                    ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", RegistryValueKind.DWord, 0),
                    ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Search", "CortanaConsent", RegistryValueKind.DWord, 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "consumer-features",
                Category = "Privacy",
                Title = "Disable automatic app suggestions and consumer features",
                Description = "Stops Windows from silently installing promoted apps and 'suggested' content.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\CloudContent", "DisableSoftLanding", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\CloudContent", "DisableCloudOptimizedContent", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "content-suggestions",
                Category = "Privacy",
                Title = "Disable tips, suggestions and Start recommendations",
                Description = "Turns off 'Suggested' notifications, Start menu recommendations and soft landing tips for users.",
                Scope = TweakOsScope.All,
                Edits = Concat(
                    ForUsers(ContentDelivery, "SubscribedContent-338388Enabled", RegistryValueKind.DWord, 0),
                    ForUsers(ContentDelivery, "SubscribedContent-338389Enabled", RegistryValueKind.DWord, 0),
                    ForUsers(ContentDelivery, "SubscribedContent-353698Enabled", RegistryValueKind.DWord, 0),
                    ForUsers(ContentDelivery, "SystemPaneSuggestionsEnabled", RegistryValueKind.DWord, 0),
                    ForUsers(ContentDelivery, "SoftLandingEnabled", RegistryValueKind.DWord, 0),
                    ForUsers(ContentDelivery, "SilentInstalledAppsEnabled", RegistryValueKind.DWord, 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "feedback",
                Category = "Privacy",
                Title = "Disable Windows feedback prompts",
                Description = "Prevents Windows from periodically asking for feedback.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.Software, @"Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "activity-history",
                Category = "Privacy",
                Title = "Disable activity history upload",
                Description = "Stops publishing and uploading user activities to the Microsoft account cloud.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\System", "UploadUserActivities", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "delivery-optimization",
                Category = "Privacy",
                Title = "Disable Delivery Optimization peer-to-peer sharing",
                Description = "Restricts update delivery to plain HTTP from Microsoft instead of sharing with other PCs.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.Software, @"Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "explorer-ads",
                Category = "Privacy",
                Title = "Disable File Explorer sync-provider notifications (ads)",
                Description = "Removes OneDrive/Office promotional notifications inside File Explorer.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "ShowSyncProviderNotifications", RegistryValueKind.DWord, 0)
            });

            // ------------------------------------------------------------------ Explorer / UX
            list.Add(new TweakDefinition
            {
                Id = "file-extensions",
                Category = "Explorer / UX",
                Title = "Show file extensions in File Explorer",
                Description = "Displays known file name extensions (e.g. .exe, .txt) in Explorer.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "HideFileExt", RegistryValueKind.DWord, 0)
            });

            list.Add(new TweakDefinition
            {
                Id = "explorer-this-pc",
                Category = "Explorer / UX",
                Title = "Open File Explorer to 'This PC'",
                Description = "Makes new Explorer windows start at This PC instead of Quick Access / Home.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "LaunchTo", RegistryValueKind.DWord, 1)
            });

            list.Add(new TweakDefinition
            {
                Id = "game-dvr",
                Category = "Explorer / UX",
                Title = "Disable Game DVR background recording",
                Description = "Turns off Game DVR capture and the Xbox Game Bar background recorder.",
                Scope = TweakOsScope.All,
                Edits = Concat(
                    ForUsers(@"System\GameConfigStore", "GameDVR_Enabled", RegistryValueKind.DWord, 0),
                    ForUsers(@"System\GameConfigStore", "GameDVR_FSEBehaviorMode", RegistryValueKind.DWord, 2),
                    ForUsers(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", RegistryValueKind.DWord, 0),
                    One(Dword(HiveKind.Software, @"Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0)))
            });

            list.Add(new TweakDefinition
            {
                Id = "recent-files",
                Category = "Explorer / UX",
                Title = "Stop tracking recent documents in Explorer",
                Description = "Disables recent-documents tracking used by Quick Access / Home.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "Start_TrackDocs", RegistryValueKind.DWord, 0)
            });

            list.Add(new TweakDefinition
            {
                Id = "dark-mode",
                Category = "Explorer / UX",
                Title = "Use dark theme for Windows and apps",
                Description = "Sets the default app and system theme to dark for new users.",
                Scope = TweakOsScope.All,
                Edits = Concat(
                    ForUsers(Personalize, "AppsUseLightTheme", RegistryValueKind.DWord, 0),
                    ForUsers(Personalize, "SystemUsesLightTheme", RegistryValueKind.DWord, 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "taskbar-align-left",
                Category = "Explorer / UX",
                Title = "Align taskbar icons to the left (Windows 11)",
                Description = "Restores the left-aligned taskbar layout on Windows 11.",
                Scope = TweakOsScope.Win11Only,
                Edits = ForUsers(Advanced, "TaskbarAl", RegistryValueKind.DWord, 0)
            });

            list.Add(new TweakDefinition
            {
                Id = "win11-classic-menu",
                Category = "Explorer / UX",
                Title = "Restore classic right-click context menu (Windows 11)",
                Description = "Brings back the full Windows 10 style context menu on Windows 11.",
                Scope = TweakOsScope.Win11Only,
                Edits = ForUsers(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", RegistryValueKind.String, "")
            });

            list.Add(new TweakDefinition
            {
                Id = "win11-widgets",
                Category = "Explorer / UX",
                Title = "Disable Widgets (Windows 11)",
                Description = "Hides the news / weather widgets board via the AllowNewsAndInterests policy.",
                Scope = TweakOsScope.Win11Only,
                Edits = One(Dword(HiveKind.Software, @"Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "win11-bypass-nro",
                Category = "Explorer / UX",
                Title = "Allow Windows 11 OOBE without internet (BypassNRO)",
                Description = "Enables the 'I don't have internet' local-account path in OOBE. Newer 24H2 builds may ignore it; the unattended setup also creates a local account directly.",
                Scope = TweakOsScope.Win11Only,
                Edits = One(Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\OOBE", "BypassNRO", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "explorer-hidden",
                Category = "Explorer / UX",
                Title = "Show hidden files and folders",
                Description = "Makes hidden items visible in File Explorer for new users.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "Hidden", RegistryValueKind.DWord, 1)
            });

            list.Add(new TweakDefinition
            {
                Id = "explorer-superhidden",
                Category = "Explorer / UX",
                Title = "Show protected operating system files",
                Description = "Also shows protected OS files such as desktop.ini (pairs with 'Show hidden files').",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "ShowSuperHidden", RegistryValueKind.DWord, 1)
            });

            list.Add(new TweakDefinition
            {
                Id = "explorer-infotip",
                Category = "Explorer / UX",
                Title = "Hide pop-up descriptions in Explorer",
                Description = "Disables the tooltip description shown when hovering folders and desktop items.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "ShowInfoTip", RegistryValueKind.DWord, 0)
            });

            list.Add(new TweakDefinition
            {
                Id = "taskbar-taskview",
                Category = "Explorer / UX",
                Title = "Hide the Task View button",
                Description = "Removes the Task View button from the taskbar.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(Advanced, "ShowTaskViewButton", RegistryValueKind.DWord, 0)
            });

            list.Add(new TweakDefinition
            {
                Id = "win11-endtask",
                Category = "Explorer / UX",
                Title = "Show 'End task' in the taskbar menu (Windows 11)",
                Description = "Adds an 'End task' entry to the right-click menu of taskbar apps.",
                Scope = TweakOsScope.Win11Only,
                Edits = ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", RegistryValueKind.DWord, 1)
            });

            list.Add(new TweakDefinition
            {
                Id = "taskbar-search-icon",
                Category = "Explorer / UX",
                Title = "Taskbar search: icon only (no search box)",
                Description = "Shrinks the taskbar search box to a single icon (SearchboxTaskbarMode=1). Pick at most one taskbar search tweak.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", RegistryValueKind.DWord, 1)
            });

            list.Add(new TweakDefinition
            {
                Id = "taskbar-search-hidden",
                Category = "Explorer / UX",
                Title = "Taskbar search: hide button completely",
                Description = "Hides the taskbar search box and icon (SearchboxTaskbarMode=0). Pick at most one taskbar search tweak.",
                Scope = TweakOsScope.All,
                Edits = ForUsers(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", RegistryValueKind.DWord, 0)
            });

            // ------------------------------------------------------------------ Services & system
            list.Add(new TweakDefinition
            {
                Id = "ntfs-8dot3",
                Category = "Services & system",
                Title = "Disable 8.3 short file names (NTFS)",
                Description = "NtfsDisable8dot3NameCreation=1 stops new 8.3 names such as PROGRA~1 on all volumes. Existing short names already stored inside install.wim are not stripped.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.System, @"CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "long-paths",
                Category = "Services & system",
                Title = "Enable long paths (Win32)",
                Description = "Sets LongPathsEnabled=1 so apps and .NET APIs can use paths longer than 260 characters.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.System, @"CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "last-access",
                Category = "Services & system",
                Title = "Disable NTFS last-access timestamp updates",
                Description = "Equivalent to 'fsutil behavior set disableLastAccess 1': NTFS stops updating last-access times on every file read.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.System, @"CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", unchecked((int)0x80000003)))
            });

            list.Add(new TweakDefinition
            {
                Id = "restart-signon",
                Category = "Services & system",
                Title = "Disable automatic sign-in after a restart",
                Description = "Prevents Windows from automatically signing in the last user and restoring apps after an unexpected restart.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "DisableAutomaticRestartSignOn", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "fast-startup",
                Category = "Services & system",
                Title = "Disable Fast Startup (hiberboot)",
                Description = "Makes Shut down a full shutdown instead of hybrid hibernation (useful for dual-boot systems).",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.System, @"CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "sync-center",
                Category = "Services & system",
                Title = "Disable Sync Center autostart (mobsync.exe)",
                Description = "Uses Image File Execution Options to redirect mobsync.exe to systray.exe so Sync Center does not launch at sign-in.",
                Scope = TweakOsScope.All,
                Edits = One(Str(HiveKind.Software, @"Microsoft\Windows NT\CurrentVersion\Image File Execution Options\mobsync.exe", "Debugger", @"%windir%\System32\systray.exe"))
            });

            list.Add(new TweakDefinition
            {
                Id = "optional-services",
                Category = "Services & system",
                Title = "Disable optional background services (safe set)",
                Description = "Sets Start=4 (disabled) for 14 services rarely needed on a desktop: AJRouter, autotimesvc, AssignedAccessManagerSvc, cloudidsvc, CscService (Offline Files), diagnosticshub.standardcollector.service, dmwappushservice, Fax, MapsBroker, perceptionsimulation, PhoneSvc, RemoteRegistry, RetailDemo, RpcLocator.",
                Scope = TweakOsScope.All,
                Edits = new[]
                {
                    "AJRouter", "autotimesvc", "AssignedAccessManagerSvc", "cloudidsvc", "CscService",
                    "diagnosticshub.standardcollector.service", "dmwappushservice", "Fax", "MapsBroker",
                    "perceptionsimulation", "PhoneSvc", "RemoteRegistry", "RetailDemo", "RpcLocator"
                }.Select(s => Dword(HiveKind.System, @"CurrentControlSet\Services\" + s, "Start", 4)).ToArray()
            });

            list.Add(new TweakDefinition
            {
                Id = "device-encryption",
                Category = "Services & system",
                Title = "Prevent automatic BitLocker device encryption",
                Description = "Sets PreventDeviceEncryption=1 so Windows does not turn on automatic device encryption by itself.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.System, @"CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", 1))
            });

            // ------------------------------------------------------------------ Windows Update
            list.Add(new TweakDefinition
            {
                Id = "wu-manual",
                Category = "Windows Update",
                Title = "Notify before downloading updates (manual approval)",
                Description = "Sets AUOptions=2 (notify before download and before install) and blocks automatic restarts while a user is signed in. Policy is honoured on Pro/Enterprise editions; updates still install when you approve them.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate\AU", "AUOptions", 2),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "wu-no-drivers",
                Category = "Windows Update",
                Title = "Exclude drivers from Windows Update",
                Description = "Sets ExcludeWUDriversInQualityUpdate=1 so Windows Update does not offer or install device drivers.",
                Scope = TweakOsScope.All,
                Edits = One(Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1))
            });

            list.Add(new TweakDefinition
            {
                Id = "wu-disable",
                Category = "Windows Update",
                Title = "Disable Windows Update (automatic updates and services)",
                Description = "Sets NoAutoUpdate=1, blocks Windows Update Internet locations and disables wuauserv, UsoSvc and WaaSMedicSvc. Manual update checks may also stop working.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate", "DoNotConnectToWindowsUpdateInternetLocations", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", 1),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\wuauserv", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\UsoSvc", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WaaSMedicSvc", "Start", 4))
            });

            // ------------------------------------------------------------------ Security
            list.Add(new TweakDefinition
            {
                Id = "defender-disable",
                Category = "Security",
                Title = "Disable Windows Defender (policies and services)",
                Description = "Disables Defender antispyware, real-time protection and cloud reporting policies and sets WinDefend, WdNisSvc, Sense, SecurityHealthService, WdBoot, WdFilter and WdNisDrv to disabled (Start=4).",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableAntiSpyware", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableAntiVirus", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableRealtimeMonitoring", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableBehaviorMonitoring", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableIOAVProtection", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableScriptScanning", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableArchiveScanning", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableIntrusionPreventionSystem", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableRemovableDriveScanning", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "DisableBlockAtFirstSeen", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "SubmitSamplesConsent", 2),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender", "MAPSReporting", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableBehaviorMonitoring", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableOnAccessProtection", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableScanOnRealtimeEnable", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Spynet", "SpynetReporting", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows Defender\Spynet", "SubmitSamplesConsent", 2),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WinDefend", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WdNisSvc", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\Sense", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\SecurityHealthService", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WdBoot", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WdFilter", "Start", 4),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\WdNisDrv", "Start", 4))
            });

            list.Add(new TweakDefinition
            {
                Id = "smartscreen-disable",
                Category = "Security",
                Title = "Disable SmartScreen (Windows and Edge)",
                Description = "Turns off SmartScreen app reputation checks, Edge SmartScreen/PUA filtering and the legacy Edge phishing filter.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Windows\System", "EnableSmartScreen", 0),
                    Str(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Explorer", "SmartScreenEnabled", "Off"),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\AppHost", "EnableWebContentEvaluation", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Edge", "SmartScreenEnabled", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Edge", "SmartScreenPuaEnabled", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\MicrosoftEdge\PhishingFilter", "EnabledV9", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "uac-disable",
                Category = "Security",
                Title = "Disable User Account Control (UAC)",
                Description = "Sets EnableLUA=0 and turns off admin consent prompts and secure-desktop prompting. Requires a restart.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 0),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", 0),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorUser", 0),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "PromptOnSecureDesktop", 0),
                    Dword(HiveKind.Software, @"Microsoft\Windows\CurrentVersion\Policies\System", "FilterAdministratorToken", 0))
            });

            list.Add(new TweakDefinition
            {
                Id = "firewall-disable",
                Category = "Security",
                Title = "Disable Windows Firewall (all profiles and service)",
                Description = "Turns off Windows Firewall for Domain, Private and Public profiles and disables the MpsSvc service.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\WindowsFirewall\DomainProfile", "EnableFirewall", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\WindowsFirewall\PrivateProfile", "EnableFirewall", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\WindowsFirewall\StandardProfile", "EnableFirewall", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\WindowsFirewall\PublicProfile", "EnableFirewall", 0),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\DomainProfile", "EnableFirewall", 0),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile", "EnableFirewall", 0),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile", "EnableFirewall", 0),
                    Dword(HiveKind.System, @"CurrentControlSet\Services\MpsSvc", "Start", 4))
            });

            // ------------------------------------------------------------------ Microsoft Edge
            list.Add(new TweakDefinition
            {
                Id = "edge-background",
                Category = "Microsoft Edge",
                Title = "Disable Edge first-run, startup boost and background mode",
                Description = "Skips the Edge first-run experience and stops Edge from pre-launching or running in the background after it is closed.",
                Scope = TweakOsScope.All,
                Edits = One(
                    Dword(HiveKind.Software, @"Policies\Microsoft\Edge", "HideFirstRunExperience", 1),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Edge\Recommended", "BackgroundModeEnabled", 0),
                    Dword(HiveKind.Software, @"Policies\Microsoft\Edge\Recommended", "StartupBoostEnabled", 0))
            });

            return list.ToArray();
        }

        public static TweakDefinition Find(string id)
        {
            return All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }
}
