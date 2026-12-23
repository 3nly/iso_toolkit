using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace IsoToolkit.Core
{
    /// <summary>Environment discovery: elevation, paths, settings, oscdimg lookup.</summary>
    public static class AppEnvironment
    {
        public static string ExePath
        {
            get { return System.Reflection.Assembly.GetExecutingAssembly().Location; }
        }

        public static string ExeDirectory
        {
            get { return Path.GetDirectoryName(ExePath); }
        }

        /// <summary>Project root (parent of the bin folder that holds the exe).</summary>
        public static string RootDirectory
        {
            get
            {
                string dir = ExeDirectory.TrimEnd('\\');
                string name = Path.GetFileName(dir);
                if (string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "app", StringComparison.OrdinalIgnoreCase))
                {
                    var parent = Directory.GetParent(dir);
                    if (parent != null) return parent.FullName;
                }
                return dir;
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(RootDirectory, "settings.json"); }
        }

        public static bool IsAdministrator
        {
            get
            {
                try
                {
                    using (var id = WindowsIdentity.GetCurrent())
                    {
                        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                    }
                }
                catch { return false; }
            }
        }

        public static AppSettings LoadSettings()
        {
            var s = JsonStore.Load<AppSettings>(SettingsPath) ?? new AppSettings();
            if (string.IsNullOrWhiteSpace(s.WorkspacePath)) s.WorkspacePath = Path.Combine(RootDirectory, "workspace");
            return s;
        }

        public static void SaveSettings(AppSettings s)
        {
            try { JsonStore.Save(SettingsPath, s); }
            catch { /* settings are a convenience; ignore read-only locations */ }
        }

        public static string FindOscdimg(AppSettings s)
        {
            return IsoBuilder.FindOscdimg(s == null ? null : s.OscdimgPath, ExeDirectory, RootDirectory);
        }

        /// <summary>Starts a new elevated copy of this executable. Returns false if UAC was declined.</summary>
        public static bool RestartElevated()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = ExePath,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                return true;
            }
            catch { return false; }
        }

        public static void OpenFolder(string path)
        {
            try
            {
                if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        public static string WindowsBuildDescription
        {
            get
            {
                try
                {
                    var os = Environment.OSVersion;
                    return string.Format("Windows {0}.{1}.{2}", os.Version.Major, os.Version.Minor, os.Version.Build);
                }
                catch { return "Windows"; }
            }
        }
    }
}
