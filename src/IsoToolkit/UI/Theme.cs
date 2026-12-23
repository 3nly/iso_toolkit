using System;
using System.Drawing;
using System.Windows.Forms;

namespace IsoToolkit.UI
{
    /// <summary>Shared colors, fonts and small control factories for the hand-coded UI.</summary>
    internal static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(242, 244, 248);
        public static readonly Color Card = Color.White;
        public static readonly Color Border = Color.FromArgb(212, 219, 229);
        public static readonly Color HeaderBg = Color.FromArgb(22, 46, 72);
        public static readonly Color HeaderSub = Color.FromArgb(178, 198, 222);
        public static readonly Color Text = Color.FromArgb(27, 36, 48);
        public static readonly Color Muted = Color.FromArgb(91, 104, 120);
        public static readonly Color Accent = Color.FromArgb(37, 99, 200);
        public static readonly Color AccentHover = Color.FromArgb(28, 82, 172);
        public static readonly Color AccentBorder = Color.FromArgb(22, 66, 140);
        public static readonly Color NavBorderIdle = Color.FromArgb(211, 218, 227);
        public static readonly Color Success = Color.FromArgb(21, 128, 74);
        public static readonly Color Warning = Color.FromArgb(168, 78, 8);
        public static readonly Color Danger = Color.FromArgb(190, 48, 48);
        public static readonly Color BannerBg = Color.FromArgb(255, 248, 225);
        public static readonly Color BannerBorder = Color.FromArgb(240, 208, 137);
        public static readonly Color BannerFg = Color.FromArgb(120, 70, 8);
        public static readonly Color InfoBg = Color.FromArgb(232, 242, 253);
        public static readonly Color InfoBorder = Color.FromArgb(169, 203, 240);
        public static readonly Color InfoFg = Color.FromArgb(24, 78, 140);
        public static readonly Color LogBg = Color.FromArgb(17, 24, 39);
        public static readonly Color LogFg = Color.FromArgb(216, 222, 233);
        public static readonly Color RowAlt = Color.FromArgb(249, 250, 252);
        public static readonly Color SelectedRow = Color.FromArgb(219, 234, 254);
        public static readonly Color NavBg = Color.White;

        public static readonly Font Base = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Bold = new Font("Segoe UI", 9.75F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Small = new Font("Segoe UI", 8.75F, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font SmallBold = new Font("Segoe UI", 8.75F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H1 = new Font("Segoe UI", 15.75F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H2 = new Font("Segoe UI", 11.5F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font H3 = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Mono = new Font("Consolas", 9F, FontStyle.Regular, GraphicsUnit.Point);

        public static Label Label(string text, Font font = null, Color? color = null)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = font ?? Base,
                ForeColor = color ?? Text,
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
        }

        public static UiButton Button(string text, bool primary = false, int width = 0, int height = 32)
        {
            var b = new UiButton
            {
                Text = text,
                Font = Base,
                Height = height,
                AutoSize = false,
                Cursor = Cursors.Hand,
                BackColor = primary ? Accent : Color.White,
                ForeColor = primary ? Color.White : Text,
                TabStop = true
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = primary ? Accent : Border;
            b.FlatAppearance.MouseOverBackColor = primary ? AccentHover : Color.FromArgb(237, 242, 250);
            b.FlatAppearance.MouseDownBackColor = primary ? AccentHover : Color.FromArgb(224, 232, 244);
            if (width > 0) b.Width = width;
            else b.Width = TextRenderer.MeasureText(text, b.Font).Width + 26; // auto width, single line
            return b;
        }

        /// <summary>
        /// Makes columnIndex behave like a fill column (takes the remaining width) while keeping
        /// it resizable: dragging its header separator pins a manual width.
        /// </summary>
        public static void AttachFillColumn(DataGridView grid, DataGridViewColumn column)
        {
            grid.Tag = new FillColumnKeeper(grid, column);
        }

        public static TextBox TextBox(int height = 28)
        {
            return new TextBox
            {
                Font = Base,
                BorderStyle = BorderStyle.FixedSingle,
                Height = height,
                ForeColor = Text,
                BackColor = Color.White
            };
        }

        public static ComboBox ComboBox(bool editable = true)
        {
            return new ComboBox
            {
                Font = Base,
                DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.System,
                IntegralHeight = false,
                MaxDropDownItems = 16,
                DropDownHeight = 300
            };
        }

        public static DataGridView Grid()
        {
            var g = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoGenerateColumns = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 32,
                EnableHeadersVisualStyles = false,
                GridColor = Color.FromArgb(232, 236, 242),
                MultiSelect = false,
                ReadOnly = false,
                RowHeadersVisible = false,
                RowTemplate = { Height = 28 },
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                ShowCellToolTips = true,
                StandardTab = true,
                Font = Base
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(244, 247, 251);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(60, 74, 92);
            g.ColumnHeadersDefaultCellStyle.Font = SmallBold;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            g.DefaultCellStyle.BackColor = Color.White;
            g.DefaultCellStyle.ForeColor = Text;
            g.DefaultCellStyle.SelectionBackColor = SelectedRow;
            g.DefaultCellStyle.SelectionForeColor = Text;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = RowAlt;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = SelectedRow;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Text;
            return g;
        }

        public static DataGridViewCheckBoxColumn CheckColumn(string property, string header = "", int width = 42)
        {
            return new DataGridViewCheckBoxColumn
            {
                DataPropertyName = property,
                HeaderText = header,
                Width = width,
                Resizable = DataGridViewTriState.True,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        public static DataGridViewTextBoxColumn TextColumn(string property, string header, int width, bool fill = false)
        {
            // A Fill column cannot be resized by the user, so "fill" columns are ordinary
            // resizable columns whose width is kept in sync by FillColumnKeeper instead.
            return new DataGridViewTextBoxColumn
            {
                DataPropertyName = property,
                HeaderText = header,
                Width = width,
                ReadOnly = true,
                Resizable = DataGridViewTriState.True,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }
    }

    /// <summary>
    /// Paints disabled buttons with legible colors: colored (primary) buttons fade the accent
    /// and keep white text; neutral buttons get a light grey border and grey text.
    /// Enabled buttons are painted by the standard WinForms FlatStyle renderer.
    /// </summary>
    internal sealed class UiButton : Button
    {
        public UiButton()
        {
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Enabled)
            {
                base.OnPaint(pevent);
                return;
            }
            var g = pevent.Graphics;
            bool colored = BackColor.GetBrightness() < 0.68f;
            Color back = colored ? Color.FromArgb(142, 168, 216) : Color.FromArgb(246, 248, 251);
            Color border = colored ? Color.FromArgb(142, 168, 216) : Color.FromArgb(226, 231, 238);
            Color fore = colored ? Color.White : Color.FromArgb(165, 173, 185);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            var rect = new Rectangle(Padding.Left, 0, Width - Padding.Left - Padding.Right, Height);
            TextRenderer.DrawText(g, Text, Font, rect, fore, flags);
        }
    }

    /// <summary>
    /// Keeps a resizable "fill" column sized to the remaining grid width. Once the user drags
    /// that column's separator, the manual width is kept; resizing other columns re-fills.
    /// </summary>
    internal sealed class FillColumnKeeper
    {
        private readonly DataGridView _grid;
        private readonly DataGridViewColumn _column;
        private bool _adjusting;
        private bool _userResized;

        public FillColumnKeeper(DataGridView grid, DataGridViewColumn column)
        {
            _grid = grid;
            _column = column;
            grid.Resize += (s, e) => Adjust();
            grid.VisibleChanged += (s, e) => Adjust();
            grid.DataBindingComplete += (s, e) => Adjust();
            grid.RowsAdded += (s, e) => Adjust();
            grid.RowsRemoved += (s, e) => Adjust();
            grid.ColumnWidthChanged += (s, e) =>
            {
                if (_adjusting) return;
                if (e.Column == _column) { _userResized = true; return; }
                Adjust();
            };
        }

        public void Adjust()
        {
            if (_userResized || _grid.Columns.Count == 0 || _grid.ClientSize.Width <= 0) return;
            int others = 0;
            foreach (DataGridViewColumn c in _grid.Columns)
                if (c.Visible && c != _column) others += c.Width;
            int avail = _grid.ClientSize.Width - others - 2;
            if (HasVerticalScrollBar()) avail -= SystemInformation.VerticalScrollBarWidth;
            if (avail < 60) avail = 60;
            if (_column.Width != avail)
            {
                _adjusting = true;
                try { _column.Width = avail; }
                finally { _adjusting = false; }
            }
        }

        private bool HasVerticalScrollBar()
        {
            if (_grid.Rows.Count == 0) return false;
            int total = 0;
            foreach (DataGridViewRow r in _grid.Rows) if (r.Visible) total++;
            return _grid.DisplayedRowCount(false) < total;
        }
    }

    /// <summary>White card panel with a subtle 1px border and optional title.</summary>
    internal sealed class CardPanel : Panel
    {
        public CardPanel()
        {
            BackColor = Ui.Card;
            Padding = new Padding(14, 12, 14, 12);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        public CardPanel(string title) : this()
        {
            // The title sits in the top padding area so a Dock=Fill child always fills
            // the space below it, regardless of control add order.
            Padding = new Padding(14, 40, 14, 12);
            var lbl = Ui.Label(title, Ui.H3, Ui.Text);
            lbl.Location = new Point(14, 11);
            Controls.Add(lbl);
        }

        public Panel HeaderBand(Color back, Color fore, string text)
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = back, Padding = new Padding(10, 0, 10, 0) };
            var l = Ui.Label(text, Ui.Base, fore);
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            p.Controls.Add(l);
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Ui.Border))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
