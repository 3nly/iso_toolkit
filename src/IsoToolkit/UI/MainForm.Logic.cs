using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    public sealed partial class MainForm
    {
        private sealed class SlimLoadResult
        {
            public List<ProvisionedApp> Apps = new List<ProvisionedApp>();
            public List<CapabilityItem> Caps = new List<CapabilityItem>();
            public List<SystemAppItem> SystemApps = new List<SystemAppItem>();
            public string AppsError;
            public string CapsError;
            public string SystemAppsError;
        }

        private string _isoHashPath;
        private string _isoHashValue;

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_demoMode)
            {
                try { await RunScreenshotModeAsync(); }
                catch (Exception ex) { File.WriteAllText(Path.Combine(_screenshotDir, "error.txt"), ex.ToString()); }
                Close();
                return;
            }
            if (!string.IsNullOrEmpty(_selfTestOut))
            {
                // Headless smoke test of the real startup path: initialize, report UI state, exit.
                string report;
                try
                {
                    StartPosition = FormStartPosition.Manual;
                    Location = new Point(-4000, -4000);
                    ShowInTaskbar = false;
                    await InitializeAsync();
                    report = string.Join(Environment.NewLine, new[]
                    {
                        "init=OK",
                        "admin=" + AppEnvironment.IsAdministrator,
                        "workspace=" + _ws.Root,
                        "oscdimg=" + (_txtOscdimg.Text ?? ""),
                        "tweaks=" + _tweaks.Count,
                        "editions=" + _editions.Count,
                        "btnMountEnabled=" + _btnMount.Enabled,
                        "btnApplyEnabled=" + _btnApply.Enabled,
                        "btnBuildEnabled=" + _btnBuildIso.Enabled,
                        "status=" + _statusLabel.Text,
                        "logLines=" + _txtLog.Lines.Length
                    });
                }
                catch (Exception ex)
                {
                    report = "init=FAILED" + Environment.NewLine + ex;
                }
                File.WriteAllText(_selfTestOut, report);
                Close();
                return;
            }
            if (Screen.PrimaryScreen != null && Screen.PrimaryScreen.WorkingArea.Height < 820)
                WindowState = FormWindowState.Maximized;
            await InitializeAsync();
        }

        private WimEdition SelectedEdition
        {
            get
            {
                if (_lvEditions != null && _lvEditions.SelectedItems.Count > 0)
                    return _lvEditions.SelectedItems[0].Tag as WimEdition;
                return null;
            }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Trim();
            return s.Length <= max ? s : s.Substring(0, max) + " ...";
        }

        private static string JoinNames(IEnumerable<string> names, int max)
        {
            var list = names.ToList();
            string joined = string.Join(", ", list.Take(max));
            if (list.Count > max) joined += ", ... (+" + (list.Count - max) + " more)";
            return joined;
        }

        private static string ShortenPath(string rel, int max)
        {
            if (string.IsNullOrEmpty(rel)) return "";
            if (rel.Length <= max) return rel;
            return "..." + rel.Substring(rel.Length - max);
        }

        // ================================================================== startup
        private async Task InitializeAsync()
        {
            try
            {
                _ws.EnsureCreated();
                OpenLogFile();
            }
            catch (Exception ex)
            {
                Log("WARNING: could not create workspace/log folder: " + ex.Message);
            }
            Log("ISO Toolkit started (" + AppEnvironment.WindowsBuildDescription + ").");
            Log("Workspace: " + _ws.Root);
            RefreshAdminBadge();
            _lblWorkspaceInfo.Text = "Workspace: " + _ws.Root;
            DetectOscdimg(false);
            if (!AppEnvironment.IsAdministrator)
                Log("Not elevated: extracting media works; mounting the image, applying changes and registry tweaks require 'Restart as Administrator'.");
            await LoadWorkspaceFromDiskAsync();
            UpdateUnattendEnabledState();
            UpdateSourceUi();
            UpdateUnattendEditionLabel();
            if (string.IsNullOrWhiteSpace(_txtOutputIso.Text)) _txtOutputIso.Text = DefaultOutputPath();
            UpdateSelectionCounts();
            RefreshSummary();
            SetStatus("Ready");
        }

        private async Task LoadWorkspaceFromDiskAsync()
        {
            _editions.Clear();
            _apps.Clear();
            _caps.Clear();
            _mounted = false;
            _os = null;
            _unsavedChanges = false;
            _state = _ws.LoadState();

            bool hasWim = _demoMode || File.Exists(_ws.InstallWim);
            bool hasEsd = !_demoMode && File.Exists(_ws.InstallEsd);
            if (!hasWim && !hasEsd)
            {
                PopulateEditions();
                UpdateMountedUi();
                return;
            }

            if (_ws.LooksMounted) _mounted = true;

            string imageFile = hasWim ? _ws.InstallWim : _ws.InstallEsd;
            try
            {
                _editions = await Task.Run(() =>
                {
                    string err;
                    var list = _dism.ListEditions(imageFile, CancellationToken.None, out err);
                    if (list.Count == 0 && !string.IsNullOrEmpty(err)) Log("Could not read image editions: " + Truncate(err, 400));
                    return list;
                });
            }
            catch (Exception ex)
            {
                Log("Could not read image editions: " + ex.Message);
            }
            Log(string.Format("Workspace media found: {0} edition(s) in {1}.", _editions.Count, imageFile));
            PopulateEditions();
            if (_mounted)
            {
                Log("An image is mounted at " + _ws.MountDir + ".");
                if (AppEnvironment.IsAdministrator)
                {
                    _os = await Task.Run(() => _dism.ReadImageOsInfo(_ws.MountDir));
                    if (_os != null && _os.BuildNumber > 0) Log("Mounted image: " + _os.Display);
                    await RefreshSlimListsAsync(true);
                }
            }
            UpdateMountedUi();
            if (!string.IsNullOrWhiteSpace(_state.SourcePath) && _state.SourceKind == "ISO" && string.IsNullOrWhiteSpace(_txtIsoPath.Text)) _txtIsoPath.Text = _state.SourcePath;
        }

        private WimEdition PickDefaultEdition()
        {
            if (_editions.Count == 0) return null;
            // Preference order: IoT Enterprise LTSC (longest servicing) > Enterprise LTSC > Pro > first edition.
            Func<WimEdition, string> name = e => e.Name ?? "";
            var pick = _editions.FirstOrDefault(e =>
                    name(e).IndexOf("IoT Enterprise", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name(e).IndexOf("LTSC", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name(e).IndexOf("Subscription", StringComparison.OrdinalIgnoreCase) < 0)
                ?? _editions.FirstOrDefault(e =>
                    name(e).IndexOf("Enterprise", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name(e).IndexOf("LTSC", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name(e).IndexOf("IoT", StringComparison.OrdinalIgnoreCase) < 0)
                ?? _editions.FirstOrDefault(e => name(e).Equals("Windows 10 Pro", StringComparison.OrdinalIgnoreCase) || name(e).Equals("Windows 11 Pro", StringComparison.OrdinalIgnoreCase))
                ?? _editions.FirstOrDefault(e =>
                    name(e).IndexOf("Pro", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    name(e).IndexOf("Pro N", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name(e).IndexOf("Education", StringComparison.OrdinalIgnoreCase) < 0);
            return pick ?? _editions[0];
        }

        private void PopulateEditions()
        {
            _lvEditions.BeginUpdate();
            _lvEditions.Items.Clear();
            foreach (var ed in _editions)
            {
                var item = new ListViewItem(ed.Index.ToString());
                item.SubItems.Add(ed.Name ?? "");
                item.SubItems.Add(ed.Description ?? "");
                item.SubItems.Add(ed.SizeDisplay);
                item.Tag = ed;
                _lvEditions.Items.Add(item);
            }
            _lvEditions.EndUpdate();

            if (_editions.Count == 0)
            {
                OnEditionSelectionChanged();
                return;
            }

            var pick = _editions.FirstOrDefault(e => e.Index == _state.SelectedIndex) ?? PickDefaultEdition();
            foreach (ListViewItem it in _lvEditions.Items)
            {
                var ed = (WimEdition)it.Tag;
                if (ed.Index == pick.Index)
                {
                    it.Selected = true;
                    it.Focused = true;
                    it.EnsureVisible();
                    break;
                }
            }
            if (_lvEditions.SelectedItems.Count == 0) _lvEditions.Items[0].Selected = true;
            OnEditionSelectionChanged();
        }

        private void OnEditionSelectionChanged()
        {
            var ed = SelectedEdition;
            if (ed != null)
            {
                _state.SelectedIndex = ed.Index;
                _state.EditionName = ed.Name;
                SaveStateQuietly();
            }
            UpdateUnattendEditionLabel();
            UpdateSourceUi();
            RefreshSummary();
        }

        private void UpdateUnattendEditionLabel()
        {
            if (_lblUnattendEdition == null) return;
            var ed = SelectedEdition;
            _lblUnattendEdition.Text = ed == null ? "Image edition: (none selected in step 1)" : string.Format("Image edition: [{0}] {1}", ed.Index, ed.Name);
        }

        private void SaveStateQuietly()
        {
            try
            {
                _state.IsMounted = _mounted;
                if (_os != null && _os.BuildNumber > 0) _state.ImageBuild = _os.BuildNumber;
                if (_os != null) _state.ImageOsDisplay = _os.Display;
                _ws.SaveState(_state);
            }
            catch { }
        }

        // ================================================================== source actions
        private bool RequireAdmin()
        {
            if (AppEnvironment.IsAdministrator) return true;
            var r = MessageBox.Show(this,
                "This action needs administrator rights (to mount the Windows image with DISM, load offline registry hives and apply changes).\r\n\r\nRestart ISO Toolkit as Administrator now?",
                "Administrator rights required", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes && AppEnvironment.RestartElevated()) Close();
            return false;
        }

        private async Task ExtractIsoClickAsync()
        {
            // Reading the ISO's UDF file system needs no elevation and no virtual disk service.
            string path = _txtIsoPath.Text.Trim();
            if (path.Length == 0 || !File.Exists(path))
            {
                MessageBox.Show(this, "Choose a Windows ISO file first.", "Extract ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_mounted)
            {
                MessageBox.Show(this, "An image is currently mounted. Save or discard it in step 1 before replacing the workspace media.", "Extract ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _settings.LastSourcePath = path;
            AppEnvironment.SaveSettings(_settings);
            var cts = new CancellationTokenSource();
            _cts = cts;
            try
            {
                await RunBusyAsync("Extracting ISO to workspace...", async () =>
                {
                    // Record the source hash so the image can be verified against published SHA256 values.
                    SetStatus("Computing ISO SHA256...");
                    string hash = (_isoHashPath == path && _isoHashValue != null)
                        ? _isoHashValue
                        : await Task.Run(() => PathUtil.Sha256File(path));
                    _isoHashPath = path;
                    _isoHashValue = hash;
                    SetIsoHashLabel(path, hash);
                    Log("ISO SHA256: " + hash);
                    SetProgress(true, ProgressBarStyle.Continuous, 0);
                    await Task.Run(() => MediaExtractor.ExtractIso(path, _ws, Log,
                        p =>
                        {
                            SetProgress(true, ProgressBarStyle.Continuous, p.Percent);
                            SetStatus(string.Format("Copying ISO: {0}%  ({1} of {2})  {3}", p.Percent, PathUtil.FormatBytes(p.BytesDone), PathUtil.FormatBytes(p.BytesTotal), ShortenPath(p.CurrentFile, 46)));
                        }, cts.Token));
                    await AfterMediaReadyAsync("ISO", path);
                    SetProgress(false, ProgressBarStyle.Marquee);
                    SetStatus("Media ready");
                });
            }
            finally { _cts = null; }
        }

        private void SetIsoHashLabel(string path, string hash)
        {
            if (_lblIsoHash == null) return;
            if (hash == null)
            {
                _lblIsoHash.Text = string.IsNullOrEmpty(path) ? "SHA256: (browse to an ISO to compute and verify its hash)" : "SHA256: (not computed)";
                _lblIsoHash.ForeColor = Ui.Muted;
                return;
            }
            _lblIsoHash.Text = "SHA256: " + hash;
            _lblIsoHash.ForeColor = Ui.Text;
        }

        /// <summary>Computes the SHA256 of the selected ISO in the background and shows it under the source fields.</summary>
        private async Task UpdateIsoHashAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                _isoHashPath = null;
                _isoHashValue = null;
                SetIsoHashLabel("", null);
                return;
            }
            if (_isoHashPath == path && _isoHashValue != null)
            {
                SetIsoHashLabel(path, _isoHashValue);
                return;
            }
            _isoHashPath = path;
            _isoHashValue = null;
            if (_lblIsoHash != null)
            {
                _lblIsoHash.Text = "SHA256: computing ...";
                _lblIsoHash.ForeColor = Ui.Muted;
            }
            string hash;
            try { hash = await Task.Run(() => PathUtil.Sha256File(path)); }
            catch (Exception ex)
            {
                if (_lblIsoHash != null) { _lblIsoHash.Text = "SHA256: could not read file (" + ex.Message + ")"; _lblIsoHash.ForeColor = Ui.Warning; }
                return;
            }
            if (_isoHashPath != path) return; // a different file was selected meanwhile
            _isoHashValue = hash;
            SetIsoHashLabel(path, hash);
        }

        private async Task CopyFolderClickAsync()
        {
            string path = _txtFolderPath.Text.Trim();
            if (path.Length == 0 || !Directory.Exists(path))
            {
                MessageBox.Show(this, "Choose an extracted installation media folder first.", "Copy folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_mounted)
            {
                MessageBox.Show(this, "An image is currently mounted. Save or discard it in step 1 before replacing the workspace media.", "Copy folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var cts = new CancellationTokenSource();
            _cts = cts;
            try
            {
                await RunBusyAsync("Copying media folder to workspace...", async () =>
                {
                    SetProgress(true, ProgressBarStyle.Continuous, 0);
                    await Task.Run(() => MediaExtractor.ExtractFolder(path, _ws, Log,
                        p =>
                        {
                            SetProgress(true, ProgressBarStyle.Continuous, p.Percent);
                            SetStatus(string.Format("Copying media: {0}%  ({1} of {2})  {3}", p.Percent, PathUtil.FormatBytes(p.BytesDone), PathUtil.FormatBytes(p.BytesTotal), ShortenPath(p.CurrentFile, 46)));
                        }, cts.Token));
                    await AfterMediaReadyAsync("Folder", path);
                    SetProgress(false, ProgressBarStyle.Marquee);
                    SetStatus("Media ready");
                });
            }
            finally { _cts = null; }
        }

        private async Task AfterMediaReadyAsync(string sourceKind, string sourcePath)
        {
            _state = new WorkspaceState
            {
                SourceKind = sourceKind,
                SourcePath = sourcePath,
                SelectedIndex = 0,
                IsMounted = false
            };
            _mounted = false;
            _os = null;
            _unsavedChanges = false;
            _apps.Clear();
            _caps.Clear();
            BindSlimLists();

            bool hasWim = File.Exists(_ws.InstallWim);
            bool hasEsd = File.Exists(_ws.InstallEsd);
            string imageFile = hasWim ? _ws.InstallWim : _ws.InstallEsd;
            Log("Prepared workspace media: " + (hasWim ? "install.wim" : "install.esd"));

            _editions = await Task.Run(() =>
            {
                string err;
                var list = _dism.ListEditions(imageFile, CancellationToken.None, out err);
                if (list.Count == 0 && !string.IsNullOrEmpty(err)) Log("Could not read image editions: " + Truncate(err, 400));
                return list;
            });
            Log(string.Format("Found {0} edition(s) in {1}.", _editions.Count, Path.GetFileName(imageFile)));
            PopulateEditions();
            if (string.IsNullOrWhiteSpace(_txtOutputIso.Text) || !_demoMode) _txtOutputIso.Text = DefaultOutputPath();
            UpdateMountedUi();
            SelectStep(0);
        }

        private string DefaultOutputPath()
        {
            string baseName = "Windows";
            if (!string.IsNullOrWhiteSpace(_state.SourcePath))
            {
                try
                {
                    string name = _state.SourceKind == "Folder" ? new DirectoryInfo(_state.SourcePath).Name : Path.GetFileNameWithoutExtension(_state.SourcePath);
                    if (!string.IsNullOrWhiteSpace(name)) baseName = name;
                }
                catch { }
            }
            return Path.Combine(_ws.OutputDir, baseName + "_ITK.iso");
        }

        // ================================================================== mount / unmount
        private async Task MountClickAsync()
        {
            if (!RequireAdmin()) return;
            if (_mounted) return;
            if (SelectedEdition == null) { MessageBox.Show(this, "Select an edition from the list first.", "Mount image", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (!File.Exists(_ws.InstallWim))
            {
                MessageBox.Show(this, "install.wim is not present. Convert install.esd first.", "Mount image", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            await RunBusyAsync("Mounting image...", async () =>
            {
                await MountCoreAsync();
                SetStatus("Image mounted — review apps and capabilities in step 2 (Slim)");
            });
        }

        private async Task MountCoreAsync()
        {
            var ed = SelectedEdition;
            if (ed == null) throw new InvalidOperationException("No edition is selected.");
            Log(string.Format("Mounting [{0}] {1} to {2} ...", ed.Index, ed.Name, _ws.MountDir));
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => _dism.Mount(_ws.InstallWim, ed.Index, _ws.MountDir, CancellationToken.None));
            if (!res.Success || !_ws.LooksMounted)
            {
                Log("Mount failed: " + Truncate(res.CombinedOutput, 800));
                throw new InvalidOperationException("Mounting the image failed." + Environment.NewLine + Environment.NewLine + Truncate(res.CombinedOutput.Trim(), 1200));
            }
            _mounted = true;
            _unsavedChanges = false;
            Log("Mounted in " + PathUtil.FormatDuration(sw.Elapsed) + ".");
            SetStatus("Reading image OS information...");
            _os = await Task.Run(() => _dism.ReadImageOsInfo(_ws.MountDir));
            if (_os != null && _os.BuildNumber > 0) Log("Detected " + _os.Display + " (" + _os.EditionId + ").");
            else Log("WARNING: could not determine the image OS build; Windows-version-specific tweaks will be skipped.");
            SaveStateQuietly();
            UpdateMountedUi();
            await RefreshSlimListsAsync(true);
        }

        private async Task CommitClickAsync()
        {
            if (!_mounted) return;
            if (MessageBox.Show(this, "Save all changes to install.wim and unmount?\r\n\r\nSaving (committing) can take several minutes.",
                    "Save & unmount", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            await UnmountAsync(true);
        }

        private async Task DiscardClickAsync()
        {
            if (!_mounted) return;
            if (MessageBox.Show(this, "Discard all changes made to the mounted image since the last commit?",
                    "Discard & unmount", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            await UnmountAsync(false);
        }

        private async Task UnmountAsync(bool commit)
        {
            if (!_mounted) return;
            await RunBusyAsync(commit ? "Saving changes and unmounting..." : "Discarding changes and unmounting...", async () =>
            {
                if (_os != null && _os.BuildNumber > 0) _state.ImageBuild = _os.BuildNumber;
                var sw = Stopwatch.StartNew();
                var res = await Task.Run(() => _dism.Unmount(_ws.MountDir, commit, CancellationToken.None));
                if (!res.Success)
                {
                    Log("Unmount failed: " + Truncate(res.CombinedOutput, 800));
                    throw new InvalidOperationException("Unmounting failed." + Environment.NewLine + Environment.NewLine + Truncate(res.CombinedOutput.Trim(), 1200));
                }
                _mounted = false;
                _os = null;
                _unsavedChanges = false;
                _apps.Clear();
                _caps.Clear();
                BindSlimLists();
                SaveStateQuietly();
                Log((commit ? "Changes committed to install.wim" : "Changes discarded") + " and image unmounted in " + PathUtil.FormatDuration(sw.Elapsed) + ".");
                if (commit) Log("You can now build the ISO in step 4 (Apply & Build).");
                UpdateMountedUi();
                SetStatus(commit ? "Changes saved to install.wim" : "Mounted image discarded");
            });
        }

        private async Task RefreshListsClickAsync()
        {
            if (!_mounted) return;
            if (!RequireAdmin()) return;
            await RunBusyAsync("Reloading apps and capabilities...", async () =>
            {
                await RefreshSlimListsAsync(true);
                Log("Reloaded provisioned apps and capabilities from the mounted image.");
                SetStatus("Lists reloaded");
            });
        }

        private async Task ConvertEsdClickAsync()
        {
            if (!RequireAdmin()) return;
            if (!File.Exists(_ws.InstallEsd)) return;
            if (File.Exists(_ws.InstallWim))
            {
                MessageBox.Show(this, "install.wim already exists in the workspace.", "ESD conversion", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Convert install.esd to install.wim?\r\n\r\nThis is experimental, needs several GB of free disk space and can take several minutes (the image is decompressed and recompressed with maximum compression).",
                    "Convert ESD to WIM", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            await RunBusyAsync("Converting install.esd to install.wim...", async () =>
            {
                var res = await Task.Run(() => _dism.ConvertEsdToWim(_ws.InstallEsd, _ws.InstallWim, CancellationToken.None));
                if (!res.Success)
                {
                    try { if (File.Exists(_ws.InstallWim)) File.Delete(_ws.InstallWim); } catch { }
                    Log("ESD conversion failed: " + Truncate(res.CombinedOutput, 800));
                    throw new InvalidOperationException("ESD conversion failed (exit code " + res.ExitCode + ")." + Environment.NewLine + Environment.NewLine + Truncate(res.CombinedOutput.Trim(), 1200));
                }
                Log("install.esd converted to " + _ws.InstallWim + " (" + PathUtil.FormatBytes(new FileInfo(_ws.InstallWim).Length) + ").");
                await AfterMediaReadyAsync("ESD", _ws.InstallEsd);
                SetStatus("ESD converted to WIM");
            });
        }

        // ================================================================== slim lists
        private SlimLoadResult LoadSlimData()
        {
            var r = new SlimLoadResult();
            r.Apps = _dism.GetProvisionedApps(_ws.MountDir, CancellationToken.None, out r.AppsError);
            r.Caps = _dism.GetCapabilities(_ws.MountDir, CancellationToken.None, out r.CapsError);
            string sysError;
            r.SystemApps = _dism.GetSystemApps(_ws.MountDir, out sysError);
            r.SystemAppsError = sysError;
            return r;
        }

        private async Task RefreshSlimListsAsync(bool preselectRecommended)
        {
            if (!_mounted || !AppEnvironment.IsAdministrator)
            {
                BindSlimLists();
                return;
            }
            SetStatus("Reading apps, system apps and capabilities...");
            SlimLoadResult data = null;
            await Task.Run(() => { data = LoadSlimData(); });
            if (!string.IsNullOrEmpty(data.AppsError)) Log("Could not read provisioned apps: " + Truncate(data.AppsError, 400));
            if (!string.IsNullOrEmpty(data.CapsError)) Log("Could not read capabilities: " + Truncate(data.CapsError, 400));
            if (!string.IsNullOrEmpty(data.SystemAppsError)) Log("Could not read system apps: " + Truncate(data.SystemAppsError, 400));
            _apps = data.Apps;
            _caps = data.Caps;
            _systemApps = data.SystemApps;
            foreach (var a in _apps) a.Selected = preselectRecommended && a.Recommended;
            foreach (var c in _caps) c.Selected = preselectRecommended && c.Recommended && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase);
            foreach (var x in _systemApps) x.Selected = preselectRecommended && x.Recommended;
            Log(string.Format("Loaded {0} provisioned app(s), {1} system app(s) and {2} capabilit(y/ies) from the mounted image.", _apps.Count, _systemApps.Count, _caps.Count));
            if (_apps.Count == 0 && _systemApps.Count > 0)
            {
                Log("This image has no provisioned Appx packages (normal for LTSC media); showing its system apps instead.");
                SelectSlimTab(1);
            }
            BindSlimLists();
            SetStatus("Ready");
        }

        private void BindSlimLists()
        {
            _dgvApps.DataSource = null;
            _dgvCaps.DataSource = null;
            _dgvSystemApps.DataSource = null;
            if (_mounted && _apps.Count > 0) _dgvApps.DataSource = new BindingList<ProvisionedApp>(_apps);
            if (_mounted && _caps.Count > 0) _dgvCaps.DataSource = new BindingList<CapabilityItem>(_caps);
            if (_mounted && _systemApps.Count > 0) _dgvSystemApps.DataSource = new BindingList<SystemAppItem>(_systemApps);
            UpdateSlimUi();
            UpdateSelectionCounts();
        }

        // ================================================================== UI state refresh
        private void UpdateSlimUi()
        {
            bool on = _mounted && AppEnvironment.IsAdministrator;
            if (_demoMode) on = true;
            if (_slimBanner.Parent != null) _slimBanner.Parent.Visible = !_mounted;
            _dgvApps.Enabled = on;
            _dgvCaps.Enabled = on;
            _dgvSystemApps.Enabled = on;
            _btnAppsRecommended.Enabled = on;
            _btnAppsToggle.Enabled = on;
            _btnCapsRecommended.Enabled = on;
            _btnCapsToggle.Enabled = on;
            _btnSysRecommended.Enabled = on;
            _btnSysToggle.Enabled = on;
            _btnReloadLists.Enabled = _mounted && AppEnvironment.IsAdministrator;
        }

        private void UpdateSourceUi()
        {
            if (_btnMount == null) return;
            bool admin = AppEnvironment.IsAdministrator || _demoMode;
            bool hasWim = _demoMode || File.Exists(_ws.InstallWim);
            bool hasEsd = !_demoMode && File.Exists(_ws.InstallEsd);
            bool esdOnly = hasEsd && !hasWim;

            _btnMount.Enabled = admin && !_mounted && SelectedEdition != null && hasWim;
            _btnCommit.Enabled = _mounted;
            _btnDiscard.Enabled = _mounted;
            _btnRefreshInfo.Enabled = _mounted && admin;
            _btnConvertEsd.Visible = esdOnly;
            _btnConvertEsd.Enabled = esdOnly && admin;
            _lblEsdNote.Visible = esdOnly;
            if (esdOnly)
                _lblEsdNote.Text = "install.esd detected. Convert it to install.wim to service this media (experimental, several minutes).";

            if (_mounted)
            {
                var ed = SelectedEdition;
                _lblMountStatus.Text = "● Mounted read-write" + (ed != null ? ": " + ed.Name : "");
                _lblMountStatus.ForeColor = Ui.Success;
                if (_os != null && _os.BuildNumber > 0)
                {
                    _lblOsInfo.Text = _os.Display + "\r\nTweaks are filtered for " + _os.ShortName + ".";
                    _lblOsInfo.ForeColor = Ui.Text;
                }
                else
                {
                    _lblOsInfo.Text = "OS build not detected.";
                    _lblOsInfo.ForeColor = Ui.Warning;
                }
            }
            else
            {
                _lblMountStatus.Text = "Status: no edition mounted." + (hasWim ? "" : (esdOnly ? " Convert ESD first." : " Extract media first."));
                _lblMountStatus.ForeColor = Ui.Muted;
                if (hasWim && _editions.Count == 0 && !admin)
                {
                    _lblOsInfo.Text = "DISM needs administrator rights to list editions. Click 'Restart as Administrator' (top right): the workspace media and editions load automatically.";
                    _lblOsInfo.ForeColor = Ui.Warning;
                }
                else
                {
                    _lblOsInfo.Text = "";
                }
            }
        }

        private void UpdateApplyButtons()
        {
            if (_btnApply == null) return;
            bool admin = AppEnvironment.IsAdministrator;
            bool hasWim = File.Exists(_ws.InstallWim);
            _btnApply.Enabled = admin && hasWim;
            _btnCommitApply.Enabled = _mounted;
            _btnDiscardApply.Enabled = _mounted;
            _btnBuildIso.Enabled = hasWim && !_mounted;
            _btnOpenOutput.Enabled = Directory.Exists(_ws.OutputDir);
        }

        private void UpdateMountedUi()
        {
            UpdateSourceUi();
            UpdateSlimUi();
            UpdateApplyButtons();
            RefreshSummary();
        }

        private void UpdateSelectionCounts()
        {
            if (_lblAppsCount == null) return;
            int appsSel = _apps.Count(a => a.Selected);
            _lblAppsCount.Text = _apps.Count == 0
                ? (_mounted ? "No provisioned apps in this image (normal for LTSC media)." : "Mount an edition to load apps.")
                : string.Format("{0} apps  ·  {1} to remove  ·  {2} kept", _apps.Count, appsSel, _apps.Count - appsSel);

            int capsSel = _caps.Count(c => c.Selected && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase));
            _lblCapsCount.Text = _caps.Count == 0
                ? (_mounted ? "No capabilities found." : "Mount an edition to load capabilities.")
                : string.Format("{0} capabilities  ·  {1} to remove  ·  {2} kept", _caps.Count, capsSel, _caps.Count - capsSel);

            if (_lblSysCount != null)
            {
                int sysSel = _systemApps.Count(x => x.Selected);
                _lblSysCount.Text = _systemApps.Count == 0
                    ? (_mounted ? "No system apps found." : "Mount an edition to load system apps.")
                    : string.Format("{0} system apps  ·  {1} to remove  ·  {2} kept", _systemApps.Count, sysSel, _systemApps.Count - sysSel);
            }

            int build = _os != null ? _os.BuildNumber : 0;
            var selectedTweaks = _tweaks.Where(t => t.Selected).Select(t => t.Definition).ToList();
            int applicable = selectedTweaks.Count(t => t.AppliesTo(build));
            string text = string.Format("{0} tweaks  ·  {1} to apply", _tweaks.Count, selectedTweaks.Count);
            if (build > 0 && applicable != selectedTweaks.Count) text += string.Format("  ·  {0} apply to {1}", applicable, _os.ShortName);
            _lblTweaksCount.Text = text;

            UpdateSlimTabTexts();
            RefreshSummary();
        }

        private void DetectOscdimg(bool updateTextBox)
        {
            string found = IsoBuilder.FindOscdimg(_settings.OscdimgPath, AppEnvironment.ExeDirectory, AppEnvironment.RootDirectory);
            if (updateTextBox || string.IsNullOrWhiteSpace(_txtOscdimg.Text) || !File.Exists(_txtOscdimg.Text))
                _txtOscdimg.Text = found ?? "";
            if (found != null)
            {
                _lblOscStatus.Text = "Found: " + found;
                _lblOscStatus.ForeColor = Ui.Success;
            }
            else
            {
                _lblOscStatus.Text = "oscdimg.exe not found — install the Windows ADK Deployment Tools, or place oscdimg.exe in the Bin folder (or browse to it).";
                _lblOscStatus.ForeColor = Ui.Danger;
            }
        }

        private void RefreshSummary()
        {
            if (_txtSummary == null) return;
            var sb = new StringBuilder();
            var ed = SelectedEdition;
            bool hasWim = _demoMode || File.Exists(_ws.InstallWim);
            bool hasEsd = !_demoMode && File.Exists(_ws.InstallEsd);

            if (!hasWim && !hasEsd)
            {
                sb.AppendLine("No installation media in the workspace yet.");
                sb.AppendLine("Use step 1 (Source) to extract a Windows 10 / 11 ISO or copy an extracted media folder.");
            }
            else
            {
                sb.AppendLine("Media        : " + _ws.IsoDir + (hasWim ? "  [install.wim]" : "  [install.esd only — convert to WIM first]"));
                if (ed != null)
                    sb.AppendLine(string.Format("Edition      : [{0}] {1}{2}", ed.Index, ed.Name,
                        string.IsNullOrEmpty(ed.Description) || ed.Description == ed.Name ? "" : "  —  " + ed.Description));
            }

            if (_mounted)
                sb.AppendLine("Image state  : MOUNTED read-write" + (_os != null && _os.BuildNumber > 0 ? "  —  " + _os.Display : "") +
                              (_unsavedChanges ? "   (changes applied, not committed yet)" : "   (nothing applied yet)"));
            else if (hasWim)
                sb.AppendLine("Image state  : not mounted   (Apply mounts the selected edition automatically)");

            if (hasWim || hasEsd)
            {
                int appsSel = _apps.Count(a => a.Selected);
                int capsSel = _caps.Count(c => c.Selected && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase));
                int sysSel = _systemApps.Count(x => x.Selected);
                var selCautionSys = _systemApps.Where(x => x.Selected && x.Caution).ToList();
                int build = _os != null ? _os.BuildNumber : 0;
                var selectedTweaks = _tweaks.Where(t => t.Selected).Select(t => t.Definition).ToList();
                int tweaksApply = selectedTweaks.Count(t => t.AppliesTo(build));

                sb.AppendLine();
                sb.AppendLine(string.Format("Slim         : {0} provisioned app(s), {1} system app(s) and {2} capabilit(y/ies) to remove", appsSel, sysSel, capsSel));
                if (appsSel > 0) sb.AppendLine("  apps       : " + JoinNames(_apps.Where(a => a.Selected).Select(a => a.AppDisplay), 6));
                if (sysSel > 0) sb.AppendLine("  system     : " + JoinNames(_systemApps.Where(x => x.Selected).Select(x => x.FriendlyName), 6));
                if (selCautionSys.Count > 0)
                    sb.AppendLine("  caution    : " + JoinNames(selCautionSys.Select(x => x.FriendlyName), 5) +
                                  (selCautionSys.Count > 5 ? " (+" + (selCautionSys.Count - 5) + " more)" : "") + "  — may break Windows setup or the shell");
                if (capsSel > 0) sb.AppendLine("  caps       : " + JoinNames(_caps.Where(c => c.Selected && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase)).Select(c => c.NameDisplay), 6));
                sb.AppendLine(string.Format("Tweaks       : {0} registry tweak(s) to apply", selectedTweaks.Count));
                if (selectedTweaks.Count > 0)
                {
                    if (build > 0) sb.AppendLine(string.Format("  applies    : {0} apply to {1}; {2} skipped (other Windows version)", tweaksApply, _os.ShortName, selectedTweaks.Count - tweaksApply));
                    else sb.AppendLine("  applies    : OS version not known yet — Windows 11-only tweaks are skipped on Windows 10 images");
                }
                if (_chkUnattend.Checked)
                {
                    var extras = new List<string>();
                    if (_chkBypassWin11.Checked) extras.Add("bypass Win11 checks");
                    if (!string.IsNullOrWhiteSpace(_txtProductKey.Text)) extras.Add("product key set");
                    sb.AppendLine(string.Format("Unattended   : autounattend.xml → image index {0} ({1}), account '{2}', {3}, wipes disk 0{4}",
                        ed != null ? ed.Index : 1, ed != null ? ed.Name : "?", (_txtAccount.Text ?? "").Trim(),
                        _cboDiskLayout.SelectedIndex <= 0 ? "UEFI GPT" : "BIOS MBR",
                        extras.Count > 0 ? "  (+ " + string.Join(", ", extras) + ")" : ""));
                }
                else
                    sb.AppendLine("Unattended   : disabled");
                if (!_chkUnattend.Checked && _demoMode == false && File.Exists(_ws.UnattendPath))
                    sb.AppendLine("  note       : workspace\\iso\\autounattend.xml already exists and will be kept as-is");

                sb.AppendLine();
                if (_mounted)
                    sb.AppendLine("Next         : [Apply changes to mounted image]  →  [Save & unmount (commit)]  →  build the ISO below.");
                else if (hasWim)
                    sb.AppendLine("Next         : [Apply changes] mounts the selected edition, applies the selections and leaves it mounted for review.");
                else
                    sb.AppendLine("Next         : Convert install.esd to install.wim (step 1) before applying or building.");
            }
            _txtSummary.Text = sb.ToString();

            if (_lblOutputInfo != null)
            {
                if (!string.IsNullOrWhiteSpace(_txtOutputIso.Text))
                    _lblOutputInfo.Text = string.Format("ISO label: {0}   ·   oscdimg packs workspace\\iso into the output file", (_state.ImageBuild >= 22000 ? "WIN11_ITK" : (_state.ImageBuild > 0 ? "WIN10_ITK" : "WIN_ITK")));
                else _lblOutputInfo.Text = "";
            }
        }

        // ================================================================== apply
        private UnattendedOptions BuildUnattendedOptionsFromUi(WimEdition ed)
        {
            if (ed == null) throw new InvalidOperationException("Select an edition in step 1 (Source) before enabling the unattended answer file.");
            var o = new UnattendedOptions();
            o.UiLanguage = (_cboLang.Text ?? "").Trim();
            o.SystemLocale = (_cboSystemLocale.Text ?? "").Trim();
            o.UserLocale = (_cboUserLocale.Text ?? "").Trim();
            o.InputLocale = (_txtInputLocale.Text ?? "").Trim();
            o.TimeZone = Convert.ToString(_cboTimeZone.SelectedItem ?? _cboTimeZone.Text ?? "UTC");
            o.ComputerName = (_txtComputerName.Text ?? "").Trim();
            o.AccountName = (_txtAccount.Text ?? "").Trim();
            o.AccountPassword = _txtPassword.Text ?? "";
            o.UefiGpt = _cboDiskLayout.SelectedIndex <= 0;
            o.EditionIndex = ed.Index;
            o.EditionName = ed.Name;
            o.BypassWin11Checks = _chkBypassWin11.Checked;
            o.ProductKey = (_txtProductKey.Text ?? "").Trim();
            return o;
        }

        private async Task ApplyChangesClickAsync()
        {
            if (!RequireAdmin()) return;
            if (!File.Exists(_ws.InstallWim))
            {
                MessageBox.Show(this, "sources\\install.wim was not found in the workspace. Extract the media (and convert install.esd if needed) in step 1 first.",
                    "Apply changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var ed = SelectedEdition;
            if (_chkUnattend.Checked)
            {
                try
                {
                    var opts = BuildUnattendedOptionsFromUi(ed);
                    UnattendedBuilder.Validate(opts);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "The unattended settings are not valid:\r\n\r\n" + ex.Message, "Unattended settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SelectStep(2);
                    SelectConfigureTab(1);
                    return;
                }
            }

            var appsToRemove = _apps.Where(a => a.Selected).ToList();
            var capsToRemove = _caps.Where(c => c.Selected && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase)).ToList();
            var sysAppsToRemove = _systemApps.Where(x => x.Selected).ToList();
            var cautionSysApps = sysAppsToRemove.Where(x => x.Caution).ToList();
            var tweaksToApply = _tweaks.Where(t => t.Selected).Select(t => t.Definition).ToList();
            bool unattend = _chkUnattend.Checked;

            if (!_mounted && appsToRemove.Count == 0 && sysAppsToRemove.Count == 0 && capsToRemove.Count == 0 && tweaksToApply.Count == 0 && !unattend)
            {
                var r = MessageBox.Show(this,
                    "No changes are selected yet.\r\n\r\nMount the selected edition now and load its apps, system apps and capabilities so you can choose what to remove?",
                    "Apply changes", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes)
                {
                    await MountClickAsync();
                    if (_mounted) SelectStep(1);
                }
                return;
            }

            var confirm = new StringBuilder();
            confirm.AppendLine("Apply the following to install.wim" + (ed != null ? " [" + ed.Index + "] " + ed.Name : "") + "?");
            confirm.AppendLine();
            confirm.AppendLine("  • Remove provisioned apps : " + appsToRemove.Count);
            confirm.AppendLine("  • Remove system apps      : " + sysAppsToRemove.Count);
            if (cautionSysApps.Count > 0)
            {
                confirm.AppendLine("      WARNING: " + cautionSysApps.Count + " essential or uncatalogued system app(s) selected;");
                confirm.AppendLine("      removing them may break Windows setup or the shell:");
                confirm.AppendLine("      " + JoinNames(cautionSysApps.Select(x => x.FriendlyName), 5));
            }
            confirm.AppendLine("  • Remove capabilities     : " + capsToRemove.Count);
            confirm.AppendLine("  • Apply registry tweaks   : " + tweaksToApply.Count);
            confirm.AppendLine("  • Write autounattend.xml  : " + (unattend ? "yes" : "no"));
            confirm.AppendLine();
            confirm.AppendLine("Changes stay in the mounted image until you choose [Save & unmount (commit)].");
            if (MessageBox.Show(this, confirm.ToString(), "Apply changes", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            var cts = new CancellationTokenSource();
            _cts = cts;
            try
            {
                await RunBusyAsync("Applying changes...", async () =>
                {
                    var stamp = Stopwatch.StartNew();
                    if (!_mounted) await MountCoreAsync();

                    int appsOk = 0, appsFail = 0, sysOk = 0, sysFail = 0, capsOk = 0, capsFail = 0, tweaksOk = 0, tweaksErr = 0;
                    bool unattendWritten = false;
                    string unattendError = null;

                    foreach (var app in appsToRemove)
                    {
                        SetStatus("Removing app: " + app.AppDisplay + " ...");
                        Log("Removing provisioned app: " + app.AppDisplay + "  [" + app.PackageName + "]");
                        var res = await Task.Run(() => _dism.RemoveProvisionedApp(_ws.MountDir, app.PackageName, CancellationToken.None));
                        _unsavedChanges = true;
                        if (res.Success) { appsOk++; Log("  removed."); }
                        else { appsFail++; Log("  FAILED (exit " + res.ExitCode + "): " + Truncate(res.CombinedOutput, 500)); }
                    }

                    foreach (var sys in sysAppsToRemove)
                    {
                        SetStatus("Removing system app: " + sys.FriendlyName + " ...");
                        Log("Removing system app: " + sys.FriendlyName + "  [Windows\\SystemApps\\" + sys.FolderName + "]");
                        string sysError = await Task.Run(() => _dism.RemoveSystemApp(_ws.MountDir, sys.FolderName));
                        _unsavedChanges = true;
                        if (sysError == null) { sysOk++; Log("  removed."); }
                        else { sysFail++; Log("  FAILED: " + Truncate(sysError, 400)); }
                    }

                    foreach (var cap in capsToRemove)
                    {
                        SetStatus("Removing capability: " + cap.NameDisplay + " ...");
                        Log("Removing capability: " + cap.NameDisplay + "  [" + cap.Identity + "]");
                        var res = await Task.Run(() => _dism.RemoveCapability(_ws.MountDir, cap.Identity, CancellationToken.None));
                        _unsavedChanges = true;
                        if (res.Success) { capsOk++; Log("  removed."); }
                        else { capsFail++; Log("  FAILED (exit " + res.ExitCode + "): " + Truncate(res.CombinedOutput, 500)); }
                    }

                    if (tweaksToApply.Count > 0)
                    {
                        SetStatus("Applying registry tweaks...");
                        int build = _os != null ? _os.BuildNumber : 0;
                        var tr = await Task.Run(() => TweakEngine.Apply(_ws.MountDir, tweaksToApply, build, (Action<string>)Log));
                        tweaksOk = tr.TweaksApplied;
                        tweaksErr = tr.Errors.Count;
                        if (tr.TweaksSkipped > 0) Log(tr.TweaksSkipped + " selected tweak(s) do not apply to this Windows version and were skipped.");
                        if (tr.TweaksApplied > 0) _unsavedChanges = true;
                    }

                    if (unattend)
                    {
                        SetStatus("Writing autounattend.xml...");
                        try
                        {
                            var opts = BuildUnattendedOptionsFromUi(SelectedEdition);
                            UnattendedBuilder.Validate(opts);
                            string unattendPath = _ws.UnattendPath;
                            await Task.Run(() => UnattendedBuilder.Save(opts, unattendPath));
                            unattendWritten = true;
                            Log(string.Format("autounattend.xml written to {0}  ([{1}] {2}, account '{3}', {4}{5}).",
                                _ws.UnattendPath, opts.EditionIndex, opts.EditionName, opts.AccountName, opts.UefiGpt ? "UEFI GPT" : "BIOS MBR",
                                opts.BypassWin11Checks ? ", Win11 checks bypassed" : ""));
                        }
                        catch (Exception ex)
                        {
                            unattendError = ex.Message;
                            Log("ERROR writing autounattend.xml: " + ex.Message);
                        }
                    }

                    // Refresh lists so the grids show what is actually left in the image.
                    await RefreshSlimListsAsync(false);

                    Log(string.Format("Apply finished in {0}: apps removed {1}/{2}, system apps removed {3}/{4}, capabilities removed {5}/{6}, tweaks applied {7} (errors {8}), autounattend {9}.",
                        PathUtil.FormatDuration(stamp.Elapsed), appsOk, appsToRemove.Count, sysOk, sysAppsToRemove.Count, capsOk, capsToRemove.Count,
                        tweaksOk, tweaksErr, unattend ? (unattendWritten ? "written" : "FAILED") : "not requested"));
                    SetStatus("Changes applied — review the log, then Save & unmount (commit)");
                    UpdateApplyButtons();

                    bool anyProblem = appsFail > 0 || sysFail > 0 || capsFail > 0 || tweaksErr > 0 || unattendError != null;
                    string msg = string.Format(
                        "Applied to the mounted image:\r\n\r\n  Provisioned apps removed: {0} of {1}\r\n  System apps removed: {2} of {3}\r\n  Capabilities removed: {4} of {5}\r\n  Tweaks applied: {6} (errors: {7})\r\n  autounattend.xml: {8}\r\n\r\n" +
                        "{9}",
                        appsOk, appsToRemove.Count, sysOk, sysAppsToRemove.Count, capsOk, capsToRemove.Count, tweaksOk, tweaksErr,
                        unattend ? (unattendWritten ? "written" : "FAILED — " + unattendError) : "not requested",
                        anyProblem
                            ? "Some items failed — see the activity log for details.\r\nChanges are kept in the mounted image until you choose [Save & unmount (commit)]."
                            : "Changes are kept in the mounted image until you choose [Save & unmount (commit)].");
                    MessageBox.Show(this, msg, "Apply changes", MessageBoxButtons.OK, anyProblem ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                });
            }
            finally { _cts = null; }
        }

        // ================================================================== build ISO
        private async Task BuildIsoClickAsync()
        {
            if (_mounted)
            {
                MessageBox.Show(this, "The image is still mounted. Use [Save & unmount (commit)] or [Discard & unmount] first, then build the ISO.",
                    "Build ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!File.Exists(_ws.InstallWim))
            {
                MessageBox.Show(this, "sources\\install.wim was not found in the workspace. Extract media in step 1 first.",
                    "Build ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string osc = (_txtOscdimg.Text ?? "").Trim();
            if (osc.Length == 0 || !File.Exists(osc))
            {
                string found = IsoBuilder.FindOscdimg(_settings.OscdimgPath, AppEnvironment.ExeDirectory, AppEnvironment.RootDirectory);
                if (found != null) { osc = found; _txtOscdimg.Text = found; DetectOscdimg(false); }
            }
            if (osc.Length == 0 || !File.Exists(osc))
            {
                MessageBox.Show(this,
                    "oscdimg.exe was not found.\r\n\r\nOptions:\r\n  • Install the Windows ADK Deployment Tools\r\n  • Or place oscdimg.exe in the Bin folder next to the app\r\n  • Or click Browse... and select oscdimg.exe",
                    "Build ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string output = (_txtOutputIso.Text ?? "").Trim();
            if (output.Length == 0)
            {
                output = DefaultOutputPath();
                _txtOutputIso.Text = output;
            }
            if (File.Exists(output))
            {
                if (MessageBox.Show(this, "The output file already exists:\r\n" + output + "\r\n\r\nOverwrite it?", "Build ISO",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            _settings.OscdimgPath = osc;
            AppEnvironment.SaveSettings(_settings);
            string label = _state.ImageBuild >= 22000 ? "WIN11_ITK" : (_state.ImageBuild > 0 ? "WIN10_ITK" : "WIN_ITK");
            string oscPath = osc, outPath = output;

            await RunBusyAsync("Building ISO with oscdimg...", async () =>
            {
                string sha = null;
                var res = await Task.Run(() => IsoBuilder.Build(oscPath, _ws.IsoDir, outPath, label, (Action<string>)Log, CancellationToken.None, out sha));
                if (res.Success && File.Exists(outPath))
                {
                    SetStatus("ISO ready: " + outPath);
                    MessageBox.Show(this, "ISO created successfully:\r\n\r\n" + outPath + "\r\n\r\nSHA256:\r\n" + sha, "Build ISO", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    Log("ISO build failed: " + Truncate(res.CombinedOutput, 800));
                    throw new InvalidOperationException("oscdimg.exe failed (exit code " + res.ExitCode + ")." + Environment.NewLine + Environment.NewLine + Truncate(res.CombinedOutput.Trim(), 1200));
                }
            });
            UpdateApplyButtons();
            RefreshSummary();
        }

        // ================================================================== demo / screenshots
        private async Task RunScreenshotModeAsync()
        {
            _ws = new Workspace(Path.Combine(AppEnvironment.RootDirectory, "workspace"));
            LoadDemoData();
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4000, -4000);
            ShowInTaskbar = false;
            Application.DoEvents();
            Directory.CreateDirectory(_screenshotDir);
            string[] names = { "step1", "step2", "step3", "step4_unattended", "step5" };
            for (int i = 0; i < 4; i++)
            {
                SelectStep(i);
                Application.DoEvents();
                await Task.Delay(150);
                Application.DoEvents();
                if (i == 2) SelectConfigureTab(0);
                await SaveShotAsync(i == 3 ? names[4] : names[i]);
                if (i == 2)
                {
                    SelectConfigureTab(1);
                    await Task.Delay(120);
                    Application.DoEvents();
                    await SaveShotAsync(names[3]);
                    SelectConfigureTab(0);
                }
            }
        }

        private async Task SaveShotAsync(string name)
        {
            Application.DoEvents();
            await Task.Delay(120);
            Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                bmp.Save(Path.Combine(_screenshotDir, name + ".png"), ImageFormat.Png);
            }
        }

        private void LoadDemoData()
        {
            RefreshAdminBadge();
            _btnElevate.Visible = false;
            _lblAdmin.Text = "● Administrator";
            _lblAdmin.ForeColor = Color.FromArgb(126, 226, 168);
            PositionHeaderRight();
            _lblWorkspaceInfo.Text = "Workspace: " + _ws.Root;

            _txtIsoPath.Text = @"D:\ISOs\Win10_22H2_English_x64.iso";
            _lblIsoHash.Text = "SHA256: 6A3B0F1C6C1D2E3F4A5B6C7D8E9F0A1B2C3D4E5F60718293A4B5C6D7E8F90123";
            _lblIsoHash.ForeColor = Ui.Text;
            _editions = new List<WimEdition>
            {
                new WimEdition { Index = 1, Name = "Windows 10 Home", Description = "Windows 10 Home", SizeBytes = 15931228546 },
                new WimEdition { Index = 2, Name = "Windows 10 Home N", Description = "Windows 10 Home N", SizeBytes = 15495318421 },
                new WimEdition { Index = 3, Name = "Windows 10 Home Single Language", Description = "Windows 10 Home Single Language", SizeBytes = 15898741220 },
                new WimEdition { Index = 4, Name = "Windows 10 Pro", Description = "Windows 10 Pro", SizeBytes = 16024557812 },
                new WimEdition { Index = 5, Name = "Windows 10 Pro N", Description = "Windows 10 Pro N", SizeBytes = 15510987344 },
                new WimEdition { Index = 6, Name = "Windows 10 Pro Education", Description = "Windows 10 Pro Education", SizeBytes = 16098712345 },
                new WimEdition { Index = 7, Name = "Windows 10 Education", Description = "Windows 10 Education", SizeBytes = 16134567890 },
                new WimEdition { Index = 8, Name = "Windows 10 Pro for Workstations", Description = "Windows 10 Pro for Workstations", SizeBytes = 16234567890 },
                new WimEdition { Index = 9, Name = "Windows 10 Enterprise", Description = "Windows 10 Enterprise", SizeBytes = 16345678901 }
            };
            _state = new WorkspaceState { SourceKind = "ISO", SourcePath = _txtIsoPath.Text, SelectedIndex = 4, EditionName = "Windows 10 Pro" };
            PopulateEditions();

            _mounted = true;
            _os = new ImageOsInfo { ProductName = "Windows 10 Pro", DisplayVersion = "22H2", Build = "19045", BuildNumber = 19045, EditionId = "Professional" };

            _apps.Clear();
            string[] families =
            {
                "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.GetHelp", "Microsoft.Getstarted",
                "Microsoft.WindowsFeedbackHub", "Microsoft.MicrosoftOfficeHub", "Microsoft.MicrosoftSolitaireCollection",
                "Microsoft.People", "Microsoft.SkypeApp", "Microsoft.windowscommunicationsapps", "Microsoft.549981C3F5F10",
                "Microsoft.YourPhone", "Microsoft.ZuneMusic", "Microsoft.ZuneVideo", "Microsoft.XboxApp",
                "Microsoft.XboxGamingOverlay", "Microsoft.XboxIdentityProvider", "Microsoft.MixedReality.Portal",
                "Microsoft.Microsoft3DViewer", "Microsoft.OneConnect", "Microsoft.WindowsMaps", "Microsoft.WindowsCalculator",
                "Microsoft.Windows.Photos", "Microsoft.WindowsCamera", "Microsoft.WindowsNotepad", "Microsoft.Paint",
                "Microsoft.ScreenSketch", "Microsoft.WindowsStore", "Microsoft.DesktopAppInstaller",
                "Microsoft.VP9VideoExtensions", "Microsoft.HEVCVideoExtension", "Microsoft.WebpImageExtension"
            };
            foreach (var fam in families)
            {
                var info = AppCatalog.Match(fam);
                string ver = fam.Contains("Webp") || fam.Contains("VP9") || fam.Contains("HEVC") || fam.Contains("DesktopApp") ? "1.0.13051.0" : "4.0.0.0";
                _apps.Add(new ProvisionedApp
                {
                    FamilyName = fam,
                    DisplayName = fam,
                    Version = ver,
                    Architecture = "neutral",
                    PackageName = fam + "_" + ver + "_neutral_~_8wekyb3d8bbwe",
                    FriendlyName = info.FriendlyName,
                    Category = info.Category,
                    Recommended = info.Recommended,
                    Note = info.Note,
                    Selected = info.Recommended
                });
            }

            _caps.Clear();
            var demoCaps = new[]
            {
                new[] { "Browser.InternetExplorer~~~~0.0.11.0", "Installed" },
                new[] { "DirectPlay~~~~0.0.1.0", "Installed" },
                new[] { "Hello.Face.18967~~~~0.0.1.0", "Installed" },
                new[] { "Language.Fonts.Hebr~~~und-HEB~0.0.1.0", "Installed" },
                new[] { "Language.OCR~~~en-US~0.0.1.0", "Installed" },
                new[] { "MathRecognizer~~~~0.0.1.0", "Installed" },
                new[] { "Microsoft.Windows.Notepad~~~~0.0.1.0", "NotPresent" },
                new[] { "NetFx3~~~~0.0.1.0", "NotPresent" },
                new[] { "OpenSSH.Client~~~~0.0.1.0", "Installed" },
                new[] { "QuickAssist~~~~0.0.1.0", "Installed" },
                new[] { "StepsRecorder~~~~0.0.1.0", "Installed" },
                new[] { "WordPad~~~~0.0.1.0", "Installed" },
                new[] { "XPS.Viewer~~~~0.0.1.0", "Installed" }
            };
            foreach (var pair in demoCaps)
            {
                var info = CapabilityCatalog.Match(pair[0]);
                _caps.Add(new CapabilityItem
                {
                    Identity = pair[0], State = pair[1], FriendlyName = info.FriendlyName, Description = info.Description,
                    Recommended = info.Recommended, Selected = info.Recommended && pair[1] == "Installed"
                });
            }

            foreach (var row in _tweaks) row.Selected = row.Definition.Recommended;

            _chkUnattend.Checked = true;
            _chkBypassWin11.Checked = false;
            _txtProductKey.Text = "";
            UpdateUnattendEnabledState();
            _txtOscdimg.Text = Path.Combine(AppEnvironment.RootDirectory, "Bin", "oscdimg.exe");
            _lblOscStatus.Text = "Found: " + _txtOscdimg.Text;
            _lblOscStatus.ForeColor = Ui.Success;
            _txtOutputIso.Text = Path.Combine(_ws.OutputDir, "Win10_22H2_English_x64_ITK.iso");

            _systemApps = new List<SystemAppItem>();
            string[] demoSystemFolders =
            {
                "Microsoft.MicrosoftEdge_8wekyb3d8bbwe", "Microsoft.MicrosoftEdgeDevToolsClient_8wekyb3d8bbwe",
                "Microsoft.XboxGameCallableUI_cw5n1h2txyewy", "Microsoft.Windows.PeopleExperienceHost_cw5n1h2txyewy",
                "ParentalControls_cw5n1h2txyewy", "Microsoft.Windows.CallingShellApp_cw5n1h2txyewy",
                "MicrosoftWindows.UndockedDevKit_cw5n1h2txyewy", "Microsoft.Windows.AssignedAccessLockApp_cw5n1h2txyewy",
                "Microsoft.Windows.SecHealthUI_cw5n1h2txyewy", "NcsiUwpApp_8wekyb3d8bbwe",
                "Microsoft.LockApp_cw5n1h2txyewy", "Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy",
                "ShellExperienceHost_cw5n1h2txyewy", "Microsoft.Windows.CloudExperienceHost_cw5n1h2txyewy",
                "Microsoft.Windows.ContentDeliveryManager_cw5n1h2txyewy", "Windows.CBSPreview_cw5n1h2txyewy",
                "MicrosoftWindows.Client.CBS_cw5n1h2txyewy"
            };
            foreach (var folder in demoSystemFolders)
            {
                var info = SystemAppCatalog.Match(folder);
                _systemApps.Add(new SystemAppItem
                {
                    FolderName = folder, FriendlyName = info.FriendlyName, Description = info.Description,
                    Essential = info.Essential, Uncatalogued = info.Uncatalogued, Recommended = info.Recommended,
                    Selected = info.Recommended
                });
            }
            _systemApps = _systemApps.OrderBy(x => x.Recommended ? 0 : (x.Caution ? 2 : 1)).ThenBy(x => x.FriendlyName, StringComparer.OrdinalIgnoreCase).ToList();

            _apps = _apps.OrderBy(a => a.FamilyName, StringComparer.OrdinalIgnoreCase).ToList();
            _caps = _caps.OrderBy(c => c.Identity, StringComparer.OrdinalIgnoreCase).ToList();
            BindSlimLists();
            UpdateMountedUi();
            UpdateSourceUi();
            _btnMount.Enabled = true;
            _btnApply.Enabled = true;
            _btnBuildIso.Enabled = true;
            _btnOpenOutput.Enabled = true;
            UpdateSelectionCounts();
            _unsavedChanges = false;
            RefreshSummary();
            SetStatus("Ready");
            Log("Demo preview loaded (no real image is mounted).");
            Log("Detected Windows 10 Pro 22H2 (build 19045) — Professional.");
            Log("Loaded 32 provisioned app(s), 17 system app(s) and 13 capabilit(y/ies) from the mounted image.");
        }
    }
}
