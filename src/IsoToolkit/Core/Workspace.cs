using System;
using System.IO;
using System.Web.Script.Serialization;

namespace IsoToolkit.Core
{
    /// <summary>Persisted application settings (stored next to the executable).</summary>
    public sealed class AppSettings
    {
        public string WorkspacePath { get; set; }
        public string OscdimgPath { get; set; }
        public string LastSourcePath { get; set; }
    }

    /// <summary>Persisted workspace state (stored in the workspace folder).</summary>
    public sealed class WorkspaceState
    {
        public string SourceKind { get; set; }        // "ISO" or "Folder"
        public string SourcePath { get; set; }
        public string EditionName { get; set; }
        public int SelectedIndex { get; set; }
        public bool IsMounted { get; set; }
        public string ImageOsDisplay { get; set; }    // e.g. "Windows 10 Pro 22H2 (build 19045)"
        public int ImageBuild { get; set; }
    }

    public static class JsonStore
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        public static T Load<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path, System.Text.Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return null;
                return Serializer.Deserialize<T>(text);
            }
            catch
            {
                return null;
            }
        }

        public static void Save<T>(string path, T value)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string text = Serializer.Serialize(value);
            File.WriteAllText(path, text, new System.Text.UTF8Encoding(false));
        }
    }

    /// <summary>Describes the folder layout used for servicing one ISO.</summary>
    public sealed class Workspace
    {
        public string Root { get; private set; }
        public string IsoDir { get { return Path.Combine(Root, "iso"); } }
        public string MountDir { get { return Path.Combine(Root, "mount", "install"); } }
        public string OutputDir { get { return Path.Combine(Root, "output"); } }
        public string TempDir { get { return Path.Combine(Root, "temp"); } }
        public string LogsDir { get { return Path.Combine(Root, "logs"); } }
        public string StatePath { get { return Path.Combine(Root, "state.json"); } }

        public string InstallWim { get { return Path.Combine(IsoDir, "sources", "install.wim"); } }
        public string InstallEsd { get { return Path.Combine(IsoDir, "sources", "install.esd"); } }
        public string BootWim { get { return Path.Combine(IsoDir, "sources", "boot.wim"); } }
        public string UnattendPath { get { return Path.Combine(IsoDir, "autounattend.xml"); } }

        public Workspace(string root)
        {
            Root = Path.GetFullPath(root);
        }

        public void EnsureCreated()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Path.Combine(Root, "mount"));
            Directory.CreateDirectory(OutputDir);
            Directory.CreateDirectory(TempDir);
            Directory.CreateDirectory(LogsDir);
        }

        public WorkspaceState LoadState()
        {
            return JsonStore.Load<WorkspaceState>(StatePath) ?? new WorkspaceState();
        }

        public void SaveState(WorkspaceState state)
        {
            JsonStore.Save(StatePath, state);
        }

        /// <summary>Heuristic: does the mount folder look like a mounted Windows image?</summary>
        public bool LooksMounted
        {
            get
            {
                try
                {
                    return Directory.Exists(Path.Combine(MountDir, "Windows", "System32")) &&
                           File.Exists(Path.Combine(MountDir, "Windows", "System32", "ntoskrnl.exe"));
                }
                catch { return false; }
            }
        }
    }
}
