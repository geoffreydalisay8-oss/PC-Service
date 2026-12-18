using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PCServicesSystem
{
    /// <summary>
    /// Central design system. Every module is themed through here, so a visual change
    /// is made once. Forms are themed automatically (see ThemeOpenForms) - no per-form code needed.
    /// </summary>
    internal static class UiTheme
    {
        // ---- Palette (delegated to Theme.cs) ----------------------------------------
        internal static readonly Color Navy = Theme.SidebarBg;
        internal static readonly Color Blue = Theme.Accent;
        internal static readonly Color BlueHover = Theme.AccentHover;
        internal static readonly Color BluePressed = Theme.AccentPressed;
        internal static readonly Color BlueSoft = Theme.SelectionBg;
        internal static readonly Color Canvas = Theme.PageBg;
        internal static readonly Color Surface = Theme.CardBg;
        internal static readonly Color Border = Theme.Border;
        internal static readonly Color Text = Theme.TextPrimary;
        internal static readonly Color Muted = Theme.TextSecondary;
        internal static readonly Color Success = Theme.Success;
        internal static readonly Color Warning = Theme.Warning;
        internal static readonly Color Danger = Theme.Danger;

        // ---- Typography ---------------------------------------------------------------
        private static string _family;

        /// <summary>First installed font from the preferred list (Inter is not on most PCs).</summary>
        internal static string FontFamily
        {
            get
            {
                if (_family != null) return _family;
                using (var installed = new InstalledFontCollection())
                {
                    foreach (var wanted in new[] { "Segoe UI Variable Text", "Segoe UI", "Inter" })
                        foreach (var f in installed.Families)
                            if (string.Equals(f.Name, wanted, StringComparison.OrdinalIgnoreCase))
                                return _family = f.Name;
                }
                return _family = "Microsoft Sans Serif";
            }
        }

        internal static Font Face(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(FontFamily, size, style);
        }

        // ---- Automatic theming of every form -----------------------------------------
        private static readonly ConditionalWeakTable<Form, object> Themed = new ConditionalWeakTable<Form, object>();

        /// <summary>Call once at startup. Themes any form (modules AND dialogs) the first time it is shown.</summary>
        internal static void Install()
        {
            Application.Idle += (s, e) => ThemeOpenForms();
        }

        private static void ThemeOpenForms()
        {
            foreach (Form form in Application.OpenForms)
            {
                object marker;
                if (Themed.TryGetValue(form, out marker) || !form.Visible) continue;
                // The shell and login forms manage their own layout/theming.
                if (form.GetType().Name == "DashboardForm" || form.GetType().Name == "MainShell" || form.GetType().Name == "LoginForm") { Themed.Add(form, new object()); continue; }
                ApplyForm(form);
            }
        }

        internal static void ApplyForm(Form form)
        {
            object marker;
            if (Themed.TryGetValue(form, out marker)) return;
            Themed.Add(form, new object());

            form.SuspendLayout();
            form.BackColor = Canvas;
            form.Font = Face(9.5F);
            if (form.FormBorderStyle == FormBorderStyle.Sizable || form.FormBorderStyle == FormBorderStyle.FixedDialog)
                form.StartPosition = FormStartPosition.CenterParent;
            Walk(form);
            form.ResumeLayout(true);
        }

        private static void Walk(Control control)
        {
            var button = control as Button;
            var grid = control as DataGridView;
            var text = control as TextBox;
            var combo = control as ComboBox;
            var toolbar = control as FlowLayoutPanel;
            var label = control as Label;

            if (grid != null) { StyleGrid(grid); AttachSearch(grid); return; }
            if (button != null) StyleAutoButton(button);
            else if (text != null) StyleInput(text);
            else if (combo != null) StyleInput(combo);
            else if (toolbar != null && toolbar.Dock == DockStyle.Top) StyleToolbar(toolbar);
            else if (label != null && label.Dock == DockStyle.Bottom) StyleStatusBar(label);
            else if (!(control is Panel) || control.Font.FontFamily.Name != FontFamily)
                control.Font = new Font(FontFamily, control.Font.Size, control.Font.Style);

            // Panels/tabs sitting on the white card background keep their colour; plain labels follow.
            foreach (Control child in control.Controls) Walk(child);
        }

        private static void StyleToolbar(FlowLayoutPanel toolbar)
        {
            if (toolbar.Tag as string == "themed") return;
            toolbar.Tag = "themed";
            toolbar.BackColor = Surface;
            toolbar.Padding = new Padding(16, 10, 16, 8);
            if (toolbar.Height < 56) toolbar.Height = 56;
            toolbar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 0, toolbar.Height - 1, toolbar.Width, toolbar.Height - 1);
            };
        }

        private static void StyleStatusBar(Label status)
        {
            if (status.Tag as string == "themed") return;
            status.Tag = "themed";
            status.BackColor = Surface;
            status.ForeColor = Muted;
            status.Font = Face(8.75F);
            status.Padding = new Padding(16, 6, 16, 0);
            if (status.Height < 32) status.Height = 32;
            status.Paint += (s, e) =>
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 0, 0, status.Width, 0);
            };
        }

        private static readonly Regex PrimaryText = new Regex(@"^\W*(add|new|save|create|record|assign|receive|pay|submit|ok|sign in|log ?in|enroll|confirm|apply|update)\b", RegexOptions.IgnoreCase);
        private static readonly Regex DangerText = new Regex(@"\b(delete|remove|deactivate|cancel request|void)\b", RegexOptions.IgnoreCase);

        private static void StyleAutoButton(Button b)
        {
            if (b.Tag as string == "keep") return;
            if (DangerText.IsMatch(b.Text)) StyleDanger(b);
            else if (PrimaryText.IsMatch(b.Text) || b.DialogResult == DialogResult.OK) StylePrimary(b);
            else StyleSecondary(b);
            if (b.Height < 34) b.Height = 34;
        }

        // ---- Buttons ----------------------------------------------------------------
        internal static void StylePrimary(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Blue;
            button.ForeColor = Color.White;
            button.Font = Face(9.5F, FontStyle.Bold);
            button.Padding = new Padding(10, 2, 10, 2);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = BlueHover;
            button.FlatAppearance.MouseDownBackColor = BluePressed;
        }

        internal static void StyleSecondary(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            button.BackColor = Surface;
            button.ForeColor = Text;
            button.Font = Face(9.5F);
            button.Padding = new Padding(10, 2, 10, 2);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(226, 232, 240);
        }

        internal static void StyleDanger(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(254, 202, 202);
            button.BackColor = Color.FromArgb(254, 242, 242);
            button.ForeColor = Danger;
            button.Font = Face(9.5F, FontStyle.Bold);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(254, 226, 226);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(252, 165, 165);
        }

        // ---- Inputs -----------------------------------------------------------------
        internal static void StyleInput(TextBox input)
        {
            input.BorderStyle = BorderStyle.FixedSingle;
            input.BackColor = Surface;
            input.ForeColor = Text;
            input.Font = Face(10F);
            input.Padding = new Padding(8, 4, 8, 4);
        }

        internal static void StyleInput(ComboBox input)
        {
            input.FlatStyle = FlatStyle.Flat;
            input.BackColor = Surface;
            input.ForeColor = Text;
            input.Font = Face(10F);
        }

        // ---- Page header ------------------------------------------------------------
        internal static Panel CreatePageHeader(string titleText, string subtitleText)
        {
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Surface,
                Padding = new Padding(26, 14, 20, 10)
            };
            header.Controls.Add(new Label
            {
                Text = titleText,
                Location = new Point(26, 12),
                Size = new Size(900, 34),
                Font = Face(18F, FontStyle.Bold),
                ForeColor = Text
            });
            header.Controls.Add(new Label
            {
                Text = subtitleText,
                Location = new Point(28, 48),
                Size = new Size(900, 24),
                Font = Face(9.5F),
                ForeColor = Muted
            });
            header.Paint += (s, e) =>
            {
                using (var accent = new SolidBrush(Blue)) e.Graphics.FillRectangle(accent, 0, 0, 4, header.Height);
                using (var line = new Pen(Border)) e.Graphics.DrawLine(line, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            return header;
        }

        // ---- Data grid ----------------------------------------------------------------
        internal static void StyleGrid(DataGridView grid)
        {
            if (grid.Tag as string == "themed") return;
            grid.Tag = "themed";

            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BackgroundColor = Surface;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(241, 245, 249);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 42;
            grid.RowTemplate.Height = 44;
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = Muted,
                SelectionBackColor = Color.FromArgb(248, 250, 252),
                SelectionForeColor = Muted,
                Font = Face(8.5F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 6, 0)
            };
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Surface,
                ForeColor = Text,
                Font = Face(9.5F),
                SelectionBackColor = BlueSoft,
                SelectionForeColor = Text,
                Padding = new Padding(10, 0, 6, 0)
            };
            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(250, 251, 253),
                ForeColor = Text,
                SelectionBackColor = BlueSoft,
                SelectionForeColor = Text
            };

            // Smooth scrolling: DataGridView double buffering is protected, so use reflection.
            typeof(DataGridView).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(grid, true, null);

            var hoverRow = -1;
            grid.DataBindingComplete += (s, e) => TidyColumns(grid);
            grid.CellPainting += PaintBadgeCell;
            grid.CellFormatting += FormatCell;
            grid.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex == hoverRow) return;
                var prev = hoverRow;
                hoverRow = e.RowIndex;
                if (prev >= 0 && prev < grid.Rows.Count) grid.InvalidateRow(prev);
                if (hoverRow >= 0 && hoverRow < grid.Rows.Count) grid.InvalidateRow(hoverRow);
            };
            grid.MouseLeave += (s, e) =>
            {
                if (hoverRow < 0) return;
                var prev = hoverRow;
                hoverRow = -1;
                if (prev < grid.Rows.Count) grid.InvalidateRow(prev);
            };
            grid.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
                var row = grid.Rows[e.RowIndex];
                if (row.Selected) return;
                row.DefaultCellStyle.BackColor = e.RowIndex == hoverRow
                    ? Color.FromArgb(241, 245, 249)
                    : (e.RowIndex % 2 == 1 ? Color.FromArgb(250, 251, 253) : Surface);
            };
            AttachEmptyState(grid);
        }

        // ---- Readable column headers; technical ID columns hidden -----------------------------
        private static readonly Dictionary<string, string> HeaderNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "RequestNumber", "Request No." }, { "CustomerName", "Customer" }, { "TechnicianName", "Technician" },
            { "ProblemDescription", "Problem" }, { "ExpectedCompletionDate", "Expected By" },
            { "AssignedDate", "Assigned On" }, { "QuantityInStock", "In Stock" }, { "ReorderLevel", "Reorder At" }
        };

        private static void TidyColumns(DataGridView grid)
        {
            if (grid.Tag as string == "showids") return;
            var visible = 0;
            foreach (DataGridViewColumn c in grid.Columns) if (c.Visible) visible++;
            foreach (DataGridViewColumn column in grid.Columns)
            {
                var key = string.IsNullOrEmpty(column.DataPropertyName) ? column.Name : column.DataPropertyName;
                if (!key.Contains(" ") && column.HeaderText == column.Name || column.HeaderText == key)
                {
                    string nice;
                    column.HeaderText = HeaderNames.TryGetValue(key, out nice)
                        ? nice : Regex.Replace(key, "(?<=[a-z0-9])(?=[A-Z])", " ");
                }
                // Hide *Id columns, but never if that would leave the grid nearly empty.
                if (column.Visible && Regex.IsMatch(key, "[a-z]Id$") && visible > 3) { column.Visible = false; visible--; }
            }
        }

        private static void FormatCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            var grid = (DataGridView)sender;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            // Right-align money / counts so columns of numbers line up.
            if (e.Value is decimal || e.Value is double || e.Value is float || e.Value is int || e.Value is long)
            {
                var name = grid.Columns[e.ColumnIndex].HeaderText;
                if (!name.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                if (e.Value is decimal && Regex.IsMatch(name, "amount|price|fee|total|cost|balance|paid", RegexOptions.IgnoreCase))
                {
                    e.Value = ((decimal)e.Value).ToString("N2", CultureInfo.CurrentCulture);
                    e.FormattingApplied = true;
                }
            }
            else if (e.Value is DateTime)
            {
                var when = (DateTime)e.Value;
                e.Value = when.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);
                e.FormattingApplied = true;
                if (when.TimeOfDay != TimeSpan.Zero)
                    grid.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText = when.ToString("f", CultureInfo.CurrentCulture);
            }
        }

        // ---- Status badges ----------------------------------------------------------
        private static readonly Regex BadgeColumn = new Regex("status|priority|role|state", RegexOptions.IgnoreCase);

        internal static void GetBadgeColors(string value, out Color back, out Color fore)
        {
            var v = value.ToLowerInvariant();
            if (Regex.IsMatch(v, "complete|paid|active|approved|resolved|done|released|received|enrolled|success|available|admin"))
            { back = Color.FromArgb(220, 252, 231); fore = Color.FromArgb(21, 128, 61); }
            else if (Regex.IsMatch(v, "cancel|inactive|fail|reject|overdue|unpaid|declined|void|out of|low|urgent|high"))
            { back = Color.FromArgb(254, 226, 226); fore = Color.FromArgb(185, 28, 28); }
            else if (Regex.IsMatch(v, "pending|new|open|await|waiting|hold|submitted|partial|normal|medium|received"))
            { back = Color.FromArgb(254, 243, 199); fore = Color.FromArgb(180, 83, 9); }
            else if (Regex.IsMatch(v, "progress|assign|diagnos|repair|processing|ongoing|technician|staff"))
            { back = Color.FromArgb(219, 234, 254); fore = Color.FromArgb(29, 78, 216); }
            else
            { back = Color.FromArgb(241, 245, 249); fore = Color.FromArgb(71, 85, 105); }
        }

        private static void PaintBadgeCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            var grid = (DataGridView)sender;
            if (e.RowIndex == -1 && e.ColumnIndex >= 0)
            {
                e.Paint(e.ClipBounds, e.PaintParts);
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
                e.Handled = true;
                return;
            }
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var value = e.FormattedValue as string;
            bool badge = !string.IsNullOrWhiteSpace(value) && value.Length <= 28
                && BadgeColumn.IsMatch(grid.Columns[e.ColumnIndex].HeaderText);
            if (!badge)
            {
                // Paint normally, minus the dotted focus box that made single cells look "boxed".
                e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.Focus);
                e.Handled = true;
                return;
            }

            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
            Color back, fore;
            GetBadgeColors(value, out back, out fore);

            using (var font = Face(8.5F, FontStyle.Bold))
            {
                var size = TextRenderer.MeasureText(e.Graphics, value, font);
                int w = size.Width + 20, h = 24;
                var pill = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + (e.CellBounds.Height - h) / 2, Math.Min(w, e.CellBounds.Width - 14), h);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedRect(pill, h / 2))
                using (var brush = new SolidBrush(back))
                    e.Graphics.FillPath(brush, path);
                TextRenderer.DrawText(e.Graphics, value, font, pill, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            e.Handled = true;
        }

        internal static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ---- Empty state ----------------------------------------------------------------
        private static void AttachEmptyState(DataGridView grid)
        {
            var empty = new Label
            {
                Text = "Nothing to show yet",
                ForeColor = Muted,
                Font = Face(10.5F),
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Visible = false
            };
            grid.Controls.Add(empty);
            Action update = () =>
            {
                bool any = false;
                foreach (DataGridViewRow r in grid.Rows) if (r.Visible) { any = true; break; }
                empty.Text = SearchActive(grid) ? "No matches for your search" : "Nothing to show yet";
                empty.Visible = !any && grid.Columns.Count > 0;
                empty.Top = grid.ColumnHeadersHeight;
                empty.Height = Math.Max(60, grid.Height - grid.ColumnHeadersHeight);
            };
            grid.DataBindingComplete += (s, e) => update();
            grid.RowsAdded += (s, e) => update();
            grid.RowsRemoved += (s, e) => update();
            grid.SizeChanged += (s, e) => update();
            grid.Disposed += (s, e) => empty.Dispose();
            grid.Tag = "themed";
            SearchChanged[grid] = update;
            grid.Disposed += (s, e) => SearchChanged.Remove(grid);
        }

        // ---- Search box (auto-added above every full-page grid) ---------------------------
        private static readonly Dictionary<DataGridView, Action> SearchChanged = new Dictionary<DataGridView, Action>();
        private static readonly Dictionary<DataGridView, TextBox> SearchBoxes = new Dictionary<DataGridView, TextBox>();

        private static bool SearchActive(DataGridView grid)
        {
            TextBox box;
            return SearchBoxes.TryGetValue(grid, out box) && box.Text.Trim().Length > 0;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        internal static void AttachSearch(DataGridView grid)
        {
            if (grid.Dock != DockStyle.Fill || grid.Parent == null || SearchBoxes.ContainsKey(grid)) return;

            var parent = grid.Parent;
            var bar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Surface, Padding = new Padding(16, 9, 16, 8) };
            var holder = new Panel { Dock = DockStyle.Left, Width = 360, BackColor = Canvas, Padding = new Padding(32, 6, 6, 4) };
            var box = new TextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Canvas, Font = Face(10F), ForeColor = Text };
            box.HandleCreated += (s, e) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search this list...");
            var focused = false;
            holder.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var borderCol = focused ? Blue : Color.FromArgb(203, 213, 225);
                using (var pen = new Pen(borderCol, focused ? 1.5f : 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, holder.Width - 1, holder.Height - 1);
                // Draw clean magnifying glass icon on the left
                using (var iconPen = new Pen(focused ? Blue : Muted, 1.6f))
                {
                    int cy = holder.Height / 2;
                    e.Graphics.DrawEllipse(iconPen, 10, cy - 6, 10, 10);
                    e.Graphics.DrawLine(iconPen, 18, cy + 2, 22, cy + 6);
                }
            };
            box.GotFocus += (s, e) => { focused = true; holder.BackColor = Surface; box.BackColor = Surface; holder.Invalidate(); };
            box.LostFocus += (s, e) => { focused = false; holder.BackColor = Canvas; box.BackColor = Canvas; holder.Invalidate(); };
            // Small "x" inside the search box to clear it (Esc does the same).
            var clear = new Label
            {
                Text = "\u00D7",
                Dock = DockStyle.Right,
                Width = 26,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Face(13F),
                ForeColor = Muted,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand,
                Visible = false
            };
            clear.Click += (s, e) => { box.Clear(); box.Focus(); };
            box.TextChanged += (s, e) => clear.Visible = box.Text.Length > 0;
            box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { box.Clear(); e.SuppressKeyPress = true; } };
            holder.Controls.Add(box);
            holder.Controls.Add(clear);
            bar.Controls.Add(holder);
            var count = new Label { Dock = DockStyle.Right, Width = 160, TextAlign = ContentAlignment.MiddleRight, ForeColor = Muted, Font = Face(9F) };
            bar.Controls.Add(count);
            bar.Paint += (s, e) => { using (var p = new Pen(Border)) e.Graphics.DrawLine(p, 0, bar.Height - 1, bar.Width, bar.Height - 1); };

            parent.Controls.Add(bar);
            // Dock order: higher index docks first. Sit directly under any existing toolbar, above the grid.
            parent.Controls.SetChildIndex(bar, parent.Controls.GetChildIndex(grid) + 1);

            SearchBoxes[grid] = box;
            Action apply = () => ApplyFilter(grid, box.Text.Trim(), count);
            box.TextChanged += (s, e) => apply();
            grid.DataBindingComplete += (s, e) => apply();
            grid.Disposed += (s, e) => { SearchBoxes.Remove(grid); SearchChanged.Remove(grid); };
        }

        private static void ApplyFilter(DataGridView grid, string query, Label count)
        {
            CurrencyManager manager = null;
            if (grid.DataSource != null && grid.BindingContext != null)
                manager = grid.BindingContext[grid.DataSource, grid.DataMember] as CurrencyManager;

            grid.SuspendLayout();
            if (manager != null) manager.SuspendBinding(); // a bound row cannot be hidden while it is "current"
            int shown = 0;
            foreach (DataGridViewRow row in grid.Rows)
            {
                bool match = query.Length == 0;
                if (!match)
                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        var text = Convert.ToString(cell.FormattedValue, CultureInfo.CurrentCulture);
                        if (text != null && text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0) { match = true; break; }
                    }
                if (row.Visible != match) row.Visible = match;
                if (match) shown++;
            }
            if (manager != null) manager.ResumeBinding();
            grid.ResumeLayout();

            count.Text = grid.Rows.Count == 0 ? "" : (query.Length == 0 ? grid.Rows.Count + (grid.Rows.Count == 1 ? " record" : " records") : shown + " of " + grid.Rows.Count);
            Action refresh;
            if (SearchChanged.TryGetValue(grid, out refresh)) refresh();
        }
    }

    /// <summary>Small KPI tile: big number + label + coloured accent. Reusable in any module.</summary>
    internal sealed class StatCard : Panel
    {
        private readonly Label _value = new Label();
        private readonly Label _caption = new Label();
        private readonly Color _accent;

        internal StatCard(string caption, Color accent)
        {
            _accent = accent;
            Size = new Size(200, 78);
            Margin = new Padding(0, 0, 12, 0);
            BackColor = UiTheme.Surface;
            DoubleBuffered = true;

            _value.Text = "0";
            _value.Font = UiTheme.Face(20F, FontStyle.Bold);
            _value.ForeColor = UiTheme.Text;
            _value.AutoSize = false;
            _value.SetBounds(18, 8, 170, 38);

            _caption.Text = caption;
            _caption.Font = UiTheme.Face(9F);
            _caption.ForeColor = UiTheme.Muted;
            _caption.AutoSize = false;
            _caption.SetBounds(18, 46, 170, 22);

            Controls.Add(_value);
            Controls.Add(_caption);
        }

        internal int Value { set { _value.Text = value.ToString(System.Globalization.CultureInfo.CurrentCulture); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var border = new Pen(UiTheme.Border))
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            using (var accent = new SolidBrush(_accent))
                e.Graphics.FillRectangle(accent, 0, 0, 4, Height);
        }
    }
}