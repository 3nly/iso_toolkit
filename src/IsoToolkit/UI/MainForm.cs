using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    public sealed partial class MainForm : Form
    {
        // ------------------------------------------------------------------ state
        private readonly string _screenshotDir;
        private readonly string _selfTestOut;
        private AppSettings _settings;
        private Workspace _ws;
        private WorkspaceState _state;
        private ImageService _dism;
        private List<WimEdition> _editions = new List<WimEdition>();
        private List<ProvisionedApp> _apps = new List<ProvisionedApp>();
        private List<CapabilityItem> _caps = new List<CapabilityItem>();
        private List<TweakRow> _tweaks = new List<TweakRow>();
        private bool _mounted;
        private ImageOsInfo _os;
        private bool _busy;
        private bool _unsavedChanges;
        private CancellationTokenSource _cts;
        private bool _demoMode;
        private int _step;

        private readonly object _logLock = new object();
        private StreamWriter _logWriter;
        private string _logPath;

        // ------------------------------------------------------------------ shell controls
        private Panel _header;
        private Label _lblTitle, _lblSubtitle, _lblAdmin;
        private Button _btnElevate;
        private Panel _navBar;
        private Button[] _navButtons;
        private Label _lblWorkspaceInfo;
        private Panel _content;
        private Panel[] _stepPanels;
        private Panel _logPanel;
        private TextBox _txtLog;
        private Button _btnLogToggle;
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _statusLabel;
        private ToolStripProgressBar _progressBar;

        private static readonly string[] StepTitles = { "1.  Source", "2.  Slim", "3.  Configure", "4.  Apply & Build" };

        public MainForm(string screenshotDir = null, string selfTestOut = null)
        {
            _screenshotDir = screenshotDir;
            _selfTestOut = selfTestOut;
            _demoMode = !string.IsNullOrEmpty(screenshotDir);

            _settings = AppEnvironment.LoadSettings();
            _ws = new Workspace(_settings.WorkspacePath);
            _state = new WorkspaceState();
            _dism = new ImageService(Log);

            Text = "ISO Toolkit";
            Font = Ui.Base;
            BackColor = Ui.Bg;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(1180, 760);
            MinimumSize = new Size(1000, 660);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;
            Icon = SystemIcons.Application;

            BuildShell();
            BuildSourceStep();
            BuildSlimStep();
            BuildConfigureStep();
            BuildApplyStep();
            SelectStep(0);
            UpdateSelectionCounts();
        }

        // ------------------------------------------------------------------ shell
        private void BuildShell()
        {
            _content = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            _stepPanels = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                _stepPanels[i] = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Ui.Bg,
                    Padding = new Padding(14, 10, 14, 10),
                    Visible = false
                };
                _content.Controls.Add(_stepPanels[i]);
            }

            _logPanel = BuildLogPanel();
            _statusStrip = new StatusStrip { BackColor = Color.White, SizingGrip = true, Padding = new Padding(8, 0, 8, 0), AutoSize = false, Height = 24 };
            _statusLabel = new ToolStripStatusLabel("Ready") { Spring = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Ui.Muted };
            _progressBar = new ToolStripProgressBar { Size = new Size(220, 16), Visible = false, Style = ProgressBarStyle.Marquee };
            _statusStrip.Items.Add(_statusLabel);
            _statusStrip.Items.Add(_progressBar);

            _header = BuildHeader();
            _navBar = BuildNavBar();

            // Docking order: last added docks first (outermost), so Fill goes first,
            // then bottom strips, then navbar, and header last (topmost).
            Controls.Add(_content);
            Controls.Add(_logPanel);
            Controls.Add(_statusStrip);
            Controls.Add(_navBar);
            Controls.Add(_header);

            FormClosing += OnFormClosingShown;
        }

        private Panel BuildHeader()
        {
            var h = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Ui.HeaderBg };
            _lblTitle = Ui.Label("ISO Toolkit", Ui.H1, Color.White);
            _lblTitle.Location = new Point(18, 6);
            _lblSubtitle = Ui.Label("Slim and configure Windows 10 / 11 installation media", Ui.Small, Ui.HeaderSub);
            _lblSubtitle.Location = new Point(21, 36);
            _lblAdmin = Ui.Label("", Ui.SmallBold, Color.FromArgb(255, 196, 110));
            _lblAdmin.BackColor = Color.Transparent;
            _btnElevate = Ui.Button("Restart as Administrator", true, 186, 30);
            _btnElevate.Click += (s, e) =>
            {
                if (AppEnvironment.RestartElevated()) Close();
            };
            h.Controls.Add(_lblTitle);
            h.Controls.Add(_lblSubtitle);
            h.Controls.Add(_lblAdmin);
            h.Controls.Add(_btnElevate);
            h.Layout += (s, e) => PositionHeaderRight();
            return h;
        }

        /// <summary>Keeps the Administrator badge / elevation button flush with the header's right edge.</summary>
        private void PositionHeaderRight()
        {
            if (_header == null || _btnElevate == null || _lblAdmin == null) return;
            int right = _header.ClientSize.Width - 16;
            _btnElevate.Location = new Point(right - _btnElevate.Width, 15);
            int adminWidth = TextRenderer.MeasureText(_lblAdmin.Text, _lblAdmin.Font).Width;
            _lblAdmin.Location = new Point(_btnElevate.Visible ? _btnElevate.Left - adminWidth - 14 : right - adminWidth, 22);
        }

        private Panel BuildNavBar()
        {
            var nav = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Ui.NavBg };
            nav.Paint += (s, e) =>
            {
                using (var pen = new Pen(Ui.Border))
                    e.Graphics.DrawLine(pen, 0, nav.Height - 1, nav.Width, nav.Height - 1);
            };
            _navButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = new UiButton
                {
                    Text = StepTitles[i],
                    Font = Ui.Base,
                    Height = 34,
                    Width = 152,
                    Location = new Point(12 + i * 158, 7),
                    Cursor = Cursors.Hand,
                    UseVisualStyleBackColor = false,
                    UseMnemonic = false,
                    TabStop = false,
                    BackColor = Color.White,
                    ForeColor = Ui.Text
                };
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = Ui.NavBorderIdle;
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 240, 252);
                b.Click += (s, e) => SelectStep(idx);
                _navButtons[i] = b;
                nav.Controls.Add(b);
            }
            _lblWorkspaceInfo = Ui.Label("", Ui.Small, Ui.Muted);
            _lblWorkspaceInfo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            nav.Controls.Add(_lblWorkspaceInfo);
            nav.Layout += (s, e) =>
            {
                _lblWorkspaceInfo.Location = new Point(nav.ClientSize.Width - _lblWorkspaceInfo.Width - 16, 17);
            };
            return nav;
        }

        private Panel BuildLogPanel()
        {
            var panel = new Panel { Dock = DockStyle.Bottom, Height = 140, BackColor = Ui.LogBg };
            var head = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Color.FromArgb(31, 41, 55) };
            var title = Ui.Label("Activity log", Ui.SmallBold, Color.FromArgb(203, 213, 225));
            title.Location = new Point(10, 5);
            head.Controls.Add(title);

            _btnLogToggle = MakeLogHeadButton("Hide log", 70);
            var btnFolder = MakeLogHeadButton("Open log folder", 110);
            var btnClear = MakeLogHeadButton("Clear", 50);
            _btnLogToggle.Click += (s, e) =>
            {
                panel.Height = panel.Height > 40 ? 26 : 140;
                _txtLog.Visible = panel.Height > 40;
                _btnLogToggle.Text = panel.Height > 40 ? "Hide log" : "Show log";
            };
            btnFolder.Click += (s, e) => AppEnvironment.OpenFolder(_ws.LogsDir);
            btnClear.Click += (s, e) => { _txtLog.Clear(); };
            head.Controls.Add(_btnLogToggle);
            head.Controls.Add(btnFolder);
            head.Controls.Add(btnClear);
            head.Layout += (s, e) =>
            {
                _btnLogToggle.Location = new Point(head.ClientSize.Width - _btnLogToggle.Width - 8, 3);
                btnFolder.Location = new Point(_btnLogToggle.Left - btnFolder.Width - 2, 3);
                btnClear.Location = new Point(btnFolder.Left - btnClear.Width - 2, 3);
            };

            _txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Ui.LogBg,
                ForeColor = Ui.LogFg,
                Font = Ui.Mono,
                BorderStyle = BorderStyle.None,
                WordWrap = false,
                TabStop = false
            };
            panel.Controls.Add(_txtLog);
            panel.Controls.Add(head);
            return panel;
        }

        private static Button MakeLogHeadButton(string text, int width)
        {
            var b = new Button
            {
                Text = text,
                Width = width,
                Height = 20,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(45, 55, 72),
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = Ui.Small,
                Cursor = Cursors.Hand,
                TabStop = false,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(64, 78, 100);
            return b;
        }

        // ------------------------------------------------------------------ navigation
        private void SelectStep(int step)
        {
            _step = step;
            for (int i = 0; i < _stepPanels.Length; i++)
                _stepPanels[i].Visible = (i == step);
            for (int i = 0; i < _navButtons.Length; i++)
            {
                bool active = i == step;
                var b = _navButtons[i];
                b.BackColor = active ? Ui.Accent : Color.White;
                b.ForeColor = active ? Color.White : Ui.Text;
                b.Font = active ? Ui.Bold : Ui.Base;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = active ? Ui.AccentBorder : Ui.NavBorderIdle;
                b.FlatAppearance.MouseOverBackColor = active ? Ui.AccentHover : Color.FromArgb(232, 240, 252);
            }
            RefreshSummary();
        }

        private void RefreshAdminBadge()
        {
            bool admin = AppEnvironment.IsAdministrator;
            _lblAdmin.Text = admin ? "● Administrator" : "● Not elevated — some actions need admin rights";
            _lblAdmin.ForeColor = admin ? Color.FromArgb(126, 226, 168) : Color.FromArgb(255, 196, 110);
            _btnElevate.Visible = !admin;
            PositionHeaderRight();
        }

        // ------------------------------------------------------------------ logging / status
        public void Log(string message)
        {
            if (message == null) return;
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(Log), message); } catch { }
                return;
            }
            lock (_logLock)
            {
                if (_txtLog.TextLength > 400000) _txtLog.Text = _txtLog.Text.Substring(_txtLog.TextLength - 200000);
                _txtLog.AppendText(line + Environment.NewLine);
                try { if (_logWriter != null) _logWriter.WriteLine(line); } catch { }
            }
        }

        private void OpenLogFile()
        {
            try
            {
                Directory.CreateDirectory(_ws.LogsDir);
                _logPath = Path.Combine(_ws.LogsDir, "itk_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log");
                _logWriter = new StreamWriter(_logPath, true, new UTF8Encoding(false)) { AutoFlush = true };
            }
            catch { _logWriter = null; }
        }

        private void SetStatus(string text)
        {
            if (InvokeRequired) { try { BeginInvoke(new Action<string>(SetStatus), text); } catch { } return; }
            _statusLabel.Text = text ?? "Ready";
        }

        private void SetProgress(bool visible, ProgressBarStyle style, int value = 0)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<bool, ProgressBarStyle, int>(SetProgress), visible, style, value); } catch { }
                return;
            }
            _progressBar.Visible = visible;
            _progressBar.Style = style;
            if (style == ProgressBarStyle.Continuous)
            {
                _progressBar.Minimum = 0; _progressBar.Maximum = 100;
                _progressBar.Value = Math.Max(0, Math.Min(100, value));
            }
        }

        /// <summary>Runs an async operation with the step content disabled and a marquee progress bar.</summary>
        private async Task RunBusyAsync(string status, Func<Task> work)
        {
            if (_busy) return;
            _busy = true;
            _content.Enabled = false;
            _navBar.Enabled = false;
            Cursor = Cursors.AppStarting;
            SetStatus(status);
            SetProgress(true, ProgressBarStyle.Marquee);
            try
            {
                await work();
            }
            catch (OperationCanceledException)
            {
                Log("Operation canceled by user.");
                SetStatus("Canceled");
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
                SetStatus("Error");
                MessageBox.Show(this, ex.Message, "ISO Toolkit", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                _content.Enabled = true;
                _navBar.Enabled = true;
                Cursor = Cursors.Default;
                SetProgress(false, ProgressBarStyle.Marquee);
                RefreshSummary();
            }
        }

        // ------------------------------------------------------------------ closing
        private void OnFormClosingShown(object sender, FormClosingEventArgs e)
        {
            if (_demoMode) return;
            if (_busy)
            {
                if (MessageBox.Show(this, "An operation is still running. Cancel it and exit?", "ISO Toolkit",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                try { if (_cts != null) _cts.Cancel(); } catch { }
            }
            if (_mounted && _ws.LooksMounted)
            {
                var r = MessageBox.Show(this,
                    "The image is still mounted.\r\n\r\nYes  = save changes (commit) and unmount\r\nNo   = discard changes and unmount\r\nCancel = stay in the application",
                    "ISO Toolkit", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                Cursor = Cursors.WaitCursor;
                var res = _dism.Unmount(_ws.MountDir, r == DialogResult.Yes, CancellationToken.None);
                Cursor = Cursors.Default;
                if (!res.Success)
                {
                    MessageBox.Show(this, "Unmounting failed, so the window stays open:\r\n\r\n" + res.CombinedOutput.Trim(),
                        "ISO Toolkit", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    e.Cancel = true;
                    return;
                }
                _mounted = false;
                _state.IsMounted = false;
                _ws.SaveState(_state);
            }
            try { if (_logWriter != null) { _logWriter.Flush(); _logWriter.Dispose(); } } catch { }
        }
    }
}
