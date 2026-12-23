using System;
using System.Collections.Generic;

namespace IsoToolkit.Core
{
    public sealed class CapabilityCatalogInfo
    {
        public string FriendlyName { get; set; }
        public string Description { get; set; }
        public bool Recommended { get; set; }
    }

    /// <summary>
    /// Friendly names for Windows optional capabilities (dism /Get-Capabilities).
    /// Only a small, clearly optional set is marked Recommended; language features,
    /// .NET, OpenSSH, IE and core media features are left unselected.
    /// </summary>
    public static class CapabilityCatalog
    {
        private static readonly Dictionary<string, CapabilityCatalogInfo> Known =
            new Dictionary<string, CapabilityCatalogInfo>(StringComparer.OrdinalIgnoreCase)
            {
                { "QuickAssist",            new CapabilityCatalogInfo { FriendlyName = "Quick Assist", Description = "Remote assistance app (optional)", Recommended = true } },
                { "StepsRecorder",          new CapabilityCatalogInfo { FriendlyName = "Steps Recorder", Description = "Problem Steps Recorder (PSR) tool", Recommended = true } },
                { "WordPad",                new CapabilityCatalogInfo { FriendlyName = "WordPad", Description = "Rich text editor (optional)", Recommended = true } },
                { "XPS.Viewer",             new CapabilityCatalogInfo { FriendlyName = "XPS Viewer", Description = "XPS document viewer (optional)", Recommended = true } },
                { "MathRecognizer",         new CapabilityCatalogInfo { FriendlyName = "Math Recognizer", Description = "Recognizes handwritten math in some apps", Recommended = false } },
                { "OpenSSH.Client",         new CapabilityCatalogInfo { FriendlyName = "OpenSSH Client", Description = "SSH client for command line", Recommended = false } },
                { "OpenSSH.Server",         new CapabilityCatalogInfo { FriendlyName = "OpenSSH Server", Description = "SSH server", Recommended = false } },
                { "InternetExplorer",       new CapabilityCatalogInfo { FriendlyName = "Internet Explorer 11", Description = "Legacy IE engine (some legacy apps need it)", Recommended = false } },
                { "Browser.InternetExplorer", new CapabilityCatalogInfo { FriendlyName = "Internet Explorer 11", Description = "Legacy IE engine (some legacy apps need it)", Recommended = false } },
                { "DirectPlay",             new CapabilityCatalogInfo { FriendlyName = "DirectPlay", Description = "Legacy DirectX gaming API", Recommended = false } },
                { "NetFx3",                 new CapabilityCatalogInfo { FriendlyName = ".NET Framework 3.5", Description = "Legacy .NET runtime (install separately if needed)", Recommended = false } },
                { "WMIC",                   new CapabilityCatalogInfo { FriendlyName = "WMIC", Description = "Legacy WMI command line tool (Windows 11)", Recommended = false } },
                { "Notepad",                new CapabilityCatalogInfo { FriendlyName = "Notepad (optional)", Description = "Notepad / WordPad style optional feature", Recommended = false } },
                { "App.WirelessDisplay.Connect", new CapabilityCatalogInfo { FriendlyName = "Wireless Display", Description = "Connect to wireless displays", Recommended = false } }
            };

        public static CapabilityCatalogInfo Match(string identity)
        {
            string bare = BareName(identity);
            CapabilityCatalogInfo info;
            if (Known.TryGetValue(bare, out info)) return info;

            // Language.* capabilities: derive readable name from the identity.
            if (bare.StartsWith("Language.", StringComparison.OrdinalIgnoreCase))
            {
                return new CapabilityCatalogInfo
                {
                    FriendlyName = bare.Replace('.', ' ').Replace('~', ' ').Trim(),
                    Description = "Language resource (fonts, OCR, speech or handwriting) - keep unless you only need one language",
                    Recommended = false
                };
            }
            if (bare.StartsWith("Hello.Face", StringComparison.OrdinalIgnoreCase))
            {
                return new CapabilityCatalogInfo { FriendlyName = "Windows Hello Face", Description = "Face recognition sign-in (optional)", Recommended = false };
            }
            if (bare.StartsWith("Language.Fonts", StringComparison.OrdinalIgnoreCase))
            {
                return new CapabilityCatalogInfo { FriendlyName = bare, Description = "Supplemental fonts", Recommended = false };
            }
            return new CapabilityCatalogInfo { FriendlyName = bare, Description = "Optional Windows capability", Recommended = false };
        }

        /// <summary>"MathRecognizer~~~~0.0.1.0" -> "MathRecognizer"</summary>
        public static string BareName(string identity)
        {
            if (string.IsNullOrEmpty(identity)) return string.Empty;
            int i = identity.IndexOf('~');
            return i > 0 ? identity.Substring(0, i) : identity;
        }
    }
}
