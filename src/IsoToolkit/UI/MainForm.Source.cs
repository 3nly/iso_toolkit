using System;
using System.Drawing;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    public sealed partial class MainForm
    {
        // Source step controls
        private TextBox _txtIsoPath, _txtFolderPath;
        private Button _btnBrowseIso, _btnBrowseFolder, _btnExtractIso, _btnCopyFolder;
        private Label _lblIsoHash;
        private ListView _lvEditions;
        private Button _btnMount, _btnCommit, _btnDiscard, _btnRefreshInfo, _btnConvertEsd;
        private Label _lblMountStatus, _lblOsInfo, _lblEsdNote;

        private static Control RightCell(Control c, int width, int leftGap = 8)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Right,
                Width = width + leftGap,
                Padding = new Padding(leftGap, 2, 0, 2),
                BackColor = Color.Transparent
            };
            c.Dock = DockStyle.Fill;
            cell.Controls.Add(c);
            return cell;
        }

        /// <summary>Toolbar cell for a left-aligned button: keeps a gap to the next button and to the grid below.</summary>
        private static Control ToolbarLeftCell(Control c, int width, int rightGap = 6)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Left,
                Width = width + rightGap,
                Padding = new Padding(0, 4, rightGap, 6),
                BackColor = Color.Transparent
            };
            c.Dock = DockStyle.Fill;
            cell.Controls.Add(c);
            return cell;
        }

        /// <summary>Toolbar cell for a right-aligned button (same vertical padding as the left cells).</summary>
        private static Control ToolbarRightCell(Control c, int width)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Right,
                Width = width,
                Padding = new Padding(0, 4, 0, 6),
                BackColor = Color.Transparent
            };
            c.Dock = DockStyle.Fill;
            cell.Controls.Add(c);
            return cell;
        }

        private static Panel TopCell(Control c, int height, int bottomGap = 4)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Top,
                Height = height + bottomGap,
                Padding = new Padding(0, 0, 0, bottomGap),
                BackColor = Color.Transparent
            };
            c.Dock = DockStyle.Fill;
            cell.Controls.Add(c);
            return cell;
        }

        private static Panel MakeRow(Control fillControl, string labelText, int labelWidth, params Control[] rightButtons)
        {
            var row = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(0, 2, 0, 2), BackColor = Color.White };
            fillControl.Dock = DockStyle.Fill;
            row.Controls.Add(fillControl);
            if (labelText != null)
            {
                var lbl = Ui.Label(labelText, Ui.Base, Ui.Text);
                lbl.Dock = DockStyle.Left;
                lbl.Width = labelWidth;
                lbl.TextAlign = ContentAlignment.MiddleLeft;
                row.Controls.Add(lbl);
            }
            if (rightButtons != null)
            {
                foreach (var b in rightButtons) row.Controls.Add(b);
            }
            return row;
        }

        private void BuildSourceStep()
        {
            // ---------------- Media source card
            var mediaCard = new CardPanel("Media source");
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            _txtIsoPath = Ui.TextBox();
            _txtIsoPath.Dock = DockStyle.Fill;
            _btnBrowseIso = Ui.Button("Browse...", false, 92, 28);
            _btnBrowseIso.Click += (s, e) => BrowseIso();
            _btnExtractIso = Ui.Button("Extract ISO to workspace", true, 190, 28);
            _btnExtractIso.Click += async (s, e) => await ExtractIsoClickAsync();

            _txtFolderPath = Ui.TextBox();
            _txtFolderPath.Dock = DockStyle.Fill;
            _btnBrowseFolder = Ui.Button("Browse...", false, 92, 28);
            _btnBrowseFolder.Click += (s, e) => BrowseFolder();
            _btnCopyFolder = Ui.Button("Copy folder to workspace", false, 190, 28);
            _btnCopyFolder.Click += async (s, e) => await CopyFolderClickAsync();

            var rowIso = MakeRow(_txtIsoPath, "ISO file", 84, RightCell(_btnBrowseIso, 92), RightCell(_btnExtractIso, 190));
            var rowFolder = MakeRow(_txtFolderPath, "or folder", 84, RightCell(_btnBrowseFolder, 92), RightCell(_btnCopyFolder, 190));

            _lblIsoHash = Ui.Label("SHA256: (browse to an ISO to compute and verify its hash)", Ui.Small, Ui.Muted);
            _lblIsoHash.AutoSize = false;
            _lblIsoHash.Dock = DockStyle.Top;
            _lblIsoHash.Height = 20;
            _lblIsoHash.Padding = new Padding(84, 0, 0, 0);
            _lblIsoHash.Font = Ui.Small;
            _lblIsoHash.ForeColor = Ui.Text;

            // Dock=Top children are laid out in reverse add order: add bottom-most first.
            host.Controls.Add(_lblIsoHash);
            host.Controls.Add(rowFolder);
            host.Controls.Add(rowIso);
            mediaCard.Controls.Add(host);
            var mediaSlot = new Panel { Dock = DockStyle.Top, Height = 152, Padding = new Padding(0, 0, 0, 10), BackColor = Ui.Bg };
            mediaCard.Dock = DockStyle.Fill;
            mediaSlot.Controls.Add(mediaCard);

            // ---------------- Editions card
            var editionsCard = new CardPanel("Windows editions in the image");
            var edHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            _lvEditions = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Ui.Base,
                BackColor = Color.White,
                ForeColor = Ui.Text
            };
            _lvEditions.Columns.Add("Index", 56);
            _lvEditions.Columns.Add("Edition name", 290);
            _lvEditions.Columns.Add("Description", 300);
            _lvEditions.Columns.Add("Size", 90);
            _lvEditions.SelectedIndexChanged += (s, e) => OnEditionSelectionChanged();

            var side = new Panel { Dock = DockStyle.Right, Width = 292, Padding = new Padding(14, 0, 0, 0), BackColor = Color.White };

            _lblMountStatus = Ui.Label("Status: no edition mounted.", Ui.SmallBold, Ui.Muted);
            _lblMountStatus.AutoSize = false;
            _lblMountStatus.Height = 34;
            _lblOsInfo = Ui.Label("", Ui.Small, Ui.Text);
            _lblOsInfo.AutoSize = false;
            _lblOsInfo.Height = 44;

            _btnMount = Ui.Button("Mount selected edition", true, 260, 30);
            _btnMount.Click += async (s, e) => await MountClickAsync();
            _btnCommit = Ui.Button("Save changes & unmount (commit)", false, 260, 30);
            _btnCommit.Click += async (s, e) => await CommitClickAsync();
            _btnDiscard = Ui.Button("Discard changes & unmount", false, 260, 30);
            _btnDiscard.Click += async (s, e) => await DiscardClickAsync();
            _btnRefreshInfo = Ui.Button("Reload apps & capabilities", false, 260, 30);
            _btnRefreshInfo.Click += async (s, e) => await RefreshListsClickAsync();

            _lblEsdNote = Ui.Label("", Ui.Small, Ui.Warning);
            _lblEsdNote.AutoSize = false;
            _lblEsdNote.Height = 52;
            _btnConvertEsd = Ui.Button("Convert ESD to WIM (experimental)", false, 0, 30);
            _btnConvertEsd.Click += async (s, e) => await ConvertEsdClickAsync();

            // Add bottom-most first (reverse of visual top-to-bottom order).
            side.Controls.Add(TopCell(_btnConvertEsd, 30));
            side.Controls.Add(TopCell(_lblEsdNote, 52));
            side.Controls.Add(TopCell(_btnRefreshInfo, 30));
            side.Controls.Add(TopCell(_btnDiscard, 30));
            side.Controls.Add(TopCell(_btnCommit, 30));
            side.Controls.Add(TopCell(_btnMount, 30));
            side.Controls.Add(TopCell(_lblOsInfo, 44));
            side.Controls.Add(TopCell(_lblMountStatus, 34));

            edHost.Controls.Add(_lvEditions);
            edHost.Controls.Add(side);
            editionsCard.Dock = DockStyle.Fill;
            editionsCard.Controls.Add(edHost);

            // Fill card added first so the fixed-height top card docks above it.
            _stepPanels[0].Controls.Add(editionsCard);
            _stepPanels[0].Controls.Add(mediaSlot);
        }

        private void BrowseIso()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Select Windows ISO image";
                dlg.Filter = "ISO images (*.iso)|*.iso|All files (*.*)|*.*";
                dlg.CheckFileExists = true;
                if (!string.IsNullOrWhiteSpace(_txtIsoPath.Text) && System.IO.File.Exists(_txtIsoPath.Text))
                    dlg.InitialDirectory = System.IO.Path.GetDirectoryName(_txtIsoPath.Text);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _txtIsoPath.Text = dlg.FileName;
                    _settings.LastSourcePath = dlg.FileName;
                    AppEnvironment.SaveSettings(_settings);
                    var ignored = UpdateIsoHashAsync(dlg.FileName);
                }
            }
        }

        private void BrowseFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select an extracted Windows installation media folder (the folder that contains sources\\install.wim)";
                dlg.ShowNewFolderButton = false;
                if (dlg.ShowDialog(this) == DialogResult.OK) _txtFolderPath.Text = dlg.SelectedPath;
            }
        }
    }
}
