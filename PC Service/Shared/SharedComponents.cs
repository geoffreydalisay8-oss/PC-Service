using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem.Views.Components
{
    /// <summary>Base UserControl for all MVC screens hosted inside MainShell.</summary>
    public abstract class ScreenBase : UserControl
    {
        protected ScreenBase()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;
            Padding = new Padding(Theme.Space6, Theme.Space4, Theme.Space6, Theme.Space4);
        }

        public virtual Task LoadScreenAsync() { return Task.CompletedTask; }
        public virtual void OnShortcutSearch() { }
        public virtual void OnShortcutPrimary() { }
        public virtual void OnShortcutDetails() { }
    }

    /// <summary>Consistent screen header with title, subtitle, one primary filled action, and optional outline actions.</summary>
    public sealed class PageHeader : UserControl
    {
        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly FlowLayoutPanel _actions;
        public Button PrimaryButton { get; private set; }

        public PageHeader(string title, string subtitle, string primaryActionText = null, EventHandler primaryAction = null)
        {
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = 76;
            BackColor = Theme.PageBg;
            Padding = new Padding(0, 0, 0, Theme.Space3);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.PageBg,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var textStack = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Padding = new Padding(0, 0, Theme.Space3, 0) };
            _title = new Label
            {
                Text = title,
                Font = Theme.PageTitleFont,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 36,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            _subtitle = new Label
            {
                Text = subtitle ?? string.Empty,
                Font = Theme.BodyFont,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Top,
                Height = 24,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            textStack.Controls.Add(_subtitle);
            textStack.Controls.Add(_title);

            _actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 12, 0, 0),
                BackColor = Theme.PageBg
            };

            if (!string.IsNullOrWhiteSpace(primaryActionText))
            {
                PrimaryButton = new Button
                {
                    Text = primaryActionText,
                    AutoSize = true,
                    MinimumSize = new Size(124, 38),
                    Margin = new Padding(Theme.Space2, 0, 0, 0)
                };
                Theme.ApplyPrimaryButton(PrimaryButton);
                if (primaryAction != null) PrimaryButton.Click += primaryAction;
                _actions.Controls.Add(PrimaryButton);
            }

            layout.Controls.Add(textStack, 0, 0);
            layout.Controls.Add(_actions, 1, 0);
            Controls.Add(layout);
        }

        public Button AddSecondaryAction(string text, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(92, 38),
                Margin = new Padding(Theme.Space2, 0, 0, 0)
            };
            Theme.ApplyOutlineButton(btn);
            if (onClick != null) btn.Click += onClick;
            _actions.Controls.Add(btn);
            return btn;
        }

        public void SetTitle(string title, string subtitle = null)
        {
            _title.Text = title;
            if (subtitle != null) _subtitle.Text = subtitle;
        }
    }

    /// <summary>Responsive row of KPI stat cards (label + value).</summary>
    public sealed class StatCardRow : UserControl
    {
        private readonly TableLayoutPanel _table;
        private readonly List<StatCardTile> _tiles = new List<StatCardTile>();

        public StatCardRow()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = 118;
            BackColor = Theme.PageBg;
            Padding = new Padding(0, 0, 0, Theme.Space4);

            _table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 1,
                BackColor = Theme.PageBg,
                Margin = Padding.Empty
            };
            Controls.Add(_table);
        }

        public StatCardTile AddCard(string label, string initialValue = "0", Color? accent = null)
        {
            var tile = new StatCardTile(label, initialValue, accent ?? Theme.Accent);
            _tiles.Add(tile);
            RebuildColumns();
            return tile;
        }

        private void RebuildColumns()
        {
            _table.SuspendLayout();
            _table.Controls.Clear();
            _table.ColumnStyles.Clear();
            _table.ColumnCount = _tiles.Count;
            float pct = 100F / Math.Max(1, _tiles.Count);
            for (int i = 0; i < _tiles.Count; i++)
            {
                _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
                var tile = _tiles[i];
                tile.Dock = DockStyle.Fill;
                tile.Margin = new Padding(i == 0 ? 0 : Theme.Space2, 0, i == _tiles.Count - 1 ? 0 : Theme.Space2, 0);
                _table.Controls.Add(tile, i, 0);
            }
            _table.ResumeLayout(true);
        }
    }

    public sealed class StatCardTile : Panel
    {
        private readonly Label _label;
        private readonly Label _value;
        private readonly Label _change;
        private readonly Label _viewDetails;
        private readonly Color _accent;
        private bool _hovered;
        private bool _selected;
        private bool _focused;
        private EventHandler _clickHandler;

        public StatCardTile(string label, string initialValue, Color accent)
        {
            _accent = accent;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = false;
            BackColor = Theme.CardBg;
            Padding = new Padding(Theme.Space4, Theme.Space3, Theme.Space4, Theme.Space3);

            _label = new Label
            {
                Text = label,
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(Theme.Space4, Theme.Space3),
                BackColor = Color.Transparent
            };
            _value = new Label
            {
                Text = initialValue,
                Font = Theme.Font(18F, FontStyle.Bold),
                ForeColor = Theme.TextPrimary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(Theme.Space4, 32),
                BackColor = Color.Transparent
            };
            _change = new Label
            {
                Text = string.Empty,
                Font = Theme.Font(8F, FontStyle.Regular),
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                UseMnemonic = false,
                Location = new Point(Theme.Space4, 68),
                BackColor = Color.Transparent,
                Visible = false
            };
            _viewDetails = new Label
            {
                Text = "View details >",
                Font = Theme.Font(8F, FontStyle.Bold),
                ForeColor = Theme.Accent,
                AutoSize = true,
                UseMnemonic = false,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                BackColor = Color.Transparent,
                Visible = false
            };
            Controls.Add(_label);
            Controls.Add(_value);
            Controls.Add(_change);
            Controls.Add(_viewDetails);

            SizeChanged += (s, e) => PositionFooterLabels();
            PositionFooterLabels();

            EventHandler enter = (s, e) => { if (_clickHandler != null) { _hovered = true; Invalidate(); } };
            EventHandler leave = (s, e) => { if (_hovered) { _hovered = false; Invalidate(); } };
            EventHandler click = (s, e) => { if (_clickHandler != null) _clickHandler(this, e); };

            MouseEnter += enter; _label.MouseEnter += enter; _value.MouseEnter += enter; _change.MouseEnter += enter; _viewDetails.MouseEnter += enter;
            MouseLeave += leave; _label.MouseLeave += leave; _value.MouseLeave += leave; _change.MouseLeave += leave; _viewDetails.MouseLeave += leave;
            Click += click; _label.Click += click; _value.Click += click; _change.Click += click; _viewDetails.Click += click;

            GotFocus += (s, e) => { _focused = true; Invalidate(); };
            LostFocus += (s, e) => { _focused = false; Invalidate(); };
            KeyDown += (s, e) =>
            {
                if (_clickHandler != null && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    _clickHandler(this, EventArgs.Empty);
                }
            };
        }

        private void PositionFooterLabels()
        {
            _viewDetails.Location = new Point(Math.Max(Theme.Space4, Width - _viewDetails.Width - Theme.Space4), Math.Max(68, Height - 24));
            _change.Location = new Point(Theme.Space4, Math.Max(68, Height - 24));
        }

        public string ValueText
        {
            get { return _value.Text; }
            set { _value.Text = value ?? "0"; }
        }

        public void SetChange(string changeText, string direction)
        {
            if (string.IsNullOrWhiteSpace(changeText))
            {
                _change.Visible = false;
                return;
            }
            bool isNeutral = string.Equals(direction, "neutral", StringComparison.OrdinalIgnoreCase)
                || string.Equals(changeText.Trim(), "No change", StringComparison.OrdinalIgnoreCase)
                || string.Equals(changeText.Trim(), "0.0%", StringComparison.OrdinalIgnoreCase);
            _change.Text = isNeutral ? "No change" : changeText;
            _change.ForeColor = isNeutral
                ? Theme.TextSecondary
                : (string.Equals(direction, "up", StringComparison.OrdinalIgnoreCase) ? Theme.Success : Theme.Danger);
            _change.Visible = true;
            PositionFooterLabels();
        }

        public bool IsSelected
        {
            get { return _selected; }
            set { _selected = value; BackColor = _selected ? Theme.SelectionBg : Theme.CardBg; Invalidate(); }
        }

        public void SetClickAction(EventHandler onClick)
        {
            _clickHandler = onClick;
            bool clickable = onClick != null;
            TabStop = clickable;
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
            _label.Cursor = Cursor;
            _value.Cursor = Cursor;
            _change.Cursor = Cursor;
            _viewDetails.Cursor = Cursor;
            _viewDetails.Visible = clickable;
            PositionFooterLabels();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.PageBg);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Subtle bottom shadow
            var shadowRect = new Rectangle(1, 3, Width - 3, Height - 4);
            using (var spath = Theme.RoundedRect(shadowRect, Theme.Radius))
            using (var sbrush = new SolidBrush(Theme.CardShadow))
                e.Graphics.FillPath(sbrush, spath);

            // Crisp rounded card surface with hover/focus border highlight
            var rect = new Rectangle(0, 0, Width - 2, Height - 3);
            var fillColor = _selected ? Theme.SelectionBg : (_hovered ? Color.FromArgb(248, 250, 255) : Theme.CardBg);
            var borderColor = (_selected || _hovered || _focused) ? Theme.Accent : Theme.Border;
            float borderWidth = (_selected || _hovered || _focused) ? 1.5F : 1F;
            using (var path = Theme.RoundedRect(rect, Theme.Radius))
            using (var fill = new SolidBrush(fillColor))
            using (var border = new Pen(borderColor, borderWidth))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }

            // Sleek top accent pill bar
            var barRect = new Rectangle(Theme.Space4, 0, 36, 4);
            using (var barPath = Theme.RoundedRect(barRect, 2))
            using (var bar = new SolidBrush(_accent))
                e.Graphics.FillPath(bar, barPath);

            // Subtle top-right accent indicator dot
            var haloRect = new Rectangle(Width - 32, 14, 18, 18);
            var dotRect = new Rectangle(Width - 27, 19, 8, 8);
            using (var halo = new SolidBrush(Color.FromArgb(28, _accent)))
                e.Graphics.FillEllipse(halo, haloRect);
            using (var dot = new SolidBrush(_accent))
                e.Graphics.FillEllipse(dot, dotRect);
        }
    }

    /// <summary>Search box with magnifying glass icon plus clickable status filter chips.</summary>
    public sealed class FilterBar : UserControl
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        private readonly Panel _searchHolder;
        private readonly TextBox _searchBox;
        private readonly FlowLayoutPanel _chipsPanel;
        private readonly List<Button> _chips = new List<Button>();
        private bool _focused;

        public event EventHandler SearchChanged;
        public event EventHandler<string> StatusFilterChanged;

        public string SearchQuery { get { return _searchBox.Text.Trim(); } }
        public string SelectedStatus { get; private set; } = "All";

        public FilterBar(string placeholder = "Search...", IEnumerable<string> statusChips = null)
        {
            DoubleBuffered = true;
            Dock = DockStyle.Top;
            Height = 52;
            BackColor = Theme.PageBg;
            Padding = new Padding(0, 0, 0, Theme.Space3);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.PageBg,
                Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            _searchHolder = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.CardBg,
                Padding = new Padding(32, 8, 6, 6),
                Margin = new Padding(0, 0, Theme.Space3, 0)
            };
            _searchBox = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.CardBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.BodyFont
            };
            _searchBox.HandleCreated += (s, e) => SendMessage(_searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, placeholder);

            var clearBtn = new Label
            {
                Text = "\u00D7",
                Dock = DockStyle.Right,
                Width = 24,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.Font(13F),
                ForeColor = Theme.TextSecondary,
                Cursor = Cursors.Hand,
                Visible = false
            };
            clearBtn.Click += (s, e) => { _searchBox.Clear(); _searchBox.Focus(); };

            _searchBox.TextChanged += (s, e) =>
            {
                clearBtn.Visible = _searchBox.Text.Length > 0;
                var handler = SearchChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { _searchBox.Clear(); e.SuppressKeyPress = true; }
            };
            _searchBox.GotFocus += (s, e) => { _focused = true; _searchHolder.Invalidate(); };
            _searchBox.LostFocus += (s, e) => { _focused = false; _searchHolder.Invalidate(); };

            _searchHolder.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, _searchHolder.Width - 1, _searchHolder.Height - 1);
                using (var path = Theme.RoundedRect(rect, Theme.Radius))
                using (var pen = new Pen(_focused ? Theme.Accent : Theme.InputBorder, _focused ? 1.5F : 1F))
                    e.Graphics.DrawPath(pen, path);
                using (var iconPen = new Pen(_focused ? Theme.Accent : Theme.TextSecondary, 1.5F))
                {
                    int cy = _searchHolder.Height / 2;
                    e.Graphics.DrawEllipse(iconPen, 11, cy - 6, 10, 10);
                    e.Graphics.DrawLine(iconPen, 19, cy + 2, 23, cy + 6);
                }
            };

            _searchHolder.Controls.Add(_searchBox);
            _searchHolder.Controls.Add(clearBtn);

            _chipsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = false,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, 2, 0, 0),
                Margin = Padding.Empty
            };

            if (statusChips != null)
            {
                foreach (var chip in statusChips) AddChip(chip);
                if (_chips.Count > 0) SelectChip(_chips[0].Text, false);
            }

            layout.Controls.Add(_searchHolder, 0, 0);
            layout.Controls.Add(_chipsPanel, 1, 0);
            Controls.Add(layout);
        }

        private void AddChip(string text)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 32,
                MinimumSize = new Size(56, 32),
                Margin = new Padding(0, 0, Theme.Space2, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = Theme.SmallFont,
                Padding = new Padding(Theme.Space2, 0, Theme.Space2, 0)
            };
            btn.Click += (s, e) => SelectChip(((Button)s).Text, true);
            _chips.Add(btn);
            _chipsPanel.Controls.Add(btn);
        }

        public void SelectChip(string status, bool raiseEvent)
        {
            SelectedStatus = status;
            foreach (var chip in _chips)
            {
                bool active = string.Equals(chip.Text, status, StringComparison.OrdinalIgnoreCase);
                chip.BackColor = active ? Theme.Accent : Theme.CardBg;
                chip.ForeColor = active ? Theme.TextOnDark : Theme.TextSecondary;
                chip.FlatAppearance.BorderSize = active ? 0 : 1;
                chip.FlatAppearance.BorderColor = Theme.Border;
                chip.FlatAppearance.MouseOverBackColor = active ? Theme.AccentHover : Theme.RowHover;
                chip.Font = active ? Theme.SmallBoldFont : Theme.SmallFont;
            }
            if (raiseEvent)
            {
                var handler = StatusFilterChanged;
                if (handler != null) handler(this, status);
            }
        }

        public void FocusSearch()
        {
            _searchBox.Focus();
            _searchBox.SelectAll();
        }
    }

    /// <summary>
    /// Standardized flat DataGridView: no vertical lines, 44px rows, status pills, currency formatting,
    /// customer initials avatars, muted italic "Unassigned", em dash for empty dates, and ID tooltips.
    /// </summary>
    public sealed class StyledGrid : DataGridView
    {
        private static readonly Regex StatusColRegex = new Regex("status|tier|level|role|state|stock", RegexOptions.IgnoreCase);
        private static readonly Regex CurrencyColRegex = new Regex("amount|price|fee|total|cost|balance|sales|revenue", RegexOptions.IgnoreCase);
        private static readonly Regex CustomerColRegex = new Regex("customer", RegexOptions.IgnoreCase);
        private static readonly Regex TechColRegex = new Regex("technician|assigned", RegexOptions.IgnoreCase);
        private static readonly Regex IdColRegex = new Regex("request|number|code|sku|id$", RegexOptions.IgnoreCase);

        private int _hoverRow = -1;

        public Func<DataGridViewRow, bool> IsLowStockRow { get; set; }

        public StyledGrid()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            ReadOnly = true;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            MultiSelect = false;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            BackgroundColor = Theme.CardBg;
            BorderStyle = BorderStyle.None;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            GridColor = Theme.Border;
            EnableHeadersVisualStyles = false;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            ColumnHeadersHeight = 42;
            RowTemplate.Height = 46;

            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.PageBg,
                ForeColor = Theme.TextSecondary,
                SelectionBackColor = Theme.PageBg,
                SelectionForeColor = Theme.TextSecondary,
                Font = Theme.TableHeaderFont,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(Theme.Space3, 0, Theme.Space2, 0)
            };

            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.CardBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.BodyFont,
                SelectionBackColor = Theme.SelectionBg,
                SelectionForeColor = Theme.TextPrimary,
                Padding = new Padding(Theme.Space3, 0, Theme.Space2, 0)
            };

            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Theme.RowAlt,
                ForeColor = Theme.TextPrimary,
                SelectionBackColor = Theme.SelectionBg,
                SelectionForeColor = Theme.TextPrimary
            };

            CellMouseEnter += OnCellMouseEnter;
            MouseLeave += OnGridMouseLeave;
            RowPrePaint += OnRowPrePaint;
            CellFormatting += OnCellFormatting;
            CellPainting += OnCellPainting;
            CellToolTipTextNeeded += OnCellToolTipTextNeeded;
        }

        private void OnCellMouseEnter(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex == _hoverRow) return;
            int prev = _hoverRow;
            _hoverRow = e.RowIndex;
            if (prev >= 0 && prev < Rows.Count) InvalidateRow(prev);
            if (_hoverRow >= 0 && _hoverRow < Rows.Count) InvalidateRow(_hoverRow);
        }

        private void OnGridMouseLeave(object sender, EventArgs e)
        {
            if (_hoverRow < 0) return;
            int prev = _hoverRow;
            _hoverRow = -1;
            if (prev < Rows.Count) InvalidateRow(prev);
        }

        private void OnRowPrePaint(object sender, DataGridViewRowPrePaintEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= Rows.Count) return;
            var row = Rows[e.RowIndex];
            if (row.Selected) return;
            bool lowStock = IsLowStockRow != null && IsLowStockRow(row);
            if (lowStock)
                row.DefaultCellStyle.BackColor = e.RowIndex == _hoverRow ? Theme.PillDangerBg : Theme.DangerSoft;
            else
                row.DefaultCellStyle.BackColor = e.RowIndex == _hoverRow
                    ? Theme.RowHover
                    : (e.RowIndex % 2 == 1 ? Theme.RowAlt : Theme.CardBg);
        }

        private void OnCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = Columns[e.ColumnIndex];
            var header = col.HeaderText ?? col.Name ?? string.Empty;

            if (e.Value == null || e.Value == DBNull.Value ||
                (e.Value is string && string.IsNullOrWhiteSpace((string)e.Value)))
            {
                if (TechColRegex.IsMatch(header))
                {
                    e.Value = "Unassigned";
                    e.CellStyle.ForeColor = Theme.TextSecondary;
                    e.CellStyle.Font = Theme.BodyItalicFont;
                    e.FormattingApplied = true;
                    return;
                }
                if (col.ValueType == typeof(DateTime) || col.ValueType == typeof(DateTime?) ||
                    header.IndexOf("date", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    header.IndexOf("expected", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    e.Value = "\u2014"; // em dash
                    e.CellStyle.ForeColor = Theme.TextSecondary;
                    e.FormattingApplied = true;
                    return;
                }
            }

            if (e.Value is string && TechColRegex.IsMatch(header) &&
                string.Equals(((string)e.Value).Trim(), "Unassigned", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.ForeColor = Theme.TextSecondary;
                e.CellStyle.Font = Theme.BodyItalicFont;
            }
            else if (e.Value is decimal || e.Value is double || e.Value is float)
            {
                if (CurrencyColRegex.IsMatch(header))
                {
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    e.Value = Convert.ToDecimal(e.Value).ToString("C2", CultureInfo.CurrentCulture);
                    e.FormattingApplied = true;
                }
            }
            else if (e.Value is int || e.Value is long)
            {
                if (!header.EndsWith("ID", StringComparison.OrdinalIgnoreCase))
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            else if (e.Value is DateTime)
            {
                var dt = (DateTime)e.Value;
                e.Value = dt == DateTime.MinValue ? "\u2014" : dt.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);
                e.FormattingApplied = true;
            }
        }

        private void OnCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex == -1 && e.ColumnIndex >= 0)
            {
                e.Paint(e.ClipBounds, e.PaintParts);
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
                e.Handled = true;
                return;
            }
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            var header = Columns[e.ColumnIndex].HeaderText ?? string.Empty;
            var text = Convert.ToString(e.FormattedValue, CultureInfo.CurrentCulture) ?? string.Empty;

            // Status / tier pill with modern colored dot
            if (!string.IsNullOrWhiteSpace(text) && text.Length <= 26 && StatusColRegex.IsMatch(header))
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
                Color bg, fg;
                Theme.GetStatusPillColors(text, out bg, out fg);
                using (var font = Theme.SmallBoldFont)
                {
                    var sz = TextRenderer.MeasureText(e.Graphics, text, font);
                    int w = Math.Min(sz.Width + 28, e.CellBounds.Width - 16);
                    int h = 24;
                    var pill = new Rectangle(e.CellBounds.X + Theme.Space3, e.CellBounds.Y + (e.CellBounds.Height - h) / 2, Math.Max(46, w), h);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = Theme.RoundedRect(pill, h / 2))
                    using (var brush = new SolidBrush(bg))
                        e.Graphics.FillPath(brush, path);
                    using (var dotBrush = new SolidBrush(fg))
                        e.Graphics.FillEllipse(dotBrush, pill.X + 9, pill.Y + (h - 6) / 2, 6, 6);
                    var textRect = new Rectangle(pill.X + 18, pill.Y, Math.Max(10, pill.Width - 22), pill.Height);
                    TextRenderer.DrawText(e.Graphics, text, font, textRect, fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                e.Handled = true;
                return;
            }

            // Initials avatar beside customer names
            if (!string.IsNullOrWhiteSpace(text) && CustomerColRegex.IsMatch(header) &&
                !header.EndsWith("ID", StringComparison.OrdinalIgnoreCase))
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
                Color abg, afg;
                Theme.GetAvatarColors(text, out abg, out afg);
                int dia = 26;
                var circle = new Rectangle(e.CellBounds.X + Theme.Space3, e.CellBounds.Y + (e.CellBounds.Height - dia) / 2, dia, dia);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(abg))
                    e.Graphics.FillEllipse(brush, circle);
                using (var avFont = Theme.Font(8F, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, GetInitials(text), avFont, circle, afg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                var textRect = new Rectangle(circle.Right + Theme.Space2, e.CellBounds.Y, e.CellBounds.Width - (circle.Right - e.CellBounds.X) - Theme.Space3, e.CellBounds.Height);
                TextRenderer.DrawText(e.Graphics, text, e.CellStyle.Font ?? Theme.BodyFont, textRect, e.CellStyle.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                e.Handled = true;
                return;
            }

            // Paint normally without dotted focus rectangle
            e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.Focus);
            e.Handled = true;
        }

        private void OnCellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var header = Columns[e.ColumnIndex].HeaderText ?? string.Empty;
            var val = Convert.ToString(Rows[e.RowIndex].Cells[e.ColumnIndex].FormattedValue, CultureInfo.CurrentCulture);
            if (!string.IsNullOrEmpty(val) && (IdColRegex.IsMatch(header) || val.Length > 28))
                e.ToolTipText = val;
        }

        private static string GetInitials(string name)
        {
            var parts = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpperInvariant();
            return (parts[0][0].ToString() + parts[parts.Length - 1][0]).ToUpperInvariant();
        }
    }

    /// <summary>Centered empty state overlay with icon, heading, body, and optional CTA button.</summary>
    public sealed class EmptyState : UserControl
    {
        public EmptyState(string icon, string heading, string body, string actionText = null, EventHandler onAction = null)
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Theme.CardBg;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Theme.CardBg
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));

            var iconLbl = new Label
            {
                Text = icon,
                Font = Theme.Font(26F),
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, Theme.Space2)
            };
            var headLbl = new Label
            {
                Text = heading,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextPrimary,
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, Theme.Space1)
            };
            var bodyLbl = new Label
            {
                Text = body,
                Font = Theme.BodyFont,
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, Theme.Space3)
            };

            layout.Controls.Add(iconLbl, 0, 1);
            layout.Controls.Add(headLbl, 0, 2);
            layout.Controls.Add(bodyLbl, 0, 3);

            if (!string.IsNullOrWhiteSpace(actionText))
            {
                var btn = new Button { Text = actionText, AutoSize = true, MinimumSize = new Size(128, 36), Anchor = AnchorStyles.None };
                Theme.ApplyOutlineButton(btn);
                if (onAction != null) btn.Click += onAction;
                layout.Controls.Add(btn, 0, 4);
            }

            Controls.Add(layout);
        }
    }

    /// <summary>Standardized footer showing "Showing X of Y" and "N selected".</summary>
    public sealed class ListFooter : UserControl
    {
        private readonly Label _showing;
        private readonly Label _selected;

        public ListFooter()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Bottom;
            Height = 36;
            BackColor = Theme.CardBg;
            Padding = new Padding(Theme.Space4, 0, Theme.Space4, 0);

            _showing = new Label
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                Text = "Showing 0 of 0"
            };
            _selected = new Label
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                Text = "0 selected"
            };

            Controls.Add(_showing);
            Controls.Add(_selected);
        }

        public void UpdateCounts(int shown, int total, int selected)
        {
            _showing.Text = "Showing " + shown + " of " + total;
            _selected.Text = selected + " selected";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }

    /// <summary>Card container with 1px border and optional action toolbar for grids.</summary>
    public sealed class SurfaceCard : Panel
    {
        public SurfaceCard()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = Theme.CardBg;
            Padding = new Padding(1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Compact bottom preview bar for displaying details of the currently selected grid row.</summary>
    public sealed class DetailPreviewBar : UserControl
    {
        private readonly Label _heading;
        private readonly Label _body;

        public DetailPreviewBar(int height = 84)
        {
            DoubleBuffered = true;
            Dock = DockStyle.Bottom;
            Height = height;
            BackColor = Theme.PageBg;
            Padding = new Padding(Theme.Space4, Theme.Space2, Theme.Space4, Theme.Space2);

            _heading = new Label
            {
                Dock = DockStyle.Top,
                Height = 20,
                Font = Theme.SmallBoldFont,
                ForeColor = Theme.TextPrimary,
                Text = "Selection details"
            };
            _body = new Label
            {
                Dock = DockStyle.Fill,
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                Text = "Select a row above to preview its details."
            };

            Controls.Add(_body);
            Controls.Add(_heading);
        }

        public void SetContent(string heading, string body)
        {
            _heading.Text = heading ?? "Selection details";
            _body.Text = string.IsNullOrWhiteSpace(body) ? "Select a row above to preview its details." : body;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }
}
