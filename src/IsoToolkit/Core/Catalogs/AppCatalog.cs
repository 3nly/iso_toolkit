using System;
using System.Collections.Generic;
using System.Linq;

namespace IsoToolkit.Core
{
    public sealed class AppCatalogInfo
    {
        public string FriendlyName { get; set; }
        public string Category { get; set; }
        public bool Recommended { get; set; }
        public string Note { get; set; }
    }

    /// <summary>
    /// Curated knowledge about inbox/provisioned apps found on Windows 10 and Windows 11
    /// media. "Recommended" marks consumer bloat that is safe to remove for most users;
    /// system components, codecs and productivity apps are deliberately NOT recommended.
    /// Matching is by package family name (the part before the first underscore).
    /// </summary>
    public static class AppCatalog
    {
        private sealed class Entry
        {
            public string Family;
            public string Friendly;
            public string Category;
            public bool Recommended;
            public string Note;
            public Entry(string family, string friendly, string category, bool recommended, string note = null)
            {
                Family = family; Friendly = friendly; Category = category; Recommended = recommended; Note = note;
            }
        }

        private static readonly Entry[] Entries =
        {
            // ---- Bing / MSN apps (Windows 10) ----
            new Entry("Microsoft.BingWeather",        "MSN Weather",              "Bing / MSN apps", true,  "News & weather feed app"),
            new Entry("Microsoft.BingNews",           "MSN News",                 "Bing / MSN apps", true,  "News feed app"),
            new Entry("Microsoft.BingSearch",         "Bing Search",              "Bing / MSN apps", true,  "Web results / search highlights component"),
            new Entry("Microsoft.BingFinance",        "MSN Money",                "Bing / MSN apps", true,  "Legacy MSN app"),
            new Entry("Microsoft.BingSports",         "MSN Sports",               "Bing / MSN apps", true,  "Legacy MSN app"),
            new Entry("Microsoft.BingFoodAndDrink",   "MSN Food & Drink",         "Bing / MSN apps", true,  "Legacy MSN app"),
            new Entry("Microsoft.BingHealthAndFitness","MSN Health & Fitness",    "Bing / MSN apps", true,  "Legacy MSN app"),
            new Entry("Microsoft.BingTravel",         "MSN Travel",               "Bing / MSN apps", true,  "Legacy MSN app"),
            new Entry("Microsoft.BingMaps",           "MSN Maps",                 "Bing / MSN apps", true,  "Legacy Maps app"),

            // ---- Consumer / promotional apps ----
            new Entry("Microsoft.GetHelp",            "Get Help",                 "Consumer apps", true,  "Support article viewer"),
            new Entry("Microsoft.Getstarted",         "Tips",                     "Consumer apps", true,  "Tips / Get Started app"),
            new Entry("Microsoft.WindowsFeedbackHub", "Feedback Hub",             "Consumer apps", true,  "Sends feedback to Microsoft"),
            new Entry("Microsoft.MicrosoftOfficeHub", "Microsoft 365 hub",        "Consumer apps", true,  "Promotional Office hub app"),
            new Entry("Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection", "Consumer apps", true, "Card games with ads"),
            new Entry("Microsoft.MicrosoftPowerBIForWindows", "Power BI",          "Consumer apps", true,  "Legacy Power BI app"),
            new Entry("Microsoft.SkypeApp",           "Skype",                    "Consumer apps", true,  "Skype UWP app"),
            new Entry("Microsoft.People",             "People",                   "Consumer apps", true,  "Contacts app"),
            new Entry("Microsoft.windowscommunicationsapps", "Mail and Calendar", "Consumer apps", true,  "Legacy Mail & Calendar UWP app"),
            new Entry("Microsoft.549981C3F5F10",      "Cortana",                  "Consumer apps", true,  "Cortana app"),
            new Entry("Microsoft.YourPhone",          "Phone Link",               "Consumer apps", true,  "Phone linking app"),
            new Entry("Microsoft.ZuneMusic",          "Groove Music / Media Player", "Consumer apps", true, "Music player app"),
            new Entry("Microsoft.ZuneVideo",          "Movies & TV",              "Consumer apps", true,  "Video store app"),
            new Entry("Microsoft.OneConnect",         "OneConnect",               "Consumer apps", true,  "Mobile plans / Wi-Fi app"),
            new Entry("Microsoft.Wallet",             "Wallet",                   "Consumer apps", true,  "Legacy wallet app"),
            new Entry("Microsoft.MicrosoftJournal",   "Microsoft Journal",        "Consumer apps", true,  "Inking journal app"),
            new Entry("Microsoft.Whiteboard",         "Whiteboard",               "Consumer apps", true,  "Collaboration whiteboard"),
            new Entry("Microsoft.Todos",              "Microsoft To Do",          "Consumer apps", true,  "Task list app"),
            new Entry("Microsoft.Messaging",          "Messaging",                "Consumer apps", true,  "Legacy messaging app"),
            new Entry("Microsoft.CommsPhone",         "Phone",                    "Consumer apps", true,  "Legacy phone app"),
            new Entry("Microsoft.WindowsReadingList", "Reading List",             "Consumer apps", true,  "Legacy reading list app"),
            new Entry("Microsoft.WindowsScan",        "Scan",                     "Consumer apps", true,  "Legacy scanner app"),
            new Entry("Microsoft.3DBuilder",          "3D Builder",               "Consumer apps", true,  "Legacy 3D printing app"),
            new Entry("Microsoft.MicrosoftStickyNotes", "Sticky Notes",           "Consumer apps", false, "Notes app - kept by default"),
            new Entry("Microsoft.Office.OneNote",     "OneNote",                  "Consumer apps", true,  "Legacy OneNote UWP app"),
            new Entry("Microsoft.Office.Sway",        "Sway",                     "Consumer apps", true,  "Legacy Sway app"),
            new Entry("Microsoft.OutlookForWindows",  "Outlook (new)",            "Consumer apps", true,  "New Outlook for Windows"),
            new Entry("MicrosoftTeams",               "Microsoft Teams (personal)", "Consumer apps", true, "Teams personal / chat app"),
            new Entry("MSTeams",                      "Microsoft Teams",          "Consumer apps", true,  "Teams work/school app"),
            new Entry("Microsoft.Teams",              "Microsoft Teams",          "Consumer apps", true,  "Teams app"),
            new Entry("Microsoft.MicrosoftTeamsforSurfaceHub", "Teams for Surface Hub", "Consumer apps", true, "Surface Hub only"),
            new Entry("Clipchamp.Clipchamp",          "Clipchamp",                "Consumer apps", true,  "Video editor"),
            new Entry("Microsoft.PowerAutomateDesktop", "Power Automate Desktop", "Consumer apps", true,  "Automation tool"),
            new Entry("MicrosoftCorporationII.MicrosoftFamily", "Microsoft Family", "Consumer apps", true, "Family safety app"),
            new Entry("MicrosoftCorporationII.QuickAssist", "Quick Assist",        "Consumer apps", true,  "Remote assistance app"),
            new Entry("Microsoft.WindowsSubsystemForAndroid", "Windows Subsystem for Android", "Consumer apps", true, "Android app support (Windows 11)"),
            new Entry("Microsoft.Copilot",            "Copilot",                  "Consumer apps", true,  "Copilot app (Windows 11)"),
            new Entry("Microsoft.Microsoft3DViewer",  "3D Viewer",                "Consumer apps", true,  "3D model viewer"),
            new Entry("Microsoft.MixedReality.Portal","Mixed Reality Portal",     "Consumer apps", true,  "Mixed reality portal"),
            new Entry("Microsoft.Print3D",            "Print 3D",                 "Consumer apps", true,  "3D printing app"),
            new Entry("Microsoft.WindowsMaps",        "Maps",                     "Consumer apps", true,  "Maps app"),
            new Entry("Microsoft.Advertising.Xaml",   "Advertising XAML",        "Consumer apps", true,  "Legacy ad component"),

            // ---- Xbox / gaming ----
            new Entry("Microsoft.XboxApp",            "Xbox Console Companion",   "Xbox / gaming", true,  "Legacy Xbox app"),
            new Entry("Microsoft.GamingApp",          "Xbox",                     "Xbox / gaming", true,  "Xbox PC app (Game Pass)"),
            new Entry("Microsoft.XboxGamingOverlay",  "Xbox Game Bar",            "Xbox / gaming", true,  "Game Bar overlay (Win+G)"),
            new Entry("Microsoft.XboxGameOverlay",    "Xbox Game Overlay",        "Xbox / gaming", true,  "Game DVR overlay"),
            new Entry("Microsoft.XboxSpeechToTextOverlay", "Xbox Speech To Text", "Xbox / gaming", true,  "Voice-to-text overlay"),
            new Entry("Microsoft.XboxIdentityProvider","Xbox Identity Provider",  "Xbox / gaming", false, "Needed by some games / Game Pass"),
            new Entry("Microsoft.Xbox.TCUI",          "Xbox TCUI",                "Xbox / gaming", false, "Xbox UI component"),

            // ---- Windows 11 additions / misc ----
            new Entry("Microsoft.Windows.DevHome",    "Dev Home",                 "Windows extras", true, "Developer dashboard (Windows 11)"),
            new Entry("MicrosoftCorporationII.WindowsSubsystemForLinux", "Windows Subsystem for Linux", "Windows extras", false, "WSL - kept by default"),
            new Entry("Microsoft.WindowsTerminal",    "Windows Terminal",         "Windows extras", false, "Terminal app - kept by default"),
            new Entry("Microsoft.WindowsNotepad",     "Notepad",                  "Windows extras", false, "Notepad - kept by default"),
            new Entry("Microsoft.Paint",              "Paint",                    "Windows extras", false, "Paint - kept by default"),
            new Entry("Microsoft.WindowsCalculator",  "Calculator",               "Windows extras", false, "Calculator - kept by default"),
            new Entry("Microsoft.WindowsCamera",      "Camera",                   "Windows extras", false, "Camera app - kept by default"),
            new Entry("Microsoft.Windows.Photos",     "Photos",                   "Windows extras", false, "Photos app - kept by default"),
            new Entry("Microsoft.ScreenSketch",       "Snipping Tool",            "Windows extras", false, "Screenshot tool - kept by default"),
            new Entry("Microsoft.WindowsSoundRecorder","Sound Recorder",          "Windows extras", false, "Voice recorder - kept by default"),
            new Entry("Microsoft.WindowsAlarms",      "Clock",                    "Windows extras", false, "Alarms & Clock - kept by default"),
            new Entry("Microsoft.WindowsStore",       "Microsoft Store",          "Store / system", false, "Store - kept by default"),
            new Entry("Microsoft.StorePurchaseApp",   "Store Purchase App",       "Store / system", false, "Needed for Store purchases"),
            new Entry("Microsoft.DesktopAppInstaller","App Installer (winget)",   "Store / system", false, "winget / app installer - kept by default")
        };

        private static readonly Dictionary<string, Entry> Map = BuildMap();
        private static readonly List<Entry> Prefixes = Entries
            .GroupBy(e => e.Family.ToLowerInvariant()).Select(g => g.First()).OrderByDescending(e => e.Family.Length).ToList();

        private static Dictionary<string, Entry> BuildMap()
        {
            var d = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entries)
            {
                if (!d.ContainsKey(e.Family)) d[e.Family] = e;
            }
            return d;
        }

        /// <summary>Matches a package family name (or DisplayName) against the catalog.</summary>
        public static AppCatalogInfo Match(string familyOrDisplayName)
        {
            if (string.IsNullOrEmpty(familyOrDisplayName))
                return new AppCatalogInfo { FriendlyName = "", Category = "Other", Recommended = false };

            string key = DismParser.FamilyOf(familyOrDisplayName.Trim());
            Entry e;
            if (Map.TryGetValue(key, out e)) return ToInfo(e);

            // Case-insensitive prefix match for package names that carry suffixes.
            foreach (var p in Prefixes)
            {
                if (key.StartsWith(p.Family, StringComparison.OrdinalIgnoreCase) && key.Length > p.Family.Length)
                {
                    char next = key[p.Family.Length];
                    if (next == '.' || next == '-') return ToInfo(p);
                }
            }
            return new AppCatalogInfo { FriendlyName = key, Category = "Other", Recommended = false };
        }

        private static AppCatalogInfo ToInfo(Entry e)
        {
            return new AppCatalogInfo { FriendlyName = e.Friendly, Category = e.Category, Recommended = e.Recommended, Note = e.Note };
        }

        public static int RecommendedCount(IEnumerable<ProvisionedApp> apps)
        {
            return apps.Count(a => a.Recommended);
        }
    }
}
