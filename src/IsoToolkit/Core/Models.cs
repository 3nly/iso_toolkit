using System;

namespace IsoToolkit.Core
{
    public sealed class WimEdition
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string SizeText { get; set; }
        public long SizeBytes { get; set; }

        public string SizeDisplay
        {
            get { return SizeBytes > 0 ? PathUtil.FormatBytes(SizeBytes) : (SizeText ?? string.Empty); }
        }

        public override string ToString()
        {
            return string.Format("[{0}] {1}", Index, Name);
        }
    }

    public sealed class ProvisionedApp
    {
        public bool Selected { get; set; }
        public string FamilyName { get; set; }
        public string DisplayName { get; set; }
        public string Version { get; set; }
        public string Architecture { get; set; }
        public string PackageName { get; set; }
        public string FriendlyName { get; set; }
        public string Category { get; set; }
        public bool Recommended { get; set; }
        public string Note { get; set; }

        public string AppDisplay { get { return string.IsNullOrEmpty(FriendlyName) ? DisplayName : FriendlyName; } }
        public string VersionDisplay { get { return string.Format("{0} ({1})", Version ?? "", Architecture ?? "").Trim(); } }
    }

    public sealed class CapabilityItem
    {
        public bool Selected { get; set; }
        public string Identity { get; set; }
        public string State { get; set; }
        public string FriendlyName { get; set; }
        public string Description { get; set; }
        public bool Recommended { get; set; }

        public string NameDisplay { get { return string.IsNullOrEmpty(FriendlyName) ? Identity : FriendlyName; } }
    }

    public sealed class SystemAppItem
    {
        public bool Selected { get; set; }
        public string FolderName { get; set; }
        public string FriendlyName { get; set; }
        public string Description { get; set; }
        /// <summary>Known essential shell / setup component; selectable, but flagged Caution.</summary>
        public bool Essential { get; set; }
        /// <summary>Folder not in the curated catalog; selectable, but flagged Caution.</summary>
        public bool Uncatalogued { get; set; }
        public bool Recommended { get; set; }
        public bool Caution { get { return Essential || Uncatalogued; } }

        public string StatusDisplay
        {
            get
            {
                if (Uncatalogued) return "Caution (uncatalogued)";
                if (Essential) return "Caution (essential)";
                return Recommended ? "Remove (recommended)" : "Remove (optional)";
            }
        }
    }

    public sealed class ImageOsInfo
    {
        public string ProductName { get; set; }
        public string DisplayVersion { get; set; }
        public string Build { get; set; }
        public string EditionId { get; set; }
        public int BuildNumber { get; set; }
        public bool IsWindows11 { get { return BuildNumber >= 22000; } }
        public string ShortName { get { return IsWindows11 ? "Windows 11" : "Windows 10"; } }

        public string Display
        {
            get
            {
                string name = string.IsNullOrEmpty(ProductName) ? ShortName : ProductName;
                string ver = string.IsNullOrEmpty(DisplayVersion) ? "" : " " + DisplayVersion;
                return string.Format("{0}{1} (build {2})", name, ver, string.IsNullOrEmpty(Build) ? BuildNumber.ToString() : Build);
            }
        }
    }
}
