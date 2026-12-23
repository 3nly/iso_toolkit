using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using IsoToolkit.Core;

namespace IsoToolkit.UI
{
    public sealed partial class MainForm
    {
        // Slim step controls
        private Panel _slimBanner;
        private Label _lblSlimHint;
        private DataGridView _dgvApps, _dgvCaps, _dgvSystemApps;
        private Button _btnAppsRecommended, _btnAppsToggle, _btnCapsRecommended, _btnCapsToggle, _btnSysRecommended, _btnSysToggle, _btnReloadLists;
        private Panel[] _slimTabPanels;
        private Button[] _slimTabButtons;
        private Label _lblAppsCount, _lblCapsCount, _lblSysCount;
        private List<SystemAppItem> _systemApps = new List<SystemAppItem>();

        private void BuildSlimStep()
        {
            // ---------------- banner (only while no image is mounted)
            _slimBanner = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Ui.BannerBg, Padding = new Padding(12, 0, 12, 0) };
            _slimBanner.Paint += (s, e) =>
            {
                using (var pen = new Pen(Ui.BannerBorder))
                    e.Graphics.DrawRectangle(pen, 0, 0, _slimBanner.Width - 1, _slimBanner.Height - 1);
            };
            _lblSlimHint = Ui.Label("Mount an edition in step 1 (Source) to load provisioned apps, system apps and capabilities.", Ui.Base, Ui.BannerFg);
            _lblSlimHint.AutoSize = false;
            _lblSlimHint.Dock = DockStyle.Fill;
            _lblSlimHint.TextAlign = ContentAlignment.MiddleLeft;
            _slimBanner.Controls.Add(_lblSlimHint);
            var bannerSlot = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(0, 0, 0, 10), BackColor = Ui.Bg };
            _slimBanner.Dock = DockStyle.Fill;
            bannerSlot.Controls.Add(_slimBanner);

            // ---------------- sub-tab pages
            _slimTabPanels = new Panel[3];
            for (int i = 0; i < 3; i++)
                _slimTabPanels[i] = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, Visible = false };

            var host = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            host.Controls.Add(_slimTabPanels[0]);
            host.Controls.Add(_slimTabPanels[1]);
            host.Controls.Add(_slimTabPanels[2]);

            BuildAppsPage(_slimTabPanels[0]);
            BuildSystemAppsPage(_slimTabPanels[1]);
            BuildCapsPage(_slimTabPanels[2]);

            // ---------------- sub-tab strip
            var strip = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            _slimTabButtons = new Button[3];
            string[] titles = { "Provisioned apps (0)", "System apps (0)", "Optional capabilities (0)" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = new UiButton
                {
                    Text = titles[i],
                    Font = Ui.Base,
                    Height = 32,
                    Width = TextRenderer.MeasureText(titles[i], Ui.Base).Width + 34,
                    Location = new Point(0, 4),
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                b.FlatAppearance.BorderSize = 1;
                b.Click += (s, e) => SelectSlimTab(idx);
                _slimTabButtons[i] = b;
                strip.Controls.Add(b);
            }
            var stripSlot = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Ui.Bg };
            stripSlot.Controls.Add(strip);

            // Fill first; then top strips are added bottom-up (strip, then banner above it).
            _stepPanels[1].Controls.Add(host);
            _stepPanels[1].Controls.Add(stripSlot);
            _stepPanels[1].Controls.Add(bannerSlot);

            SelectSlimTab(0);
        }

        // ================================================================== pages
        private void BuildAppsPage(Panel page)
        {
            var card = new CardPanel();
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            _btnAppsRecommended = Ui.Button("Recommended removals", false, 0, 28);
            _btnAppsToggle = Ui.Button("Toggle all", false, 0, 28);
            _btnReloadLists = Ui.Button("Reload lists", false, 100, 28);
            _lblAppsCount = Ui.Label("", Ui.Small, Ui.Muted);
            _lblAppsCount.AutoSize = false;
            _lblAppsCount.Dock = DockStyle.Fill;
            _lblAppsCount.TextAlign = ContentAlignment.MiddleLeft;
            _lblAppsCount.Padding = new Padding(8, 0, 0, 0);
            bar.Controls.Add(_lblAppsCount);
            bar.Controls.Add(ToolbarRightCell(_btnReloadLists, 100));
            bar.Controls.Add(ToolbarLeftCell(_btnAppsToggle, _btnAppsToggle.Width));
            bar.Controls.Add(ToolbarLeftCell(_btnAppsRecommended, _btnAppsRecommended.Width));

            _dgvApps = Ui.Grid();
            _dgvApps.Dock = DockStyle.Fill;
            _dgvApps.Columns.Add(RemoveColumn());
            _dgvApps.Columns.Add(Ui.TextColumn("AppDisplay", "App", 240));
            _dgvApps.Columns.Add(Ui.TextColumn("Category", "Category", 150));
            _dgvApps.Columns.Add(new DataGridViewCheckBoxColumn
            {
                DataPropertyName = "Recommended", HeaderText = "Rec.", Width = 46, ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.True
            });
            _dgvApps.Columns.Add(Ui.TextColumn("Version", "Version", 96));
            var appsPackageColumn = Ui.TextColumn("PackageName", "Package name", 300);
            _dgvApps.Columns.Add(appsPackageColumn);
            Ui.AttachFillColumn(_dgvApps, appsPackageColumn);
            _dgvApps.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex == 0) { e.ToolTipText = RemoveColumnTooltip; return; }
                var app = _dgvApps.Rows[e.RowIndex].DataBoundItem as ProvisionedApp;
                if (app == null) return;
                e.ToolTipText = app.AppDisplay + "  ·  version " + app.VersionDisplay + "\r\n" + app.PackageName +
                                (string.IsNullOrEmpty(app.Note) ? "" : "\r\n" + app.Note);
            };
            AttachGridEvents(_dgvApps);

            var note = Ui.Label("Ticked items are removed from the image; unticked items are kept. Recommended bloat is pre-ticked from the curated Windows 10 / 11 catalog.", Ui.Small, Ui.Muted);
            note.AutoSize = false;
            note.Dock = DockStyle.Bottom;
            note.Height = 24;
            note.Padding = new Padding(0, 4, 0, 0);

            content.Controls.Add(_dgvApps);
            content.Controls.Add(bar);
            content.Controls.Add(note);
            card.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            page.Controls.Add(card);

            _btnAppsRecommended.Click += (s, e) => SetAllSelected(_apps, a => a.Recommended);
            _btnAppsToggle.Click += (s, e) => ToggleAllApps();
            _btnReloadLists.Click += async (s, e) => await RefreshListsClickAsync();
        }

        private void BuildSystemAppsPage(Panel page)
        {
            var card = new CardPanel();
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            _btnSysRecommended = Ui.Button("Recommended removals", false, 0, 28);
            _btnSysToggle = Ui.Button("Toggle all", false, 0, 28);
            _lblSysCount = Ui.Label("", Ui.Small, Ui.Muted);
            _lblSysCount.AutoSize = false;
            _lblSysCount.Dock = DockStyle.Fill;
            _lblSysCount.TextAlign = ContentAlignment.MiddleLeft;
            _lblSysCount.Padding = new Padding(8, 0, 0, 0);
            bar.Controls.Add(_lblSysCount);
            bar.Controls.Add(ToolbarLeftCell(_btnSysToggle, _btnSysToggle.Width));
            bar.Controls.Add(ToolbarLeftCell(_btnSysRecommended, _btnSysRecommended.Width));

            _dgvSystemApps = Ui.Grid();
            _dgvSystemApps.Dock = DockStyle.Fill;
            _dgvSystemApps.Columns.Add(RemoveColumn());
            _dgvSystemApps.Columns.Add(Ui.TextColumn("FriendlyName", "System app", 250));
            _dgvSystemApps.Columns.Add(Ui.TextColumn("StatusDisplay", "Status", 160));
            _dgvSystemApps.Columns.Add(Ui.TextColumn("FolderName", "Folder in Windows\\SystemApps", 340));
            var sysDescriptionColumn = Ui.TextColumn("Description", "Description", 300, true);
            _dgvSystemApps.Columns.Add(sysDescriptionColumn);
            Ui.AttachFillColumn(_dgvSystemApps, sysDescriptionColumn);
            _dgvSystemApps.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 2) return;
                var item = _dgvSystemApps.Rows[e.RowIndex].DataBoundItem as SystemAppItem;
                if (item != null && item.Caution)
                {
                    e.CellStyle.ForeColor = Ui.Warning;
                    e.CellStyle.SelectionForeColor = Ui.Warning;
                }
            };
            AttachGridEvents(_dgvSystemApps);
            _dgvSystemApps.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var item = _dgvSystemApps.Rows[e.RowIndex].DataBoundItem as SystemAppItem;
                if (item == null) { e.ToolTipText = RemoveColumnTooltip; return; }
                if (item.Uncatalogued)
                    e.ToolTipText = "Tick to remove. Caution: not in the curated catalog — check what it does first.";
                else if (item.Essential)
                    e.ToolTipText = "Tick to remove. Caution: essential Windows setup / shell component — may break Windows.";
                else
                    e.ToolTipText = RemoveColumnTooltip;
            };

            var note = Ui.Label("Ticked apps are deleted from Windows\\SystemApps when you apply. Caution items can be removed too, but may break Windows setup or the shell.", Ui.Small, Ui.Muted);
            note.AutoSize = false;
            note.Dock = DockStyle.Bottom;
            note.Height = 24;
            note.Padding = new Padding(0, 4, 0, 0);

            content.Controls.Add(_dgvSystemApps);
            content.Controls.Add(bar);
            content.Controls.Add(note);
            card.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            page.Controls.Add(card);

            _btnSysRecommended.Click += (s, e) => SetAllSelectedSystemApps(x => x.Recommended);
            _btnSysToggle.Click += (s, e) => ToggleAllSystemApps();
        }

        private void BuildCapsPage(Panel page)
        {
            var card = new CardPanel();
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            _btnCapsRecommended = Ui.Button("Recommended removals", false, 0, 28);
            _btnCapsToggle = Ui.Button("Toggle all", false, 0, 28);
            _lblCapsCount = Ui.Label("", Ui.Small, Ui.Muted);
            _lblCapsCount.AutoSize = false;
            _lblCapsCount.Dock = DockStyle.Fill;
            _lblCapsCount.TextAlign = ContentAlignment.MiddleLeft;
            _lblCapsCount.Padding = new Padding(8, 0, 0, 0);
            bar.Controls.Add(_lblCapsCount);
            bar.Controls.Add(ToolbarLeftCell(_btnCapsToggle, _btnCapsToggle.Width));
            bar.Controls.Add(ToolbarLeftCell(_btnCapsRecommended, _btnCapsRecommended.Width));

            _dgvCaps = Ui.Grid();
            _dgvCaps.Dock = DockStyle.Fill;
            _dgvCaps.Columns.Add(RemoveColumn());
            _dgvCaps.Columns.Add(Ui.TextColumn("NameDisplay", "Capability", 260));
            _dgvCaps.Columns.Add(Ui.TextColumn("State", "State", 104));
            _dgvCaps.Columns.Add(Ui.TextColumn("Identity", "Capability identity", 300));
            var capsDescriptionColumn = Ui.TextColumn("Description", "Description", 300, true);
            _dgvCaps.Columns.Add(capsDescriptionColumn);
            Ui.AttachFillColumn(_dgvCaps, capsDescriptionColumn);
            _dgvCaps.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex == 0) { e.ToolTipText = RemoveColumnTooltip; return; }
                var cap = _dgvCaps.Rows[e.RowIndex].DataBoundItem as CapabilityItem;
                if (cap == null) return;
                e.ToolTipText = cap.NameDisplay + "\r\n" + cap.Identity + "\r\n" + cap.Description;
            };
            AttachGridEvents(_dgvCaps);

            var note = Ui.Label("Ticked capabilities are removed with DISM /Remove-Capability; unticked capabilities are kept.", Ui.Small, Ui.Muted);
            note.AutoSize = false;
            note.Dock = DockStyle.Bottom;
            note.Height = 24;
            note.Padding = new Padding(0, 4, 0, 0);

            content.Controls.Add(_dgvCaps);
            content.Controls.Add(bar);
            content.Controls.Add(note);
            card.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            page.Controls.Add(card);

            _btnCapsRecommended.Click += (s, e) => SetAllSelected(_caps, c => c.Recommended);
            _btnCapsToggle.Click += (s, e) => ToggleAllCaps();
        }

        // ================================================================== shared columns
        private const string RemoveColumnTooltip = "Tick to remove from the image; untick to keep it.";

        /// <summary>Check box column whose header spells out the action: a tick means REMOVE.</summary>
        private static DataGridViewCheckBoxColumn RemoveColumn()
        {
            var col = Ui.CheckColumn("Selected", "Remove", 76);
            col.ToolTipText = RemoveColumnTooltip;
            return col;
        }

        // ================================================================== sub-tab handling
        private void SelectSlimTab(int tab)
        {
            if (_slimTabPanels == null) return;
            for (int i = 0; i < _slimTabPanels.Length; i++) _slimTabPanels[i].Visible = (i == tab);
            for (int i = 0; i < _slimTabButtons.Length; i++)
            {
                bool active = i == tab;
                var b = _slimTabButtons[i];
                b.BackColor = active ? Ui.Accent : Color.White;
                b.ForeColor = active ? Color.White : Ui.Text;
                b.Font = active ? Ui.Bold : Ui.Base;
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = active ? Ui.AccentBorder : Ui.NavBorderIdle;
                b.FlatAppearance.MouseOverBackColor = active ? Ui.AccentHover : Color.FromArgb(232, 240, 252);
            }
            UpdateSlimTabTexts();
        }

        /// <summary>Updates the counts in the three sub-tab labels and re-lays them out left to right.</summary>
        private void UpdateSlimTabTexts()
        {
            if (_slimTabButtons == null) return;
            _slimTabButtons[0].Text = string.Format("Provisioned apps ({0})", _apps.Count);
            _slimTabButtons[1].Text = string.Format("System apps ({0})", _systemApps.Count);
            _slimTabButtons[2].Text = string.Format("Optional capabilities ({0})", _caps.Count);
            int x = 0;
            foreach (var b in _slimTabButtons)
            {
                b.Width = TextRenderer.MeasureText(b.Text, b.Font).Width + 34;
                b.Location = new Point(x, 4);
                x += b.Width + 6;
            }
        }

        // ================================================================== selection helpers
        /// <summary>Selects every app when any is unselected; clears all when everything is selected.</summary>
        private void ToggleAllApps()
        {
            if (_busy || _apps.Count == 0) return;
            bool selectAll = !_apps.All(a => a.Selected);
            foreach (var a in _apps) a.Selected = selectAll;
            _dgvApps.Refresh();
            UpdateSelectionCounts();
        }

        /// <summary>Same as ToggleAllApps, but only rows that are actually removable (State != NotPresent).</summary>
        private void ToggleAllCaps()
        {
            if (_busy || _caps.Count == 0) return;
            var selectable = _caps.Where(c => !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase)).ToList();
            if (selectable.Count == 0) return;
            bool selectAll = !selectable.All(c => c.Selected);
            foreach (var c in _caps)
                c.Selected = selectAll && !string.Equals(c.State, "NotPresent", StringComparison.OrdinalIgnoreCase);
            _dgvCaps.Refresh();
            UpdateSelectionCounts();
        }

        /// <summary>Toggles every system app, including caution items (essential or uncatalogued).</summary>
        private void ToggleAllSystemApps()
        {
            if (_busy || _systemApps.Count == 0) return;
            bool selectAll = !_systemApps.All(x => x.Selected);
            foreach (var x in _systemApps) x.Selected = selectAll;
            _dgvSystemApps.Refresh();
            UpdateSelectionCounts();
        }

        private void SetAllSelectedSystemApps(Func<SystemAppItem, bool> predicate)
        {
            if (_busy) return;
            foreach (var x in _systemApps) x.Selected = predicate(x);
            _dgvSystemApps.Refresh();
            UpdateSelectionCounts();
        }

        private void AttachGridEvents(DataGridView grid)
        {
            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += (s, e) => { if (e.ColumnIndex == 0) UpdateSelectionCounts(); };
            grid.DataError += (s, e) => { e.ThrowException = false; };
        }

        private void SetAllSelected<T>(List<T> list, Func<T, bool> predicate)
        {
            if (_busy) return;
            var selectedProp = typeof(T).GetProperty("Selected");
            if (selectedProp == null) return;
            foreach (var item in list) selectedProp.SetValue(item, predicate(item), null);
            _dgvApps.Refresh();
            _dgvCaps.Refresh();
            UpdateSelectionCounts();
        }
    }
}
