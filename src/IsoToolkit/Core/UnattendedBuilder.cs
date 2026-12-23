using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace IsoToolkit.Core
{
    public sealed class UnattendedOptions
    {
        public string UiLanguage { get; set; }
        public string SystemLocale { get; set; }
        public string UserLocale { get; set; }
        public string InputLocale { get; set; }
        public string TimeZone { get; set; }
        public string ComputerName { get; set; }
        public string AccountName { get; set; }
        public string AccountPassword { get; set; }
        public bool UefiGpt { get; set; }
        public int EditionIndex { get; set; }
        public string EditionName { get; set; }
        /// <summary>Optional 25-character product key; empty = not specified.</summary>
        public string ProductKey { get; set; }
        /// <summary>Adds LabConfig registry commands to bypass Windows 11 TPM / Secure Boot / RAM checks.</summary>
        public bool BypassWin11Checks { get; set; }
        /// <summary>Adds fsutil commands in the specialize pass to disable 8.3 short file name creation.</summary>
        public bool Disable8dot3 { get; set; }

        public UnattendedOptions()
        {
            ProductKey = "";
            BypassWin11Checks = false;
            Disable8dot3 = false;
            UiLanguage = "en-US";
            SystemLocale = "en-US";
            UserLocale = "en-US";
            InputLocale = ""; // derived from UiLanguage unless explicitly set
            TimeZone = "UTC";
            ComputerName = "DESKTOP-ITK";
            AccountName = "User";
            AccountPassword = "";
            UefiGpt = true;
            EditionIndex = 1;
            EditionName = "";
        }
    }

    /// <summary>
    /// Generates a standard Windows 10 / 11 autounattend.xml (amd64).
    /// It wipes disk 0 with a UEFI (GPT) or BIOS (MBR) layout, selects the image by
    /// index, accepts the EULA, skips online-account OOBE screens and creates one local
    /// administrator account. Optional RunSynchronous commands: LabConfig bypass (windowsPE)
    /// and fsutil 8.3-name disable (specialize). No script files or first-logon commands.
    /// </summary>
    public static class UnattendedBuilder
    {
        private static readonly XNamespace Ns = "urn:schemas-microsoft-com:unattend";
        private static readonly XNamespace Wcm = "http://schemas.microsoft.com/WMIConfig/2002/State";

        public static readonly string[] Languages =
        {
            "en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "it-IT", "pt-BR", "pt-PT", "nl-NL", "pl-PL",
            "ru-RU", "uk-UA", "tr-TR", "sv-SE", "cs-CZ", "zh-CN", "zh-TW", "ja-JP", "ko-KR", "ar-SA"
        };

        public static readonly Dictionary<string, string> DefaultInputLocales =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "en-US", "0409:00000409" }, { "en-GB", "0809:00000809" }, { "de-DE", "0407:00000407" },
                { "fr-FR", "040c:0000040c" }, { "es-ES", "0c0a:0000040a" }, { "it-IT", "0410:00000410" },
                { "pt-BR", "0416:00000416" }, { "pt-PT", "0816:00000816" }, { "nl-NL", "0413:00000413" },
                { "pl-PL", "0415:00000415" }, { "ru-RU", "0419:00000419" }, { "uk-UA", "0422:00000422" },
                { "tr-TR", "041f:0000041f" }, { "sv-SE", "041d:0000041d" }, { "cs-CZ", "0405:00000405" },
                { "zh-CN", "0804:00000804" }, { "zh-TW", "0404:00000404" }, { "ja-JP", "0411:00000411" },
                { "ko-KR", "0412:00000412" }, { "ar-SA", "0401:00000401" }
            };

        public static readonly string[] TimeZones =
        {
            "UTC", "Pacific Standard Time", "Mountain Standard Time", "Central Standard Time", "Eastern Standard Time",
            "GMT Standard Time", "W. Europe Standard Time", "Central Europe Standard Time", "Romance Standard Time",
            "FLE Standard Time", "Russian Standard Time", "Israel Standard Time", "Arabic Standard Time",
            "India Standard Time", "China Standard Time", "Tokyo Standard Time", "Korea Standard Time",
            "Singapore Standard Time", "E. South America Standard Time", "AUS Eastern Standard Time"
        };

        public static string SanitizeComputerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "DESKTOP-ITK";
            var sb = new StringBuilder();
            foreach (char c in name.Trim().ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-') sb.Append(c);
            }
            string s = sb.ToString().Trim('-');
            if (s.Length == 0) s = "DESKTOP-ITK";
            if (s.Length > 15) s = s.Substring(0, 15).TrimEnd('-');
            if (s.All(char.IsDigit)) s = "PC-" + s;
            if (s.Length > 15) s = s.Substring(0, 15);
            return s;
        }

        /// <summary>Normalizes a product key to XXXXX-XXXXX-XXXXX-XXXXX-XXXXX (empty stays empty).</summary>
        public static string NormalizeProductKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "";
            string clean = new string(key.ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
            if (clean.Length != 25 || clean.Any(c => !((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))))
                throw new ArgumentException("Product key must be 25 letters/digits in the form XXXXX-XXXXX-XXXXX-XXXXX-XXXXX.");
            return string.Join("-", Enumerable.Range(0, 5).Select(i => clean.Substring(i * 5, 5)));
        }

        public static void Validate(UnattendedOptions o)
        {
            if (o == null) throw new ArgumentNullException("options");
            if (!string.IsNullOrWhiteSpace(o.ProductKey)) NormalizeProductKey(o.ProductKey);
            if (string.IsNullOrWhiteSpace(o.UiLanguage)) throw new ArgumentException("UI language is required.");
            if (string.IsNullOrWhiteSpace(o.SystemLocale)) throw new ArgumentException("System locale is required.");
            if (string.IsNullOrWhiteSpace(o.UserLocale)) throw new ArgumentException("User locale is required.");
            if (string.IsNullOrWhiteSpace(o.TimeZone)) throw new ArgumentException("Time zone is required.");
            if (!string.IsNullOrWhiteSpace(o.InputLocale) && !Regex.IsMatch(o.InputLocale, @"^[0-9a-fA-F]{4}(:[0-9a-fA-F]{8})?$"))
                throw new ArgumentException("Keyboard input locale must look like 0409:00000409.");
            if (string.IsNullOrWhiteSpace(o.AccountName)) throw new ArgumentException("Local account name is required.");
            if (o.AccountName.Length > 20) throw new ArgumentException("Local account name must be 20 characters or fewer.");
            if (o.AccountName.IndexOfAny(new[] { '"', '/', '\\', '[', ']', ':', ';', '|', '=', ',', '+', '*', '?', '<', '>', '@' }) >= 0)
                throw new ArgumentException("Local account name contains characters that Windows does not allow.");
            if (o.EditionIndex < 1) throw new ArgumentException("A valid image index is required.");
        }

        private static XElement Component(string name, params object[] content)
        {
            return new XElement(Ns + "component",
                new XAttribute("name", name),
                new XAttribute("processorArchitecture", "amd64"),
                new XAttribute("publicKeyToken", "31bf3856ad364e35"),
                new XAttribute("language", "neutral"),
                new XAttribute("versionScope", "nonSxS"),
                content);
        }

        private static XElement El(string name, params object[] content)
        {
            return new XElement(Ns + name, content);
        }

        private static XElement ActionEl(string name, params object[] content)
        {
            return new XElement(Ns + name, new XAttribute(Wcm + "action", "add"), content);
        }

        /// <summary>
        /// Builds the answer file: windowsPE (disk layout, image index, product key, optional
        /// LabConfig bypass commands), specialize (computer name, time zone, optional fsutil
        /// 8.3-name commands) and oobeSystem (regional settings, OOBE skips, local administrator account).
        /// </summary>
        public static XDocument Build(UnattendedOptions o)
        {
            Validate(o);
            string inputLocale = string.IsNullOrWhiteSpace(o.InputLocale)
                ? (DefaultInputLocales.ContainsKey(o.UiLanguage) ? DefaultInputLocales[o.UiLanguage] : "0409:00000409")
                : o.InputLocale;
            string computerName = SanitizeComputerName(o.ComputerName);

            // ---- windowsPE: disk layout ----
            XElement disk, installTo;
            if (o.UefiGpt)
            {
                disk = ActionEl("Disk",
                    El("DiskID", 0),
                    El("WillWipeDisk", "true"),
                    El("CreatePartitions",
                        ActionEl("CreatePartition", El("Order", 1), El("Type", "EFI"), El("Size", 100)),
                        ActionEl("CreatePartition", El("Order", 2), El("Type", "MSR"), El("Size", 16)),
                        ActionEl("CreatePartition", El("Order", 3), El("Type", "Primary"), El("Extend", "true"))),
                    El("ModifyPartitions",
                        ActionEl("ModifyPartition", El("Order", 1), El("PartitionID", 1), El("Format", "FAT32"), El("Label", "System")),
                        ActionEl("ModifyPartition", El("Order", 2), El("PartitionID", 2), El("Label", "MSR")),
                        ActionEl("ModifyPartition", El("Order", 3), El("PartitionID", 3), El("Format", "NTFS"), El("Label", "Windows"), El("Letter", "C"))));
                installTo = El("InstallTo", El("DiskID", 0), El("PartitionID", 3));
            }
            else
            {
                disk = ActionEl("Disk",
                    El("DiskID", 0),
                    El("WillWipeDisk", "true"),
                    El("CreatePartitions",
                        ActionEl("CreatePartition", El("Order", 1), El("Type", "Primary"), El("Size", 350)),
                        ActionEl("CreatePartition", El("Order", 2), El("Type", "Primary"), El("Extend", "true"))),
                    El("ModifyPartitions",
                        ActionEl("ModifyPartition", El("Order", 1), El("PartitionID", 1), El("Active", "true"), El("Format", "NTFS"), El("Label", "System")),
                        ActionEl("ModifyPartition", El("Order", 2), El("PartitionID", 2), El("Format", "NTFS"), El("Label", "Windows"), El("Letter", "C"))));
                installTo = El("InstallTo", El("DiskID", 0), El("PartitionID", 2));
            }

            var userData = El("UserData", El("AcceptEula", "true"));
            string productKey = NormalizeProductKey(o.ProductKey);
            if (productKey.Length > 0)
            {
                userData.Add(El("ProductKey", El("Key", productKey), El("WillShowUI", "Never")));
            }

            var setupComponent = Component("Microsoft-Windows-Setup");
            if (o.BypassWin11Checks)
            {
                // Same approach as schneegans.de/windows/unattend-generator: LabConfig values are set
                // in the Windows PE pass so Setup skips TPM, Secure Boot and RAM requirement checks.
                string[] values = { "BypassTPMCheck", "BypassSecureBootCheck", "BypassRAMCheck" };
                var runSync = El("RunSynchronous");
                for (int i = 0; i < values.Length; i++)
                {
                    runSync.Add(ActionEl("RunSynchronousCommand",
                        El("Order", i + 1),
                        El("Path", string.Format("reg add \"HKLM\\SYSTEM\\Setup\\LabConfig\" /v {0} /t REG_DWORD /d 1 /f", values[i]))));
                }
                setupComponent.Add(runSync);
            }
            setupComponent.Add(El("DiskConfiguration", El("WillShowUI", "OnError"), disk));
            setupComponent.Add(El("ImageInstall",
                El("OSImage",
                    El("InstallFrom", ActionEl("MetaData", El("Key", "/IMAGE/INDEX"), El("Value", o.EditionIndex))),
                    installTo,
                    El("WillShowUI", "OnError"))));
            setupComponent.Add(userData);

            var winPe = El("settings", new XAttribute("pass", "windowsPE"),
                Component("Microsoft-Windows-International-Core-WinPE",
                    El("SetupUILanguage", El("UILanguage", o.UiLanguage)),
                    El("InputLocale", inputLocale),
                    El("SystemLocale", o.SystemLocale),
                    El("UILanguage", o.UiLanguage),
                    El("UserLocale", o.UserLocale)),
                setupComponent);

            var specializeComponents = new List<XElement>
            {
                Component("Microsoft-Windows-Shell-Setup",
                    El("ComputerName", computerName),
                    El("TimeZone", o.TimeZone))
            };
            if (o.Disable8dot3)
            {
                // Disable 8.3 name creation in the specialize pass (before user accounts are created).
                var runSync = El("RunSynchronous");
                runSync.Add(ActionEl("RunSynchronousCommand",
                    El("Order", 1),
                    El("Path", "fsutil.exe 8dot3name set C: 1")));
                runSync.Add(ActionEl("RunSynchronousCommand",
                    El("Order", 2),
                    El("Path", "fsutil.exe behavior set disable8dot3 1")));
                specializeComponents.Add(Component("Microsoft-Windows-Deployment", runSync));
            }
            var specialize = El("settings", new XAttribute("pass", "specialize"), specializeComponents.ToArray());

            var localAccount = ActionEl("LocalAccount",
                El("Password", El("Value", o.AccountPassword ?? ""), El("PlainText", "true")),
                El("Description", "Local administrator"),
                El("DisplayName", o.AccountName),
                El("Group", "Administrators"),
                El("Name", o.AccountName));

            var oobe = El("settings", new XAttribute("pass", "oobeSystem"),
                Component("Microsoft-Windows-International-Core",
                    El("InputLocale", inputLocale),
                    El("SystemLocale", o.SystemLocale),
                    El("UILanguage", o.UiLanguage),
                    El("UserLocale", o.UserLocale)),
                Component("Microsoft-Windows-Shell-Setup",
                    El("OOBE",
                        El("HideEULAPage", "true"),
                        El("HideOEMRegistrationScreen", "true"),
                        El("HideOnlineAccountScreens", "true"),
                        El("HideWirelessSetupInOOBE", "true"),
                        El("ProtectYourPC", 3)),
                    El("UserAccounts", El("LocalAccounts", localAccount))));

            var root = new XElement(Ns + "unattend",
                new XAttribute(XNamespace.Xmlns + "wcm", Wcm.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance"),
                winPe, specialize, oobe);

            return new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        }

        public static void Save(UnattendedOptions o, string path)
        {
            var doc = Build(o);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                Encoding = new UTF8Encoding(false),
                NewLineChars = "\r\n"
            };
            using (var writer = XmlWriter.Create(path, settings))
            {
                doc.Save(writer);
            }
        }
    }
}
