using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class TechnicianAssignmentsViewForm : Form
    {
        // One row as shown in the grid (friendlier than the raw API model).
        private sealed class AssignmentRow
        {
            [Browsable(false)] public TechnicianAssignmentItem Source { get; set; }
            public string RequestNo { get; set; }
            public string Customer { get; set; }
            public string Technician { get; set; }
            public string Device { get; set; }
            public string Problem { get; set; }
            public string Status { get; set; }
            public DateTime? ExpectedBy { get; set; }
            public DateTime AssignedOn { get; set; }
            [Browsable(false)] public bool IsOpen { get; set; }
            [Browsable(false)] public bool IsOverdue { get; set; }
        }

        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly bool _isTechnician = CurrentSession.Role == UserRole.Technician;

        private readonly Button _update = new Button { Text = "Update Status", Size = new Size(125, 36) };
        private readonly Button _refresh = new Button { Text = "Refresh", Size = new Size(95, 36) };
        private readonly Label _detail = new Label();
        private readonly List<Button> _chips = new List<Button>();

        private List<AssignmentRow> _all = new List<AssignmentRow>();
        private string _filter = "All";

        public TechnicianAssignmentsViewForm()
        {
            _client = new ApiClient();
            Text = "View Assignments";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;

            // Toolbar
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(12, 10, 8, 4), BackColor = UiTheme.Surface };
            _update.Visible = _isTechnician;
            UiTheme.StylePrimary(_update); UiTheme.StyleSecondary(_refresh);
            _update.Click += async (s, e) => await UpdateSelectedStatusAsync();
            _refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { _update, _refresh });

            // Status filter chips
            var chips = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 6, 12, 4), BackColor = UiTheme.Canvas };
            foreach (var name in new[] { "All", "Assigned", "In Progress", "Completed", "Overdue" })
            {
                var chip = new Button { Text = name, Size = new Size(name.Length * 8 + 34, 32), Tag = "keep", Margin = new Padding(0, 0, 8, 0) };
                chip.Click += (s, e) => { _filter = ((Button)s).Text; ApplyFilter(); };
                _chips.Add(chip);
                chips.Controls.Add(chip);
            }

            // Detail panel (shows the full text of the selected assignment)
            var detailPanel = new Panel { Dock = DockStyle.Bottom, Height = 96, BackColor = UiTheme.Surface, Padding = new Padding(26, 10, 20, 8) };
            _detail.Dock = DockStyle.Fill;
            _detail.Font = UiTheme.Face(9.5F);
            _detail.ForeColor = UiTheme.Text;
            _detail.Text = "Select an assignment to see its details.";
            detailPanel.Controls.Add(_detail);
            detailPanel.Paint += (s, e) => { using (var p = new Pen(UiTheme.Border)) e.Graphics.DrawLine(p, 0, 0, detailPanel.Width, 0); };

            // Grid
            _grid.Dock = DockStyle.Fill;
            _grid.DataBindingComplete += (s, e) => ShapeColumns();
            _grid.CellFormatting += HighlightOverdue;
            _grid.SelectionChanged += (s, e) => OnSelectionChanged();

            // Order matters for docking: Fill first, header last (= top-most).
            Controls.Add(_grid);
            Controls.Add(detailPanel);
            Controls.Add(chips);
            Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Assignments", _isTechnician
                ? "Review your assigned repairs and update progress."
                : "Review technician workloads and assigned service requests."));

            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
            RefreshChips();
        }

        // ---------- data ----------
        private async Task LoadAsync()
        {
            try
            {
                var path = _client.CompanyPath + "technician-assignments";
                if (_isTechnician) path += "?technicianId=" + CurrentSession.UserId;
                var items = await _client.GetAsync<List<TechnicianAssignmentItem>>(path) ?? new List<TechnicianAssignmentItem>();
                _all = items.Select(ToRow).OrderByDescending(r => r.IsOverdue).ThenByDescending(r => r.AssignedOn).ToList();
                ApplyFilter();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Technician Assignments", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool IsDone(string status)
        {
            var s = (status ?? "").ToLowerInvariant();
            return s.Contains("complete") || s.Contains("cancel") || s.Contains("released") || s.Contains("closed");
        }

        private static AssignmentRow ToRow(TechnicianAssignmentItem x)
        {
            var open = !IsDone(x.Status);
            return new AssignmentRow
            {
                Source = x,
                RequestNo = x.RequestNumber,
                Customer = x.CustomerName,
                Technician = x.TechnicianName,
                Device = string.Join(" ", new[] { x.DeviceBrand, x.DeviceModel }.Where(t => !string.IsNullOrWhiteSpace(t))) +
                         (string.IsNullOrWhiteSpace(x.DeviceType) ? "" : " (" + x.DeviceType + ")"),
                Problem = x.ProblemDescription,
                Status = x.Status,
                ExpectedBy = x.ExpectedCompletionDate,
                AssignedOn = x.AssignedDate,
                IsOpen = open,
                IsOverdue = open && x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.Date < DateTime.Today
            };
        }

        private static bool IsInProgress(AssignmentRow r)
        {
            return (r.Status ?? "").ToLowerInvariant().Contains("progress");
        }

        private void ApplyFilter()
        {
            IEnumerable<AssignmentRow> rows = _all;
            switch (_filter)
            {
                case "Assigned": rows = _all.Where(r => r.IsOpen && !IsInProgress(r)); break;
                case "In Progress": rows = _all.Where(IsInProgress); break;
                case "Completed": rows = _all.Where(r => !r.IsOpen); break;
                case "Overdue": rows = _all.Where(r => r.IsOverdue); break;
            }
            _grid.DataSource = rows.ToList();
            RefreshChips();
            OnSelectionChanged();
        }

        // ---------- look & feel ----------
        private void RefreshChips()
        {
            foreach (var chip in _chips)
            {
                bool on = chip.Text == _filter;
                chip.FlatStyle = FlatStyle.Flat;
                chip.UseVisualStyleBackColor = false;
                chip.Cursor = Cursors.Hand;
                chip.Font = UiTheme.Face(9F, on ? FontStyle.Bold : FontStyle.Regular);
                chip.BackColor = on ? UiTheme.Blue : UiTheme.Surface;
                chip.ForeColor = on ? Color.White : UiTheme.Text;
                chip.FlatAppearance.BorderColor = on ? UiTheme.Blue : Color.FromArgb(203, 213, 225);
                chip.FlatAppearance.MouseOverBackColor = on ? UiTheme.BlueHover : Color.FromArgb(241, 245, 249);
            }
        }

        private void ShapeColumns()
        {
            if (_grid.Columns.Count == 0) return;
            if (_isTechnician && _grid.Columns["Technician"] != null) _grid.Columns["Technician"].Visible = false;
            Fill("RequestNo", "Request No.", 11); Fill("Customer", "Customer", 15); Fill("Technician", "Technician", 12);
            Fill("Device", "Device", 18); Fill("Problem", "Problem", 24); Fill("Status", "Status", 12);
            Fill("ExpectedBy", "Expected By", 12); Fill("AssignedOn", "Assigned On", 12);
        }

        private void Fill(string name, string header, float weight)
        {
            var column = _grid.Columns[name];
            if (column == null) return;
            column.HeaderText = header;
            column.FillWeight = weight;
        }

        private void HighlightOverdue(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            var row = _grid.Rows[e.RowIndex].DataBoundItem as AssignmentRow;
            if (row == null || !row.IsOverdue) return;
            e.CellStyle.BackColor = Color.FromArgb(254, 247, 247);
            if (_grid.Columns[e.ColumnIndex].Name == "ExpectedBy")
            {
                e.CellStyle.ForeColor = UiTheme.Danger;
                e.CellStyle.Font = UiTheme.Face(9.5F, FontStyle.Bold);
            }
        }

        // ---------- selection ----------
        private AssignmentRow Selected()
        {
            return _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as AssignmentRow;
        }

        private void OnSelectionChanged()
        {
            var row = Selected();
            // Finished jobs cannot be edited.
            _update.Enabled = row != null && row.IsOpen;
            if (row == null) { _detail.Text = "Select an assignment to see its details."; return; }

            var s = row.Source;
            _detail.Text =
                row.RequestNo + "  -  " + row.Customer + "  -  " + row.Device + "\r\n" +
                "Problem: " + (string.IsNullOrWhiteSpace(row.Problem) ? "(none given)" : row.Problem) + "\r\n" +
                (string.IsNullOrWhiteSpace(s.Remarks) ? "" : "Remarks: " + s.Remarks + "\r\n") +
                (row.IsOverdue ? "This job is past its expected completion date." : "");
        }

        private async Task UpdateSelectedStatusAsync()
        {
            var row = Selected();
            if (row == null) { MessageBox.Show(this, "Select an assignment first.", "Assignments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new UpdateServiceStatusForm(row.Source.ServiceRequestId, CurrentSession.UserId, row.Source.Status))
                if (form.ShowDialog(this) == DialogResult.OK) await LoadAsync();
        }

    }
}