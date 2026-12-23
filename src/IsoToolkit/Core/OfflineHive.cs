using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace IsoToolkit.Core
{
    public enum HiveKind
    {
        Software,       // \Windows\System32\config\SOFTWARE   -> HKLM\SOFTWARE of the image
        System,         // \Windows\System32\config\SYSTEM     -> HKLM\SYSTEM of the image
        DefaultUser,    // \Windows\System32\config\DEFAULT    -> HKU\.DEFAULT
        DefaultProfile  // \Users\Default\NTUSER.DAT           -> HKCU of every newly created user
    }

    /// <summary>
    /// Loads a registry hive file from a mounted Windows image under a uniquely named
    /// temporary key in HKLM (using reg.exe, which enables the required backup/restore
    /// privileges). Only the temporary key is ever touched; the host's own keys are
    /// never modified. The hive is always unloaded on Dispose.
    /// </summary>
    public sealed class OfflineHive : IDisposable
    {
        private static int _counter;
        private bool _loaded;
        private readonly Action<string> _log;

        public HiveKind Kind { get; private set; }
        public string HiveFile { get; private set; }
        /// <summary>Key path relative to HKLM, e.g. "ITK_OFFLINE_1234_1_SOFTWARE".</summary>
        public string TempKeyName { get; private set; }

        private OfflineHive(HiveKind kind, string file, string tempKeyName, Action<string> log)
        {
            Kind = kind; HiveFile = file; TempKeyName = tempKeyName; _log = log;
        }

        public static string DisplayName(HiveKind kind)
        {
            switch (kind)
            {
                case HiveKind.Software: return "SOFTWARE (HKLM\\SOFTWARE)";
                case HiveKind.System: return "SYSTEM (HKLM\\SYSTEM)";
                case HiveKind.DefaultUser: return "DEFAULT (HKU\\.DEFAULT)";
                default: return "NTUSER.DAT (default user profile)";
            }
        }

        public static string RelativeHiveFile(HiveKind kind)
        {
            switch (kind)
            {
                case HiveKind.Software: return Path.Combine("Windows", "System32", "config", "SOFTWARE");
                case HiveKind.System: return Path.Combine("Windows", "System32", "config", "SYSTEM");
                case HiveKind.DefaultUser: return Path.Combine("Windows", "System32", "config", "DEFAULT");
                default: return Path.Combine("Users", "Default", "NTUSER.DAT");
            }
        }

        public static OfflineHive Load(string mountDir, HiveKind kind, Action<string> log)
        {
            string file = Path.Combine(mountDir, RelativeHiveFile(kind));
            if (!File.Exists(file))
                throw new FileNotFoundException("Registry hive not found in mounted image: " + file, file);

            string tempKey = string.Format("ITK_OFFLINE_{0}_{1}_{2}",
                Process.GetCurrentProcess().Id, Interlocked.Increment(ref _counter), kind.ToString().ToUpperInvariant());

            var hive = new OfflineHive(kind, file, tempKey, log);
            var res = CommandRunner.Run(RegExe, string.Format("load \"HKLM\\{0}\" \"{1}\"", tempKey, file));
            if (!res.Success)
            {
                throw new InvalidOperationException(string.Format(
                    "Failed to load hive {0} ({1}): {2}", DisplayName(kind), file, res.CombinedOutput.Trim()));
            }
            hive._loaded = true;
            if (log != null) log("Loaded offline hive " + DisplayName(kind));
            return hive;
        }

        public static string RegExe
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "reg.exe"); }
        }

        /// <summary>Resolves "CurrentControlSet" to the active ControlSetNNN of an offline SYSTEM hive.</summary>
        public string ResolvePath(string relativePath)
        {
            relativePath = (relativePath ?? string.Empty).Trim('\\');
            if (Kind == HiveKind.System && relativePath.StartsWith("CurrentControlSet", StringComparison.OrdinalIgnoreCase))
            {
                int currentSet = 1;
                using (var select = Registry.LocalMachine.OpenSubKey(TempKeyName + "\\Select", false))
                {
                    if (select != null)
                    {
                        object v = select.GetValue("Current");
                        if (v is int) currentSet = (int)v;
                    }
                }
                string actual = "ControlSet" + currentSet.ToString("000");
                relativePath = actual + relativePath.Substring("CurrentControlSet".Length);
            }
            return relativePath.Trim('\\');
        }

        /// <summary>Opens (and optionally creates) a subkey below the loaded hive root.</summary>
        public RegistryKey OpenSubKey(string relativePath, bool writable)
        {
            if (!_loaded) throw new ObjectDisposedException("OfflineHive");
            string full = TempKeyName;
            string rel = ResolvePath(relativePath);
            if (rel.Length > 0) full = TempKeyName + "\\" + rel;
            if (writable)
                return Registry.LocalMachine.CreateSubKey(full, RegistryKeyPermissionCheck.ReadWriteSubTree);
            return Registry.LocalMachine.OpenSubKey(full, false);
        }

        public void Dispose()
        {
            if (!_loaded) return;
            _loaded = false;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var res = CommandRunner.Run(RegExe, string.Format("unload \"HKLM\\{0}\"", TempKeyName));
                if (res.Success)
                {
                    if (_log != null) _log("Unloaded offline hive " + DisplayName(Kind));
                    return;
                }
                Thread.Sleep(250);
            }
            if (_log != null) _log("WARNING: could not unload temporary registry hive HKLM\\" + TempKeyName + " - it will disappear on reboot.");
        }
    }
}
