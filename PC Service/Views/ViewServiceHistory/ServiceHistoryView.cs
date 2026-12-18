using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class ServiceHistoryView : ScreenBase
    {
        private readonly UserRole _role;
        private readonly ServiceHistoryController _controller = new ServiceHistoryController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statRequests;
        private readonly DateTimePicker _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly DateTimePicker _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly CheckBox _useDates = new CheckBox { Text = "Filter dates", AutoSize = true, Checked = false };
        private readonly ComboBox _cboDevice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly ComboBox _cboTech = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly DetailPreviewBar _preview = new DetailPreviewBar(84);
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnDetails;

        public ServiceHistoryView(UserRole role)
        {
            _role = role;
            _from.Value = DateTime.Today.AddMonths(-1);
            _to.Value = DateTime.Today;

            var header = new PageHeader(
                "Service history",
                role == UserRole.Technician
                    ? "Audit trail of work you performed and repair notes."
                    : "Complete repair audit trail for warranty lookup and technician accountability.");
            _btnDetails = header.AddSecondaryAction("View ticket", (s, e) => OpenRequestDetails());
            if (role == UserRole.Admin || role == UserRole.Manager)
            {
                header.AddSecondaryAction("Export CSV", (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "service-history"));
                header.AddSecondaryAction("Export PDF", (s, e) => ReportExporter.ExportReportToPdf(
                    FindForm(),
                    "Service History",
                    _useDates.Checked ? "Range: " + _from.Value.ToString("MMM d, yyyy") + " to " + _to.Value.ToString("MMM d, yyyy") : "All dates",
                    "Completed jobs: " + _statTotal.ValueText + "   |   Cancelled jobs: " + _statRequests.ValueText,
                    _grid));
            }

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Completed jobs", "0", Theme.Success);
            _statRequests = stats.AddCard("Cancelled jobs", "0", Theme.TextSecondary);

            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("Completed", true));
            _statRequests.SetClickAction((s, e) => _filterBar.SelectChip("Cancelled", true));

            var dateBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Theme.PageBg,
                WrapContents = false,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };
            _useDates.ForeColor = Theme.TextPrimary;
            _useDates.Padding = new Padding(0, 4, 8, 0);
            _useDates.CheckedChanged += (s, e) => { _from.Enabled = _useDates.Checked; _to.Enabled = _useDates.Checked; BindFiltered(); };
            _from.Enabled = false;
            _to.Enabled = false;
            _from.ValueChanged += (s, e) => { if (_useDates.Checked) BindFiltered(); };
            _to.ValueChanged += (s, e) => { if (_useDates.Checked) BindFiltered(); };
            dateBar.Controls.Add(_useDates);
            dateBar.Controls.Add(new Label { Text = "From", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(4, 6, 4, 0) });
            dateBar.Controls.Add(_from);
            dateBar.Controls.Add(new Label { Text = "To", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            dateBar.Controls.Add(_to);
            dateBar.Controls.Add(new Label { Text = "Device", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(14, 6, 4, 0) });
            Theme.ApplyInput(_cboDevice);
            _cboDevice.Items.Add("All devices");
            _cboDevice.SelectedIndex = 0;
            _cboDevice.SelectedIndexChanged += (s, e) => BindFiltered();
            dateBar.Controls.Add(_cboDevice);

            if (role != UserRole.Technician)
            {
                dateBar.Controls.Add(new Label { Text = "Technician", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(12, 6, 4, 0) });
                Theme.ApplyInput(_cboTech);
                _cboTech.Items.Add("All technicians");
                _cboTech.SelectedIndex = 0;
                _cboTech.SelectedIndexChanged += (s, e) => BindFiltered();
                dateBar.Controls.Add(_cboTech);
            }

            _filterBar = new FilterBar("Search request no., customer, device, technician, status...", new[] { "All", "Completed", "Cancelled" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _empty = new EmptyState("\u23F1", "No service history found", "Logged technician work entries will appear here for warranty and billing reference.");
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenRequestDetails(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_preview);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(dateBar);
            Controls.Add(stats);
            Controls.Add(header);

            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                await _controller.LoadAsync(_role);
                var prev = _cboDevice.SelectedItem as string;
                var devices = _controller.Items
                    .Select(x => (x.Device ?? string.Empty).Trim())
                    .Where(x => x.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x)
                    .ToList();
                _cboDevice.Items.Clear();
                _cboDevice.Items.Add("All devices");
                foreach (var d in devices) _cboDevice.Items.Add(d);
                _cboDevice.SelectedIndex = prev != null && _cboDevice.Items.Contains(prev) ? _cboDevice.Items.IndexOf(prev) : 0;

                if (_role != UserRole.Technician)
                {
                    var prevTech = _cboTech.SelectedItem as string;
                    var techs = _controller.Items
                        .Select(x => (x.TechnicianName ?? string.Empty).Trim())
                        .Where(x => x.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(x => x)
                        .ToList();
                    _cboTech.Items.Clear();
                    _cboTech.Items.Add("All technicians");
                    foreach (var t in techs) _cboTech.Items.Add(t);
                    _cboTech.SelectedIndex = prevTech != null && _cboTech.Items.Contains(prevTech) ? _cboTech.Items.IndexOf(prevTech) : 0;
                }
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Service history", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var filtered = _controller.Filter(
                _filterBar.SearchQuery,
                _useDates.Checked ? (DateTime?)_from.Value : null,
                _useDates.Checked ? (DateTime?)_to.Value : null,
                _cboDevice.SelectedItem as string,
                _role != UserRole.Technician ? _cboTech.SelectedItem as string : null,
                _filterBar.SelectedStatus);

            _statTotal.ValueText = _controller.Items.Count(x => string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase)).ToString();
            _statRequests.ValueText = _controller.Items.Count(x => string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToString();

            var rows = filtered.Select(x => new
            {
                Source = x,
                x.ServiceRequestId,
                RequestNo = string.IsNullOrWhiteSpace(x.RequestNumber) ? "#" + x.ServiceRequestId : x.RequestNumber,
                Customer = string.IsNullOrWhiteSpace(x.CustomerName) ? "\u2014" : x.CustomerName,
                Device = string.IsNullOrWhiteSpace(x.Device) ? "\u2014" : x.Device,
                Technician = x.TechnicianName,
                Status = string.IsNullOrWhiteSpace(x.Status) ? "Completed" : x.Status,
                WorkPerformed = x.Description,
                Date = x.PerformedDate
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["ServiceRequestId"] != null) _grid.Columns["ServiceRequestId"].Visible = false;
            if (_grid.Columns["RequestNo"] != null) _grid.Columns["RequestNo"].HeaderText = "Request no.";
            if (_grid.Columns["WorkPerformed"] != null) _grid.Columns["WorkPerformed"].HeaderText = "Work performed";
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private ServiceHistoryItem SelectedEntry
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as ServiceHistoryItem;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedEntry;
            bool has = item != null;
            _btnDetails.Enabled = has;
            if (item == null)
            {
                _preview.SetContent("Service log preview", "Select a work log entry to inspect device serial number, work performed, and remarks.");
            }
            else
            {
                var reqLabel = string.IsNullOrWhiteSpace(item.RequestNumber) ? "#" + item.ServiceRequestId : item.RequestNumber;
                _preview.SetContent(
                    reqLabel + "  \u2022  " + (item.CustomerName ?? "Customer") + "  \u2022  " + item.TechnicianName,
                    "Device: " + (string.IsNullOrWhiteSpace(item.Device) ? "\u2014" : item.Device) +
                    (string.IsNullOrWhiteSpace(item.SerialNumber) ? "" : "  |  SN: " + item.SerialNumber) +
                    "\r\nWork: " + item.Description +
                    (string.IsNullOrWhiteSpace(item.Remarks) ? "" : "  |  Notes: " + item.Remarks));
            }
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private void OpenRequestDetails()
        {
            var item = SelectedEntry;
            if (item == null || item.ServiceRequestId <= 0) return;
            using (var dlg = new ServiceRequestDetailsForm(item.ServiceRequestId))
                dlg.ShowDialog(FindForm());
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutDetails() { OpenRequestDetails(); }
    }

}
