using System;
using System.Drawing;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    public sealed partial class MainForm
    {
        // Apply & Build step controls
        private TextBox _txtSummary;
        private Button _btnRefreshSummary, _btnApply, _btnCommitApply, _btnDiscardApply;
        private TextBox _txtOscdimg, _txtOutputIso;
        private Button _btnBrowseOscdimg, _btnDetectOscdimg, _btnBrowseOutput, _btnBuildIso, _btnOpenOutput;
        private Label _lblOscStatus, _lblOutputInfo;

        private void BuildApplyStep()
        {
            // ---------------- pending changes card
            var summaryCard = new CardPanel("Pending changes");
            var summaryHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            _txtSummary = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(249, 250, 252),
                ForeColor = Ui.Text,
                Font = Ui.Base,
                WordWrap = false
            };

            var applyBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding(0, 8, 0, 0)
            };
            _btnApply = Ui.Button("Apply changes to mounted image", true, 0, 32);
            _btnApply.Margin = new Padding(0, 0, 8, 0);
            _btnCommitApply = Ui.Button("Save & unmount (commit)", false, 0, 32);
            _btnCommitApply.Margin = new Padding(0, 0, 8, 0);
            _btnDiscardApply = Ui.Button("Discard & unmount", false, 0, 32);
            _btnDiscardApply.Margin = new Padding(0, 0, 8, 0);
            _btnRefreshSummary = Ui.Button("Refresh summary", false, 0, 32);
            _btnApply.Click += async (s, e) => await ApplyChangesClickAsync();
            _btnCommitApply.Click += async (s, e) => await CommitClickAsync();
            _btnDiscardApply.Click += async (s, e) => await DiscardClickAsync();
            _btnRefreshSummary.Click += (s, e) => RefreshSummary();
            applyBar.Controls.Add(_btnApply);
            applyBar.Controls.Add(_btnCommitApply);
            applyBar.Controls.Add(_btnDiscardApply);
            applyBar.Controls.Add(_btnRefreshSummary);

            summaryHost.Controls.Add(_txtSummary);
            summaryHost.Controls.Add(applyBar);
            summaryCard.Controls.Add(summaryHost);
            var summarySlot = new Panel { Dock = DockStyle.Top, Height = 244, Padding = new Padding(0, 0, 0, 10), BackColor = Ui.Bg };
            summaryCard.Dock = DockStyle.Fill;
            summarySlot.Controls.Add(summaryCard);

            // ---------------- build ISO card
            var buildCard = new CardPanel("Build bootable ISO");
            var buildHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            _txtOscdimg = Ui.TextBox();
            _btnBrowseOscdimg = Ui.Button("Browse...", false, 92, 28);
            _btnBrowseOscdimg.Click += (s, e) => BrowseOscdimg();
            _btnDetectOscdimg = Ui.Button("Auto-detect", false, 100, 28);
            _btnDetectOscdimg.Click += (s, e) => { DetectOscdimg(true); RefreshSummary(); };
            var rowOsc = MakeRow(_txtOscdimg, "oscdimg.exe", 96, RightCell(_btnBrowseOscdimg, 92), RightCell(_btnDetectOscdimg, 100));

            _lblOscStatus = Ui.Label("", Ui.Small, Ui.Muted);
            _lblOscStatus.AutoSize = false;
            var oscStatusSlot = new Panel { Dock = DockStyle.Top, Height = 22, BackColor = Color.White, Padding = new Padding(100, 0, 0, 0) };
            _lblOscStatus.Dock = DockStyle.Fill;
            _lblOscStatus.TextAlign = ContentAlignment.MiddleLeft;
            oscStatusSlot.Controls.Add(_lblOscStatus);

            _txtOutputIso = Ui.TextBox();
            _btnBrowseOutput = Ui.Button("Browse...", false, 92, 28);
            _btnBrowseOutput.Click += (s, e) => BrowseOutputIso();
            var rowOut = MakeRow(_txtOutputIso, "Output ISO", 96, RightCell(_btnBrowseOutput, 92));

            _lblOutputInfo = Ui.Label("", Ui.Small, Ui.Muted);
            _lblOutputInfo.AutoSize = false;
            var outInfoSlot = new Panel { Dock = DockStyle.Top, Height = 22, BackColor = Color.White, Padding = new Padding(100, 0, 0, 0) };
            _lblOutputInfo.Dock = DockStyle.Fill;
            _lblOutputInfo.TextAlign = ContentAlignment.MiddleLeft;
            outInfoSlot.Controls.Add(_lblOutputInfo);

            var buildBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding(0, 6, 0, 0)
            };
            _btnBuildIso = Ui.Button("Build bootable ISO", true, 190, 32);
            _btnBuildIso.Margin = new Padding(0, 0, 0, 0);
            _btnOpenOutput = Ui.Button("Open output folder", false, 156, 32);
            _btnOpenOutput.Margin = new Padding(0, 0, 8, 0);
            _btnBuildIso.Click += async (s, e) => await BuildIsoClickAsync();
            _btnOpenOutput.Click += (s, e) => AppEnvironment.OpenFolder(_ws.OutputDir);
            buildBar.Controls.Add(_btnBuildIso);
            buildBar.Controls.Add(_btnOpenOutput);

            // Add bottom-most first so Dock=Top stacking works top-down.
            buildHost.Controls.Add(buildBar);
            buildHost.Controls.Add(outInfoSlot);
            buildHost.Controls.Add(rowOut);
            buildHost.Controls.Add(oscStatusSlot);
            buildHost.Controls.Add(rowOsc);
            buildCard.Controls.Add(buildHost);

            // Fill card added first, top slot added last so it docks above.
            buildCard.Dock = DockStyle.Fill;
            _stepPanels[3].Controls.Add(buildCard);
            _stepPanels[3].Controls.Add(summarySlot);
        }

        private void BrowseOscdimg()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Select oscdimg.exe (from Windows ADK Deployment Tools)";
                dlg.Filter = "oscdimg.exe|oscdimg.exe|Executable files (*.exe)|*.exe";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _txtOscdimg.Text = dlg.FileName;
                    _settings.OscdimgPath = dlg.FileName;
                    AppEnvironment.SaveSettings(_settings);
                    DetectOscdimg(false);
                    RefreshSummary();
                }
            }
        }

        private void BrowseOutputIso()
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Where should the customized ISO be written?";
                dlg.Filter = "ISO image (*.iso)|*.iso";
                dlg.InitialDirectory = _ws.OutputDir;
                dlg.FileName = string.IsNullOrWhiteSpace(_txtOutputIso.Text) ? "Windows_Custom.iso" : System.IO.Path.GetFileName(_txtOutputIso.Text);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _txtOutputIso.Text = dlg.FileName;
                    RefreshSummary();
                }
            }
        }
    }
}
