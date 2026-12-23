using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace IsoToolkit.Core
{
    /// <summary>Thin, logged wrapper around dism.exe for offline image servicing.</summary>
    public sealed class ImageService
    {
        private readonly Action<string> _log;
        public string DismExe { get; private set; }

        public ImageService(Action<string> log)
        {
            _log = log ?? delegate { };
            DismExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "Dism.exe");
        }

        private static bool IsNoise(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return true;
            string t = line.Trim();
            if (t.Length == 0) return true;
            if (t.StartsWith("[", StringComparison.Ordinal) && t.EndsWith("]", StringComparison.Ordinal)) return true;
            if (t.StartsWith("=", StringComparison.Ordinal)) return true;
            if (t.All(c => c == '[' || c == '=' || c == ']' || c == ' ' || c == '.' || char.IsDigit(c) || c == '%')) return true;
            return false;
        }

        private CommandResult Run(string arguments, CancellationToken ct, bool logOutput)
        {
            _log("dism.exe " + arguments);
            var res = CommandRunner.Run(DismExe, "/English " + arguments, line =>
            {
                if (logOutput && !IsNoise(line)) _log("  | " + line);
            }, ct);
            if (!res.Success && res.ExitCode != 0)
            {
                _log("dism.exe exited with code " + res.ExitCode + (res.Canceled ? " (canceled)" : ""));
            }
            return res;
        }

        // ------------------------------------------------------------------ WIM info
        public List<WimEdition> ListEditions(string imageFile, CancellationToken ct, out string error)
        {
            error = null;
            var res = Run(string.Format("/Get-WimInfo /WimFile:\"{0}\"", imageFile), ct, false);
            if (!res.Success)
            {
                error = res.ExitCode == 740
                    ? "DISM requires administrator rights (exit code 740). Click 'Restart as Administrator' to list editions and mount the image."
                    : res.CombinedOutput.Trim();
                return new List<WimEdition>();
            }
            return DismParser.ParseWimInfo(res.StandardOutput);
        }

        // ------------------------------------------------------------------ Mount / unmount
        public CommandResult Mount(string imageFile, int index, string mountDir, CancellationToken ct)
        {
            PathUtil.EnsureDirectory(mountDir);
            return Run(string.Format("/Mount-Image /ImageFile:\"{0}\" /Index:{1} /MountDir:\"{2}\"", imageFile, index, mountDir), ct, true);
        }

        public CommandResult Unmount(string mountDir, bool commit, CancellationToken ct)
        {
            return Run(string.Format("/Unmount-Image /MountDir:\"{0}\" /{1}", mountDir, commit ? "Commit" : "Discard"), ct, true);
        }

        // ------------------------------------------------------------------ Provisioned apps
        public List<ProvisionedApp> GetProvisionedApps(string mountDir, CancellationToken ct, out string error)
        {
            error = null;
            var res = Run(string.Format("/Image:\"{0}\" /Get-ProvisionedAppxPackages", mountDir), ct, false);
            if (!res.Success)
            {
                error = res.CombinedOutput.Trim();
                return new List<ProvisionedApp>();
            }
            var apps = DismParser.ParseProvisionedApps(res.StandardOutput);
            foreach (var app in apps)
            {
                var info = AppCatalog.Match(app.FamilyName);
                app.FriendlyName = info.FriendlyName;
                app.Category = info.Category;
                app.Recommended = info.Recommended;
                app.Note = info.Note;
                app.Selected = info.Recommended;
            }
            return apps;
        }

        public CommandResult RemoveProvisionedApp(string mountDir, string packageName, CancellationToken ct)
        {
            return Run(string.Format("/Image:\"{0}\" /Remove-ProvisionedAppxPackage /PackageName:\"{1}\"", mountDir, packageName), ct, true);
        }

        // ------------------------------------------------------------------ Capabilities
        public List<CapabilityItem> GetCapabilities(string mountDir, CancellationToken ct, out string error)
        {
            error = null;
            var res = Run(string.Format("/Image:\"{0}\" /Get-Capabilities", mountDir), ct, false);
            if (!res.Success)
            {
                error = res.CombinedOutput.Trim();
                return new List<CapabilityItem>();
            }
            var caps = DismParser.ParseCapabilities(res.StandardOutput);
            foreach (var c in caps) c.Selected = false; // user opts in explicitly
            return caps;
        }

        public CommandResult RemoveCapability(string mountDir, string identity, CancellationToken ct)
        {
            return Run(string.Format("/Image:\"{0}\" /Remove-Capability /CapabilityName:{1}", mountDir, identity), ct, true);
        }

        // ------------------------------------------------------------------ System apps (Windows\SystemApps)
        /// <summary>
        /// Lists inbox system apps (folders under Windows\SystemApps) of the mounted image.
        /// Essential and uncatalogued folders are flagged Caution but remain selectable.
        /// </summary>
        public List<SystemAppItem> GetSystemApps(string mountDir, out string error)
        {
            error = null;
            var list = new List<SystemAppItem>();
            try
            {
                string dir = Path.Combine(mountDir, "Windows", "SystemApps");
                if (!Directory.Exists(dir)) return list;
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    var info = SystemAppCatalog.Match(name);
                    list.Add(new SystemAppItem
                    {
                        FolderName = name,
                        FriendlyName = info.FriendlyName,
                        Description = info.Description,
                        Essential = info.Essential,
                        Uncatalogued = info.Uncatalogued,
                        Recommended = info.Recommended,
                        Selected = info.Recommended
                    });
                }
                list = list.OrderBy(x => x.Recommended ? 0 : (x.Caution ? 2 : 1)).ThenBy(x => x.FriendlyName, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return list;
        }

        /// <summary>
        /// Deletes a system app folder from the mounted image (the folder is marked for removal
        /// when the image is committed). Every folder can be removed; caution is shown in the UI.
        /// Returns null on success.
        /// </summary>
        public string RemoveSystemApp(string mountDir, string folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName) || folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return "invalid system app folder name";
            try
            {
                string dir = PathUtil.Extend(Path.Combine(mountDir, "Windows", "SystemApps", folderName));
                if (!Directory.Exists(dir)) return null;
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var attr = File.GetAttributes(f);
                        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
                    }
                    catch { /* best effort */ }
                }
                Directory.Delete(dir, true);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // ------------------------------------------------------------------ ESD -> WIM (experimental)
        public CommandResult ConvertEsdToWim(string esdFile, string wimFile, CancellationToken ct)
        {
            string error;
            var editions = ListEditions(esdFile, ct, out error);
            if (editions.Count == 0)
            {
                return new CommandResult { ExitCode = -1, StandardError = "Could not read ESD image info: " + error };
            }
            if (File.Exists(wimFile)) File.Delete(wimFile);
            CommandResult last = null;
            foreach (var ed in editions)
            {
                string args = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SourceIndex:{1} /DestinationImageFile:\"{2}\" /Compress:max",
                    esdFile, ed.Index.ToString(CultureInfo.InvariantCulture), wimFile);
                last = Run(args, ct, false);
                if (!last.Success) return last;
            }
            return last ?? new CommandResult { ExitCode = 0 };
        }

        // ------------------------------------------------------------------ Image OS info
        /// <summary>Reads product/build information from the mounted image's SOFTWARE hive.</summary>
        public ImageOsInfo ReadImageOsInfo(string mountDir)
        {
            var info = new ImageOsInfo();
            OfflineHive hive = null;
            try
            {
                hive = OfflineHive.Load(mountDir, HiveKind.Software, null);
                using (var cv = hive.OpenSubKey(@"Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (cv != null)
                    {
                        info.ProductName = Convert.ToString(cv.GetValue("ProductName", ""));
                        info.DisplayVersion = Convert.ToString(cv.GetValue("DisplayVersion", cv.GetValue("ReleaseId", "")));
                        info.EditionId = Convert.ToString(cv.GetValue("EditionID", ""));
                        string build = Convert.ToString(cv.GetValue("CurrentBuildNumber", cv.GetValue("CurrentBuild", "")));
                        info.Build = build;
                        int n;
                        if (int.TryParse(build, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) info.BuildNumber = n;
                    }
                }
                if (info.IsWindows11 && info.ProductName.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                {
                    info.ProductName = "Windows 11" + info.ProductName.Substring("Windows 10".Length);
                }
            }
            catch (Exception ex)
            {
                _log("Could not read image OS info: " + ex.Message);
            }
            finally
            {
                if (hive != null) hive.Dispose();
            }
            return info;
        }
    }
}
