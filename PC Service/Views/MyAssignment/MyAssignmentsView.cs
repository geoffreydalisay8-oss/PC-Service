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
    public sealed class MyAssignmentsView : ScreenBase
    {
        private readonly AssignmentsController _controller = new AssignmentsController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statProgress;
        private readonly StatCardTile _statOverdue;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnStart;
        private readonly Button _btnNotes;
        private readonly Button _btnDetails;
        private readonly PageHeader _header;

        public MyAssignmentsView()
        {
            _header = new PageHeader(
                "My assignments",
                "Manage your assigned jobs, add repair notes, and mark Ready for Pickup when repair is finished.",
                "Mark ready for pickup",
                async (s, e) => await QuickTransitionAsync("Ready for Pickup"));
            _btnStart = _header.AddSecondaryAction("Start job", async (s, e) => await QuickTransitionAsync("In Progress"));
            _btnNotes = _header.AddSecondaryAction("Add repair notes", async (s, e) => await LogWorkAsync());
            _btnDetails = _header.AddSecondaryAction("View details", (s, e) => OpenDetails());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Assigned to me", "0", Theme.Accent);
            _statProgress = stats.AddCard("In progress", "0", Theme.PillProgressFg);
            _statOverdue = stats.AddCard("Due / overdue", "0", Theme.Danger);

            _filterBar = new FilterBar(
                "Search request #, device, issue...",
                new[] { "Active", "Pending", "In Progress", "On Hold", "Ready for Pickup", "Overdue" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("Active", true));
            _statProgress.SetClickAction((s, e) => _filterBar.SelectChip("In Progress", true));
            _statOverdue.SetClickAction((s, e) => _filterBar.SelectChip("Overdue", true));

            _empty = new EmptyState("\u2611", "No active assignments", "Completed and cancelled jobs move automatically to Service history.");
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenDetails(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(_header);

            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                var items = await _controller.LoadAsync(CurrentSession.UserId);
                _statTotal.ValueText = items.Count(x =>
                    !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToString();
                _statProgress.ValueText = items.Count(x => string.Equals(x.Status, "In Progress", StringComparison.OrdinalIgnoreCase)).ToString();
                _statOverdue.ValueText = items.Count(x =>
                    x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date <= DateTime.Today &&
                    !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "My assignments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static string GetPriority(DateTime? targetDate, string status)
        {
            if (string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                return "Closed";
            if (!targetDate.HasValue) return "Normal";
            var days = (targetDate.Value.ToLocalTime().Date - DateTime.Today).TotalDays;
            if (days <= 0) return "Urgent";
            if (days <= 2) return "High";
            return "Normal";
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus)
                .OrderBy(x => x.ExpectedCompletionDate ?? DateTime.MaxValue)
                .Select(x => new
                {
                    Source = x,
                    RequestNo = x.RequestNumber,
                    Device = (x.DeviceType + " " + x.DeviceBrand + " " + x.DeviceModel).Trim(),
                    Issue = x.ProblemDescription,
                    Priority = GetPriority(x.ExpectedCompletionDate, x.Status),
                    TargetDate = x.ExpectedCompletionDate,
                    Status = x.Status
                }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["RequestNo"] != null) _grid.Columns["RequestNo"].HeaderText = "Request #";
            if (_grid.Columns["TargetDate"] != null) _grid.Columns["TargetDate"].HeaderText = "Target date";

            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private TechnicianAssignmentItem SelectedAssignment
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as TechnicianAssignmentItem;
            }
        }

        private void UpdateSelectionState()
        {
            var item = SelectedAssignment;
            bool has = item != null;
            bool isClosed = has && (string.Equals(item.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(item.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
            bool isInProgress = has && string.Equals(item.Status, "In Progress", StringComparison.OrdinalIgnoreCase);
            bool isReady = has && string.Equals(item.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase);
            bool canStart = has && !isClosed && !isInProgress && !isReady;

            if (_header.PrimaryButton != null) _header.PrimaryButton.Enabled = isInProgress;
            _btnStart.Enabled = canStart;
            _btnNotes.Enabled = has && !isClosed;
            _btnDetails.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task QuickTransitionAsync(string targetStatus)
        {
            var item = SelectedAssignment;
            if (item == null) return;
            bool isReadyTarget = string.Equals(targetStatus, "Ready for Pickup", StringComparison.OrdinalIgnoreCase);
            if (isReadyTarget)
            {
                if (!ConfirmDialog.Show(
                    FindForm(),
                    "Mark ready for pickup",
                    "Mark " + item.RequestNumber + " as Ready for Pickup? Staff will collect payment and release the device to complete it.",
                    "Mark ready for pickup"))
                    return;
            }
            try
            {
                await _controller.QuickUpdateStatusAsync(
                    item.ServiceRequestId,
                    targetStatus,
                    isReadyTarget
                        ? "Repair finished by technician — Ready for Pickup"
                        : "Technician started repair job");
                await LoadScreenAsync();
                if (isReadyTarget)
                    ToastNotification.Show(FindForm(), item.RequestNumber + " marked Ready for Pickup — sent to Staff for payment & release.");
                else
                    ToastNotification.Show(FindForm(), item.RequestNumber + " started (In Progress).");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "My assignments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task LogWorkAsync()
        {
            var item = SelectedAssignment;
            if (item == null) return;
            using (var dlg = new ServiceWorkEntryForm(item.ServiceRequestId, CurrentSession.UserId))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Repair notes added to " + item.RequestNumber + ".");
                }
            }
        }

        private void OpenDetails()
        {
            var item = SelectedAssignment;
            if (item == null) return;
            using (var dlg = new ServiceRequestDetailsForm(item.ServiceRequestId))
                dlg.ShowDialog(FindForm());
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = QuickTransitionAsync("Completed"); }
        public override void OnShortcutDetails() { OpenDetails(); }
    }
}
