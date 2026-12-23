using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    /// <summary>Grid row wrapper for an image registry tweak.</summary>
    public sealed class TweakRow
    {
        public bool Selected { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string AppliesTo { get; set; }
        public string Description { get; set; }
        public TweakDefinition Definition { get; set; }
    }

    public sealed partial class MainForm
    {
        // ----- Configure sub-tabs
        private Panel[] _cfgTabPanels;
        private Button[] _cfgTabButtons;

        // ----- "Registry tweaks" page
        private DataGridView _dgvTweaks;
        private Button _btnTweaksToggle;
        private Label _lblTweaksCount;

        // ----- "Unattended setup" page
        private CheckBox _chkUnattend, _chkBypassWin11, _chkDisable8dot3;
        private Label _lblUnattendEdition, _lblUnattendHint;
        private ComboBox _cboLang, _cboSystemLocale, _cboUserLocale, _cboTimeZone, _cboDiskLayout;
        private TextBox _txtInputLocale, _txtComputerName, _txtAccount, _txtPassword, _txtProductKey;
        private string _lastUiLanguage = "en-US";
        private bool _syncingUnattend;

        // ================================================================== shell
        private void BuildConfigureStep()
        {
            _cfgTabPanels = new Panel[2];
            for (int i = 0; i < 2; i++)
                _cfgTabPanels[i] = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, Visible = false };

            var host = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            host.Controls.Add(_cfgTabPanels[0]);
            host.Controls.Add(_cfgTabPanels[1]);

            BuildTweaksPage(_cfgTabPanels[0]);
            BuildUnattendedPage(_cfgTabPanels[1]);

            // sub-tab strip (same pill style as the main navigation, smaller)
            var strip = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            string[] titles = { "Registry tweaks", "Unattended setup  (autounattend.xml)" };
            _cfgTabButtons = new Button[2];
            int x = 0;
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var b = new UiButton
                {
                    Text = titles[i],
                    Font = Ui.Base,
                    Height = 32,
                    Width = TextRenderer.MeasureText(titles[i], Ui.Base).Width + 34,
                    Location = new Point(x, 4),
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                b.FlatAppearance.BorderSize = 1;
                b.Click += (s, e) => SelectConfigureTab(idx);
                _cfgTabButtons[i] = b;
                strip.Controls.Add(b);
                x += b.Width + 6;
            }
            var stripSlot = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Ui.Bg };
            stripSlot.Controls.Add(strip);

            // Fill first, then the top strip.
            _stepPanels[2].Controls.Add(host);
            _stepPanels[2].Controls.Add(stripSlot);
            SelectConfigureTab(0);
        }

        private void SelectConfigureTab(int tab)
        {
            if (_cfgTabPanels == null) return;
            for (int i = 0; i < _cfgTabPanels.Length; i++) _cfgTabPanels[i].Visible = (i == tab);
            for (int i = 0; i < _cfgTabButtons.Length; i++)
            {
                bool active = i == tab;
                var b = _cfgTabButtons[i];
                b.BackColor = active ? Ui.Accent : Color.White;
                b.ForeColor = active ? Color.White : Ui.Text;
                b.Font = active ? Ui.Bold : Ui.Base;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = active ? Ui.AccentBorder : Ui.NavBorderIdle;
                b.FlatAppearance.MouseOverBackColor = active ? Ui.AccentHover : Color.FromArgb(232, 240, 252);
            }
        }

        // ================================================================== page 1: registry tweaks
        private void BuildTweaksPage(Panel page)
        {
            var tweakCard = new CardPanel("Registry tweaks");
            var tweakHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            _btnTweaksToggle = Ui.Button("Toggle all", false, 0, 28);
            _lblTweaksCount = Ui.Label("", Ui.Small, Ui.Muted);
            _lblTweaksCount.AutoSize = false;
            _lblTweaksCount.Dock = DockStyle.Fill;
            _lblTweaksCount.TextAlign = ContentAlignment.MiddleLeft;
            _lblTweaksCount.Padding = new Padding(8, 0, 0, 0);
            bar.Controls.Add(_lblTweaksCount);
            bar.Controls.Add(ToolbarLeftCell(_btnTweaksToggle, _btnTweaksToggle.Width));

            _dgvTweaks = Ui.Grid();
            _dgvTweaks.Dock = DockStyle.Fill;
            var applyColumn = Ui.CheckColumn("Selected", "Apply", 66);
            applyColumn.ToolTipText = "Tick to apply this tweak to the image; untick to leave Windows at its default.";
            _dgvTweaks.Columns.Add(applyColumn);
            _dgvTweaks.Columns.Add(Ui.TextColumn("Category", "Category", 120));
            _dgvTweaks.Columns.Add(Ui.TextColumn("Title", "Tweak", 300));
            _dgvTweaks.Columns.Add(Ui.TextColumn("AppliesTo", "Applies to", 92));
            var tweaksDescriptionColumn = Ui.TextColumn("Description", "Description", 320);
            _dgvTweaks.Columns.Add(tweaksDescriptionColumn);
            Ui.AttachFillColumn(_dgvTweaks, tweaksDescriptionColumn);
            _dgvTweaks.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_dgvTweaks.IsCurrentCellDirty && _dgvTweaks.CurrentCell is DataGridViewCheckBoxCell)
                    _dgvTweaks.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _dgvTweaks.CellValueChanged += (s, e) => { if (e.ColumnIndex == 0) UpdateSelectionCounts(); };
            _dgvTweaks.DataError += (s, e) => { e.ThrowException = false; };

            tweakHost.Controls.Add(_dgvTweaks);
            tweakHost.Controls.Add(bar);
            tweakCard.Dock = DockStyle.Fill;
            tweakCard.Controls.Add(tweakHost);
            page.Controls.Add(tweakCard);

            _btnTweaksToggle.Click += (s, e) => ToggleAllTweaks();
            LoadTweaks();
        }

        private void LoadTweaks()
        {
            _tweaks.Clear();
            foreach (var def in TweakCatalog.All)
            {
                _tweaks.Add(new TweakRow
                {
                    Selected = false,
                    Category = def.Category,
                    Title = def.Title,
                    AppliesTo = def.ScopeDisplay,
                    Description = def.Description,
                    Definition = def
                });
            }
            _dgvTweaks.DataSource = new BindingList<TweakRow>(_tweaks);
        }

        /// <summary>Selects every tweak when any is unselected; clears all when everything is selected.</summary>
        private void ToggleAllTweaks()
        {
            if (_busy || _tweaks.Count == 0) return;
            bool selectAll = !_tweaks.All(t => t.Selected);
            foreach (var row in _tweaks) row.Selected = selectAll;
            _dgvTweaks.Refresh();
            UpdateSelectionCounts();
        }

        // ================================================================== page 2: unattended setup
        private void BuildUnattendedPage(Panel page)
        {
            var installCard = new CardPanel("Unattended install");
            installCard.Dock = DockStyle.Top;
            installCard.Height = 286;
            var iHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var chkRow = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.White };
            _chkUnattend = new CheckBox
            {
                Text = "Create autounattend.xml (unattended install)",
                Font = Ui.Bold,
                AutoSize = true,
                ForeColor = Ui.Text,
                BackColor = Color.White,
                Checked = false,
                Dock = DockStyle.Left
            };
            _lblUnattendHint = Ui.Label("Writes workspace\\iso\\autounattend.xml  ·  Setup wipes disk 0", Ui.Small, Ui.Muted);
            _lblUnattendHint.AutoSize = false;
            _lblUnattendHint.Dock = DockStyle.Fill;
            _lblUnattendHint.TextAlign = ContentAlignment.MiddleLeft;
            _lblUnattendHint.Padding = new Padding(14, 0, 0, 0);
            chkRow.Controls.Add(_lblUnattendHint);
            chkRow.Controls.Add(_chkUnattend);

            var table = new TableLayoutPanel
            {
                ColumnCount = 6,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

            _lblUnattendEdition = Ui.Label("Image edition: (no edition selected)", Ui.SmallBold, Ui.Text);
            _lblUnattendEdition.AutoSize = true;
            _lblUnattendEdition.Margin = new Padding(0, 5, 0, 0);

            _cboLang = Ui.ComboBox(true);
            _cboLang.Items.AddRange(UnattendedBuilder.Languages);
            _cboLang.Text = "en-US";
            _cboSystemLocale = Ui.ComboBox(true);
            _cboSystemLocale.Items.AddRange(UnattendedBuilder.Languages);
            _cboSystemLocale.Text = "en-US";
            _cboUserLocale = Ui.ComboBox(true);
            _cboUserLocale.Items.AddRange(UnattendedBuilder.Languages);
            _cboUserLocale.Text = "en-US";
            _txtInputLocale = Ui.TextBox();
            _txtInputLocale.Text = "0409:00000409";
            _cboTimeZone = Ui.ComboBox(false);
            _cboTimeZone.Items.AddRange(UnattendedBuilder.TimeZones);
            _cboTimeZone.SelectedItem = "UTC";
            _txtComputerName = Ui.TextBox();
            _txtComputerName.Text = "DESKTOP-ITK";
            _txtComputerName.MaxLength = 15;
            _txtAccount = Ui.TextBox();
            _txtAccount.Text = "User";
            _txtAccount.MaxLength = 20;
            _txtPassword = Ui.TextBox();
            _txtPassword.UseSystemPasswordChar = true;
            _cboDiskLayout = Ui.ComboBox(false);
            _cboDiskLayout.Items.Add("UEFI (GPT)");
            _cboDiskLayout.Items.Add("BIOS / CSM (MBR)");
            _cboDiskLayout.SelectedIndex = 0;
            _txtProductKey = Ui.TextBox();
            _txtProductKey.MaxLength = 29;
            _chkBypassWin11 = new CheckBox
            {
                Text = "Bypass Windows 11 requirements check (TPM, Secure Boot, RAM)",
                Font = Ui.Base,
                AutoSize = true,
                ForeColor = Ui.Text,
                BackColor = Color.White,
                Checked = false,
                Margin = new Padding(0, 4, 22, 0)
            };
            _chkDisable8dot3 = new CheckBox
            {
                Text = "Disable 8.3 short file names (fsutil in specialize pass)",
                Font = Ui.Base,
                AutoSize = true,
                ForeColor = Ui.Text,
                BackColor = Color.White,
                Checked = false,
                Margin = new Padding(0, 4, 22, 0)
            };

            AddTripleRow(table, "UI language", _cboLang, "System locale", _cboSystemLocale, "Time zone", _cboTimeZone);
            AddTripleRow(table, "User locale", _cboUserLocale, "Keyboard layout", _txtInputLocale, "Computer name", _txtComputerName);
            AddTripleRow(table, "Admin account", _txtAccount, "Password", _txtPassword, "Disk layout", _cboDiskLayout);

            // Row 4: product key on the left, selected edition spanning the rest.
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var lblPk = Ui.Label("Product key", Ui.Base, Ui.Text);
            lblPk.Anchor = AnchorStyles.Left;
            lblPk.Margin = new Padding(0, 3, 6, 3);
            _txtProductKey.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _txtProductKey.Margin = new Padding(0, 2, 10, 2);
            table.Controls.Add(lblPk, 0, row);
            table.Controls.Add(_txtProductKey, 1, row);
            _lblUnattendEdition.Anchor = AnchorStyles.Left;
            table.Controls.Add(_lblUnattendEdition, 2, row);
            table.SetColumnSpan(_lblUnattendEdition, 4);

            // Row 5: bypass Windows 11 requirements check (own line, like 8.3 names).
            int row5 = table.RowCount;
            table.RowCount = row5 + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var lblWin11 = Ui.Label("Win11 checks", Ui.Base, Ui.Text);
            lblWin11.Anchor = AnchorStyles.Left;
            lblWin11.Margin = new Padding(0, 3, 6, 3);
            var row5Panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 1, 0, 0),
                BackColor = Color.White
            };
            var lblWin11Note = Ui.Label("LabConfig bypass commands in windowsPE pass", Ui.Small, Ui.Muted);
            lblWin11Note.Margin = new Padding(10, 5, 0, 0);
            row5Panel.Controls.Add(_chkBypassWin11);
            row5Panel.Controls.Add(lblWin11Note);
            table.Controls.Add(lblWin11, 0, row5);
            table.Controls.Add(row5Panel, 1, row5);
            table.SetColumnSpan(row5Panel, 5);

            // Row 6: disable 8.3 short file names via fsutil in the specialize pass.
            int row6 = table.RowCount;
            table.RowCount = row6 + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var lbl83 = Ui.Label("8.3 names", Ui.Base, Ui.Text);
            lbl83.Anchor = AnchorStyles.Left;
            lbl83.Margin = new Padding(0, 3, 6, 3);
            var row6Panel = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 1, 0, 0),
                BackColor = Color.White
            };
            var lbl83Note = Ui.Label("existing short names in install.wim are not stripped", Ui.Small, Ui.Muted);
            lbl83Note.Margin = new Padding(10, 5, 0, 0);
            row6Panel.Controls.Add(_chkDisable8dot3);
            row6Panel.Controls.Add(lbl83Note);
            table.Controls.Add(lbl83, 0, row6);
            table.Controls.Add(row6Panel, 1, row6);
            table.SetColumnSpan(row6Panel, 5);

            // Dock=Top children are processed last-added-first: add the table, then the check row.
            iHost.Controls.Add(table);
            iHost.Controls.Add(chkRow);
            installCard.Controls.Add(iHost);
            page.Controls.Add(installCard);

            // ---------------- events
            _chkUnattend.CheckedChanged += (s, e) => { UpdateUnattendEnabledState(); RefreshSummary(); };
            _chkBypassWin11.CheckedChanged += (s, e) => RefreshSummary();
            _chkDisable8dot3.CheckedChanged += (s, e) => RefreshSummary();
            _txtProductKey.TextChanged += (s, e) => RefreshSummary();
            _cboLang.TextChanged += (s, e) => OnUiLanguageChanged();
            _cboLang.SelectedIndexChanged += (s, e) => OnUiLanguageChanged();
            _cboSystemLocale.TextChanged += (s, e) => RefreshSummary();
            _cboUserLocale.TextChanged += (s, e) => RefreshSummary();
            _txtInputLocale.TextChanged += (s, e) => RefreshSummary();
            _cboTimeZone.SelectedIndexChanged += (s, e) => RefreshSummary();
            _txtComputerName.TextChanged += (s, e) => RefreshSummary();
            _txtAccount.TextChanged += (s, e) => RefreshSummary();
            _cboDiskLayout.SelectedIndexChanged += (s, e) => RefreshSummary();

            UpdateUnattendEnabledState();
        }

        private static void AddTripleRow(TableLayoutPanel table, string l1, Control c1, string l2, Control c2, string l3, Control c3)
        {
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var labels = new[] { l1, l2, l3 };
            var controls = new[] { c1, c2, c3 };
            for (int k = 0; k < 3; k++)
            {
                var lbl = Ui.Label(labels[k], Ui.Base, Ui.Text);
                lbl.Anchor = AnchorStyles.Left;
                lbl.Margin = new Padding(0, 3, 6, 3);
                controls[k].Anchor = AnchorStyles.Left | AnchorStyles.Right;
                controls[k].Margin = new Padding(0, 2, 10, 2);
                table.Controls.Add(lbl, k * 2, row);
                table.Controls.Add(controls[k], k * 2 + 1, row);
            }
        }

        private void OnUiLanguageChanged()
        {
            if (_syncingUnattend) return;
            string lang = (_cboLang.Text ?? "").Trim();
            if (lang.Length == 0) return;
            string input;
            if (UnattendedBuilder.DefaultInputLocales.TryGetValue(lang, out input))
            {
                _syncingUnattend = true;
                try
                {
                    if (string.Equals(_cboSystemLocale.Text, _lastUiLanguage, StringComparison.OrdinalIgnoreCase)) _cboSystemLocale.Text = lang;
                    if (string.Equals(_cboUserLocale.Text, _lastUiLanguage, StringComparison.OrdinalIgnoreCase)) _cboUserLocale.Text = lang;
                    _txtInputLocale.Text = input;
                    _lastUiLanguage = lang;
                }
                finally { _syncingUnattend = false; }
            }
            RefreshSummary();
        }

        private void UpdateUnattendEnabledState()
        {
            if (_chkUnattend == null) return;
            bool on = _chkUnattend.Checked;
            _cboLang.Enabled = on;
            _cboSystemLocale.Enabled = on;
            _cboUserLocale.Enabled = on;
            _txtInputLocale.Enabled = on;
            _cboTimeZone.Enabled = on;
            _txtComputerName.Enabled = on;
            _txtAccount.Enabled = on;
            _txtPassword.Enabled = on;
            _cboDiskLayout.Enabled = on;
            _chkBypassWin11.Enabled = on;
            _chkDisable8dot3.Enabled = on;
            _txtProductKey.Enabled = on;
        }
    }
}
