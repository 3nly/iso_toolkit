using System;
using System.Collections.Generic;
using System.Linq;

namespace IsoToolkit.Core
{
    public sealed class AppCatalogInfo
    {
        public string FriendlyName { get; set; }
        public string Category { get; set; }
        public string Note { get; set; }
    }

    /// <summary>
    /// Curated knowledge about inbox/provisioned apps found on Windows 10 and Windows 11
    /// media with friendly names, categories and notes.
    /// Matching is by package family name (the part before the first underscore).
    /// </summary>
    public static class AppCatalog
    {
        private sealed class Entry
        {
            public string Family;
            public string Friendly;
            public string Category;
            public string Note;
            public Entry(string family, string friendly, string category, string note = null)
            {
                Family = family; Friendly = friendly; Category = category; Note = note;
            }
        }

        private static readonly Entry[] Entries =
        {
            // ---- Bing / MSN apps (Windows 10) ----
            new Entry("Microsoft.BingWeather",        "MSN Weather",              "Bing / MSN apps",  "News & weather feed app"),
            new Entry("Microsoft.BingNews",           "MSN News",                 "Bing / MSN apps",  "News feed app"),
            new Entry("Microsoft.BingSearch",         "Bing Search",              "Bing / MSN apps",  "Web results / search highlights component"),
            new Entry("Microsoft.BingFinance",        "MSN Money",                "Bing / MSN apps",  "Legacy MSN app"),
            new Entry("Microsoft.BingSports",         "MSN Sports",               "Bing / MSN apps",  "Legacy MSN app"),
            new Entry("Microsoft.BingFoodAndDrink",   "MSN Food & Drink",         "Bing / MSN apps",  "Legacy MSN app"),
            new Entry("Microsoft.BingHealthAndFitness","MSN Health & Fitness",    "Bing / MSN apps",  "Legacy MSN app"),
            new Entry("Microsoft.BingTravel",         "MSN Travel",               "Bing / MSN apps",  "Legacy MSN app"),
            new Entry("Microsoft.BingMaps",           "MSN Maps",                 "Bing / MSN apps",  "Legacy Maps app"),

            // ---- Consumer / promotional apps ----
            new Entry("Microsoft.GetHelp",            "Get Help",                 "Consumer apps",  "Support article viewer"),
            new Entry("Microsoft.Getstarted",         "Tips",                     "Consumer apps",  "Tips / Get Started app"),
            new Entry("Microsoft.WindowsFeedbackHub", "Feedback Hub",             "Consumer apps",  "Sends feedback to Microsoft"),
            new Entry("Microsoft.MicrosoftOfficeHub", "Microsoft 365 hub",        "Consumer apps",  "Promotional Office hub app"),
            new Entry("Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection", "Consumer apps", "Card games with ads"),
            new Entry("Microsoft.MicrosoftPowerBIForWindows", "Power BI",          "Consumer apps",  "Legacy Power BI app"),
            new Entry("Microsoft.SkypeApp",           "Skype",                    "Consumer apps",  "Skype UWP app"),
            new Entry("Microsoft.People",             "People",                   "Consumer apps",  "Contacts app"),
            new Entry("Microsoft.windowscommunicationsapps", "Mail and Calendar", "Consumer apps",  "Legacy Mail & Calendar UWP app"),
            new Entry("Microsoft.549981C3F5F10",      "Cortana",                  "Consumer apps",  "Cortana app"),
            new Entry("Microsoft.YourPhone",          "Phone Link",               "Consumer apps",  "Phone linking app"),
            new Entry("Microsoft.ZuneMusic",          "Groove Music / Media Player", "Consumer apps", "Music player app"),
            new Entry("Microsoft.ZuneVideo",          "Movies & TV",              "Consumer apps",  "Video store app"),
            new Entry("Microsoft.OneConnect",         "OneConnect",               "Consumer apps",  "Mobile plans / Wi-Fi app"),
            new Entry("Microsoft.Wallet",             "Wallet",                   "Consumer apps",  "Legacy wallet app"),
            new Entry("Microsoft.MicrosoftJournal",   "Microsoft Journal",        "Consumer apps",  "Inking journal app"),
            new Entry("Microsoft.Whiteboard",         "Whiteboard",               "Consumer apps",  "Collaboration whiteboard"),
            new Entry("Microsoft.Todos",              "Microsoft To Do",          "Consumer apps",  "Task list app"),
            new Entry("Microsoft.Messaging",          "Messaging",                "Consumer apps",  "Legacy messaging app"),
            new Entry("Microsoft.CommsPhone",         "Phone",                    "Consumer apps",  "Legacy phone app"),
            new Entry("Microsoft.WindowsReadingList", "Reading List",             "Consumer apps",  "Legacy reading list app"),
            new Entry("Microsoft.WindowsScan",        "Scan",                     "Consumer apps",  "Legacy scanner app"),
            new Entry("Microsoft.3DBuilder",          "3D Builder",               "Consumer apps",  "Legacy 3D printing app"),
            new Entry("Microsoft.MicrosoftStickyNotes", "Sticky Notes",           "Consumer apps",  "Notes app"),
            new Entry("Microsoft.Office.OneNote",     "OneNote",                  "Consumer apps",  "Legacy OneNote UWP app"),
            new Entry("Microsoft.Office.Sway",        "Sway",                     "Consumer apps",  "Legacy Sway app"),
            new Entry("Microsoft.OutlookForWindows",  "Outlook (new)",            "Consumer apps",  "New Outlook for Windows"),
            new Entry("MicrosoftTeams",               "Microsoft Teams (personal)", "Consumer apps", "Teams personal / chat app"),
            new Entry("MSTeams",                      "Microsoft Teams",          "Consumer apps",  "Teams work/school app"),
            new Entry("Microsoft.Teams",              "Microsoft Teams",          "Consumer apps",  "Teams app"),
            new Entry("Microsoft.MicrosoftTeamsforSurfaceHub", "Teams for Surface Hub", "Consumer apps", "Surface Hub only"),
            new Entry("Clipchamp.Clipchamp",          "Clipchamp",                "Consumer apps",  "Video editor"),
            new Entry("Microsoft.PowerAutomateDesktop", "Power Automate Desktop", "Consumer apps",  "Automation tool"),
            new Entry("MicrosoftCorporationII.MicrosoftFamily", "Microsoft Family", "Consumer apps", "Family safety app"),
            new Entry("MicrosoftCorporationII.QuickAssist", "Quick Assist",        "Consumer apps",  "Remote assistance app"),
            new Entry("Microsoft.WindowsSubsystemForAndroid", "Windows Subsystem for Android", "Consumer apps", "Android app support (Windows 11)"),
            new Entry("Microsoft.Copilot",            "Copilot",                  "Consumer apps",  "Copilot app (Windows 11)"),
            new Entry("Microsoft.Microsoft3DViewer",  "3D Viewer",                "Consumer apps",  "3D model viewer"),
            new Entry("Microsoft.MixedReality.Portal","Mixed Reality Portal",     "Consumer apps",  "Mixed reality portal"),
            new Entry("Microsoft.Print3D",            "Print 3D",                 "Consumer apps",  "3D printing app"),
            new Entry("Microsoft.WindowsMaps",        "Maps",                     "Consumer apps",  "Maps app"),
            new Entry("Microsoft.Advertising.Xaml",   "Advertising XAML",        "Consumer apps",  "Legacy ad component"),

            // ---- Xbox / gaming ----
            new Entry("Microsoft.XboxApp",            "Xbox Console Companion",   "Xbox / gaming",  "Legacy Xbox app"),
            new Entry("Microsoft.GamingApp",          "Xbox",                     "Xbox / gaming",  "Xbox PC app (Game Pass)"),
            new Entry("Microsoft.XboxGamingOverlay",  "Xbox Game Bar",            "Xbox / gaming",  "Game Bar overlay (Win+G)"),
            new Entry("Microsoft.XboxGameOverlay",    "Xbox Game Overlay",        "Xbox / gaming",  "Game DVR overlay"),
            new Entry("Microsoft.XboxSpeechToTextOverlay", "Xbox Speech To Text", "Xbox / gaming",  "Voice-to-text overlay"),
            new Entry("Microsoft.XboxIdentityProvider","Xbox Identity Provider",  "Xbox / gaming",  "Needed by some games / Game Pass"),
            new Entry("Microsoft.Xbox.TCUI",          "Xbox TCUI",                "Xbox / gaming",  "Xbox UI component"),

            // ---- Windows 11 additions / misc ----
            new Entry("Microsoft.Windows.DevHome",    "Dev Home",                 "Windows extras", "Developer dashboard (Windows 11)"),
            new Entry("MicrosoftCorporationII.WindowsSubsystemForLinux", "Windows Subsystem for Linux", "Windows extras", "WSL"),
            new Entry("Microsoft.WindowsTerminal",    "Windows Terminal",         "Windows extras", "Terminal app"),
            new Entry("Microsoft.WindowsNotepad",     "Notepad",                  "Windows extras", "Notepad"),
            new Entry("Microsoft.Paint",              "Paint",                    "Windows extras", "Paint"),
            new Entry("Microsoft.WindowsCalculator",  "Calculator",               "Windows extras",  "Calculator app"),
            new Entry("Microsoft.WindowsCamera",      "Camera",                   "Windows extras",  "Camera app"),
            new Entry("Microsoft.Windows.Photos",     "Photos",                   "Windows extras",  "Photos app"),
            new Entry("Microsoft.ScreenSketch",       "Snipping Tool",            "Windows extras", "Screenshot tool"),
            new Entry("Microsoft.WindowsSoundRecorder","Sound Recorder",          "Windows extras",  "Voice recorder"),
            new Entry("Microsoft.WindowsAlarms",      "Clock",                    "Windows extras",  "Alarms & Clock"),
            new Entry("Microsoft.WindowsStore",       "Microsoft Store",          "Store / system",  "Store (keep if you want the Store)"),
            new Entry("Microsoft.StorePurchaseApp",   "Store Purchase App",       "Store / system",  "Needed for Store purchases"),
            new Entry("Microsoft.DesktopAppInstaller","App Installer (winget)",   "Store / system", "winget / app installer")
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
                return new AppCatalogInfo { FriendlyName = "", Category = "Other", Note = null };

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
            return new AppCatalogInfo { FriendlyName = key, Category = "Other", Note = null };
        }

        private static AppCatalogInfo ToInfo(Entry e)
        {
            return new AppCatalogInfo { FriendlyName = e.Friendly, Category = e.Category, Note = e.Note };
        }

    }
}
