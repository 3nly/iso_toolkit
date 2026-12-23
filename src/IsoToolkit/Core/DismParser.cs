using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IsoToolkit.Core
{
    /// <summary>
    /// Parsers for English DISM console output (/English switch). Kept free of I/O so
    /// they can be unit-tested with captured samples.
    /// </summary>
    public static class DismParser
    {
        private static List<string> Lines(string output)
        {
            if (output == null) return new List<string>();
            return output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.Trim()).ToList();
        }

        private static bool TrySplitPair(string line, out string key, out string value)
        {
            key = null; value = null;
            int idx = line.IndexOf(" : ", StringComparison.Ordinal);
            if (idx <= 0) return false;
            key = line.Substring(0, idx).Trim();
            value = line.Substring(idx + 3).Trim();
            return key.Length > 0;
        }

        /// <summary>Parses "dism /Get-WimInfo /WimFile:..." output into editions.</summary>
        public static List<WimEdition> ParseWimInfo(string output)
        {
            var editions = new List<WimEdition>();
            WimEdition cur = null;

            Action flush = () =>
            {
                if (cur != null && cur.Index > 0 && !string.IsNullOrEmpty(cur.Name))
                {
                    editions.Add(cur);
                }
                cur = null;
            };

            foreach (var line in Lines(output))
            {
                string key, value;
                if (!TrySplitPair(line, out key, out value)) continue;

                if (key.Equals("Index", StringComparison.OrdinalIgnoreCase))
                {
                    int index;
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
                    {
                        flush();
                        cur = new WimEdition { Index = index };
                    }
                }
                else if (cur != null)
                {
                    if (key.Equals("Name", StringComparison.OrdinalIgnoreCase)) cur.Name = value;
                    else if (key.Equals("Description", StringComparison.OrdinalIgnoreCase)) cur.Description = value;
                    else if (key.Equals("Size", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.SizeText = value;
                        cur.SizeBytes = ParseSize(value);
                    }
                }
            }
            flush();
            return editions;
        }

        public static long ParseSize(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            // Example: "15,931,228,546 bytes"
            var digits = new string(text.Where(char.IsDigit).ToArray());
            long v;
            return long.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>
        /// Parses "dism /Image:X /Get-ProvisionedAppxPackages". Records are blocks of
        /// "Key : Value" lines (DisplayName, Version, Architecture, ResourceId, PackageName).
        /// </summary>
        public static List<ProvisionedApp> ParseProvisionedApps(string output)
        {
            var apps = new List<ProvisionedApp>();
            var record = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Action flush = () =>
            {
                if (record.Count == 0) return;
                string packageName;
                if (record.TryGetValue("PackageName", out packageName) && !string.IsNullOrWhiteSpace(packageName))
                {
                    string display;
                    record.TryGetValue("DisplayName", out display);
                    var app = new ProvisionedApp
                    {
                        DisplayName = string.IsNullOrEmpty(display) ? FamilyOf(packageName) : display,
                        PackageName = packageName,
                        Version = Get(record, "Version"),
                        Architecture = Get(record, "Architecture")
                    };
                    app.FamilyName = FamilyOf(packageName);
                    apps.Add(app);
                }
                record.Clear();
            };

            foreach (var line in Lines(output))
            {
                if (line.Length == 0)
                {
                    flush();
                    continue;
                }
                string key, value;
                if (!TrySplitPair(line, out key, out value)) continue;
                record[key] = value;
            }
            flush();

            return apps.OrderBy(a => a.FamilyName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string Get(Dictionary<string, string> d, string key)
        {
            string v;
            return d.TryGetValue(key, out v) ? v : string.Empty;
        }

        /// <summary>Microsoft.BingWeather_4.0.0.0_neutral_~_8wekyb3d8bbwe -> Microsoft.BingWeather</summary>
        public static string FamilyOf(string packageName)
        {
            if (string.IsNullOrEmpty(packageName)) return string.Empty;
            int i = packageName.IndexOf('_');
            return i > 0 ? packageName.Substring(0, i) : packageName;
        }

        /// <summary>Parses "dism /Image:X /Get-Capabilities" records (Capability Identity / State).</summary>
        public static List<CapabilityItem> ParseCapabilities(string output)
        {
            var list = new List<CapabilityItem>();
            var record = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Action flush = () =>
            {
                if (record.Count == 0) return;
                string id;
                if (record.TryGetValue("Capability Identity", out id) && !string.IsNullOrWhiteSpace(id))
                {
                    var info = CapabilityCatalog.Match(id);
                    list.Add(new CapabilityItem
                    {
                        Identity = id,
                        State = Get(record, "State"),
                        FriendlyName = info.FriendlyName,
                        Description = info.Description,
                        Recommended = info.Recommended
                    });
                }
                record.Clear();
            };

            foreach (var line in Lines(output))
            {
                if (line.Length == 0)
                {
                    flush();
                    continue;
                }
                string key, value;
                if (!TrySplitPair(line, out key, out value)) continue;
                record[key] = value;
            }
            flush();

            return list.OrderBy(c => c.Identity, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
