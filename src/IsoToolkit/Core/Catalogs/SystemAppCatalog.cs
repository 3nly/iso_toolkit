using System;
using System.Collections.Generic;
using System.Linq;

namespace IsoToolkit.Core
{
    public sealed class SystemAppCatalogInfo
    {
        public string FriendlyName { get; set; }
        public string Description { get; set; }
        /// <summary>Essential shell / OOBE component: removed only on explicit request, with a caution.</summary>
        public bool Essential { get; set; }
        /// <summary>Folder not in the curated catalog: removable, but flagged as a caution.</summary>
        public bool Uncatalogued { get; set; }
        public bool Recommended { get; set; }
        public bool Caution { get { return Essential || Uncatalogued; } }
    }

    /// <summary>
    /// Curated knowledge about inbox system apps stored in Windows\SystemApps.
    /// Removal deletes the app folder from the mounted image (the same approach as
    /// MSMG Toolkit / NTLite). Nothing is locked: every folder can be removed on
    /// request; essential shell/setup components and uncatalogued folders are simply
    /// flagged Caution and are never pre-selected.
    /// </summary>
    public static class SystemAppCatalog
    {
        private sealed class Entry
        {
            public string Prefix;
            public string Friendly;
            public string Description;
            public bool Essential;
            public bool Recommended;
            public Entry(string prefix, string friendly, string description, bool isEssential, bool recommended)
            {
                Prefix = prefix; Friendly = friendly; Description = description; Essential = isEssential; Recommended = recommended;
            }
        }

        private static readonly Entry[] Entries =
        {
            // ---------------- removable: recommended for slimmed desktop installs
            new Entry("Microsoft.XboxGameCallableUI", "Xbox Game UI", "Xbox game callable UI component.", false, true),
            new Entry("Microsoft.Windows.PeopleExperienceHost", "People pane", "People / contacts flyout used by the taskbar People button.", false, true),
            new Entry("ParentalControls", "Parental Controls", "Family Safety / parental controls shell component.", false, true),
            new Entry("Microsoft.Windows.CallingShellApp", "Calling shell", "Calling UI host (phone / Your Phone calling).", false, true),
            new Entry("MicrosoftWindows.Client.WebExperience", "Widgets host (Windows 11)", "Widgets / news and interests host (Windows 11).", false, true),

            // ---------------- removable: optional, user decides
            new Entry("Microsoft.MicrosoftEdge", "Edge system stub", "System app stub for Edge (the Edge desktop app in Program Files (x86)\\Microsoft\\Edge is NOT removed by this).", false, false),
            new Entry("Microsoft.MicrosoftEdgeDevToolsClient", "Edge DevTools client", "Legacy Edge developer tools client.", false, false),
            new Entry("Microsoft.MicrosoftEdge.Stable", "Edge Stable system components", "System components of the Edge Stable app.", false, false),
            new Entry("Microsoft.Windows.AssignedAccessLockApp", "Assigned Access lock app", "Kiosk / assigned access lock screen app.", false, false),
            new Entry("Microsoft.Windows.AddSuggestedFoldersToLibraryDialog", "'Add suggested folders' dialog", "Dialog offering to add folders to the Library.", false, false),
            new Entry("microsoft.windows.narratorquickstart", "Narrator quick start", "Narrator first-run quick start.", false, false),
            new Entry("Microsoft.Windows.XGpuEjectDialog", "External GPU eject dialog", "Dialog for safely removing an external GPU.", false, false),
            new Entry("MicrosoftWindows.UndockedDevKit", "Undocked DevKit (UDK)", "Undocked DevKit shell component.", false, false),
            new Entry("Microsoft.Windows.CapturePicker", "Capture picker", "Picker used by screen capture / Snipping Tool.", false, false),
            new Entry("Microsoft.Windows.PinningConfirmationDialog", "Pin confirmation dialog", "Confirmation dialog shown when pinning apps.", false, false),
            new Entry("NcsiUwpApp", "Network status indicator (NCSI)", "Network connectivity status UI; removing breaks the taskbar network icon.", false, false),
            new Entry("Microsoft.Windows.Search", "Windows Search UI", "Start / taskbar search UI; removing disables search (Windows 10).", false, false),
            new Entry("Microsoft.Windows.SecHealthUI", "Windows Security app", "UI app for Windows Security. Defender services and policies are NOT changed.", false, false),

            // ---------------- caution: essential for setup / shell / sign-in (still removable on request)
            new Entry("Microsoft.LockApp", "Lock screen", "Lock screen host.", true, false),
            new Entry("Microsoft.Windows.StartMenuExperienceHost", "Start menu", "Start menu host.", true, false),
            new Entry("ShellExperienceHost", "Shell experience host", "Taskbar, Action Center and flyouts host.", true, false),
            new Entry("Microsoft.Windows.CloudExperienceHost", "Cloud Experience Host", "OOBE / Microsoft account sign-in host.", true, false),
            new Entry("Microsoft.Windows.ContentDeliveryManager", "Content Delivery Manager", "Shell component required during Windows setup.", true, false),
            new Entry("Microsoft.Windows.OOBENetworkCaptivePortal", "OOBE captive portal", "Required during Windows setup (OOBE).", true, false),
            new Entry("Microsoft.Windows.OOBENetworkConnectionFlow", "OOBE network connection flow", "Required during Windows setup (OOBE).", true, false),
            new Entry("Microsoft.Windows.AppResolverUX", "App resolver (Open with)", "The 'How do you want to open this?' dialog.", true, false),
            new Entry("Microsoft.Windows.AppRep.ChxApp", "App reputation prompt", "SmartScreen app reputation prompt host.", true, false),
            new Entry("Microsoft.Windows.FilePicker", "File picker", "File open/save picker host.", true, false),
            new Entry("Microsoft.Windows.FileExplorer", "File Explorer picker host", "Explorer file picker host.", true, false),
            new Entry("Microsoft.Win32WebViewHost", "Win32 WebView host", "WebView host used by many apps.", true, false),
            new Entry("Microsoft.AAD.BrokerPlugin", "Azure AD broker", "Work / school account sign-in broker.", true, false),
            new Entry("Microsoft.AccountsControl", "Accounts control", "Account control / Windows Hello prompts.", true, false),
            new Entry("Microsoft.BioEnrollment", "Windows Hello enrollment", "Biometric sign-in setup host.", true, false),
            new Entry("microsoft.creddialoghost", "Credential dialog host", "Credential prompt host.", true, false),
            new Entry("Microsoft.AsyncTextService", "Async text service", "Text input service.", true, false),
            new Entry("Microsoft.ECApp", "ECApp shell helper", "Windows shell helper.", true, false),
            new Entry("Windows.CBSPreview", "CBS preview host", "Component Based Servicing preview host.", true, false),
            new Entry("MicrosoftWindows.Client.CBS", "Windows Client CBS", "Windows shell / search client component (Windows 10 2004+).", true, false),
            new Entry("MicrosoftWindows.Client.Core", "Windows Client Core", "Core Windows 11 shell component.", true, false),
            new Entry("MicrosoftWindows.Client.FileExp", "File Explorer XAML host", "Windows 11 File Explorer host.", true, false),
            new Entry("MicrosoftWindows.Client.OOBE", "Windows 11 OOBE host", "Windows 11 out-of-box experience host.", true, false),
            new Entry("Microsoft.UI.Xaml.CBS", "WinUI 2 CBS runtime", "WinUI runtime used by shell components.", true, false)
        };

        private static readonly Dictionary<string, Entry> Map = Entries
            .GroupBy(e => e.Prefix, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        /// <summary>"Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy" -> "Microsoft.Windows.StartMenuExperienceHost"</summary>
        public static string PrefixOf(string folderName)
        {
            if (string.IsNullOrEmpty(folderName)) return string.Empty;
            int i = folderName.IndexOf('_');
            return i > 0 ? folderName.Substring(0, i) : folderName;
        }

        /// <summary>
        /// Matches a folder name. Unknown folders are flagged as uncatalogued (caution) but remain removable.
        /// </summary>
        public static SystemAppCatalogInfo Match(string folderName)
        {
            string prefix = PrefixOf(folderName);
            Entry e;
            if (Map.TryGetValue(prefix, out e))
            {
                return new SystemAppCatalogInfo
                {
                    FriendlyName = e.Friendly,
                    Description = e.Description,
                    Essential = e.Essential,
                    Uncatalogued = false,
                    Recommended = e.Recommended && !e.Essential
                };
            }
            return new SystemAppCatalogInfo
            {
                FriendlyName = prefix,
                Description = "Not in the curated catalog — check what it does before removing.",
                Essential = false,
                Uncatalogued = true,
                Recommended = false
            };
        }

        public static IEnumerable<string> KnownPrefixes
        {
            get { return Map.Keys; }
        }
    }
}
