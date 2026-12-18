using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class AuditLogView : ScreenBase
    {
        private readonly UsersController _controller = new UsersController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statSubscriptions;
        private readonly StatCardTile _statAccounts;
        private readonly StatCardTile _statToday;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private List<TenantAuditLogItem> _allLogs = new List<TenantAuditLogItem>();

        public AuditLogView()
        {
            var header = new PageHeader(
                "Audit log",
                "Track all Super Admin actions across onboarded businesses, subscriptions, and admin accounts.",
                "Refresh",
                async (s, e) => await LoadScreenAsync());
            header.AddSecondaryAction("View details", (s, e) => ShowSelectedDetails());
            header.AddSecondaryAction("Export CSV", (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "superadmin-audit-log"));

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total events", "0", Theme.Accent);
            _statSubscriptions = stats.AddCard("Renewals & plans", "0", Theme.Success);
            _statAccounts = stats.AddCard("Account changes", "0", Theme.PillProgressFg);
            _statToday = stats.AddCard("Today's events", "0", Theme.Warning);

            _filterBar = new FilterBar(
                "Search business, action, details, or actor...",
                new[] { "All", "Onboarded", "Renewed", "Changed Plan", "Password Reset", "Edited Admin", "Deactivated", "Reactivated" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();

            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statSubscriptions.SetClickAction((s, e) => _filterBar.SelectChip("Renewed", true));
            _statAccounts.SetClickAction((s, e) => _filterBar.SelectChip("Edited Admin", true));

            _empty = new EmptyState("\u23F1", "No audit events found", "Actions performed in Manage Admin accounts and Manage Subscription appear here.");
            _empty.Visible = false;

            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowSelectedDetails(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(header);

            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                _allLogs = await _controller.LoadAllTenantAuditLogsAsync() ?? new List<TenantAuditLogItem>();
                UpdateStats();
                BindFiltered();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), ex.Message, "Audit log", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public override void OnShortcutDetails() { ShowSelectedDetails(); }

        private void UpdateStats()
        {
            var today = DateTime.Today;
            _statTotal.ValueText = _allLogs.Count.ToString("N0");
            _statSubscriptions.ValueText = _allLogs.Count(x =>
                string.Equals(x.Action, "Renewed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Action, "Changed Plan", StringComparison.OrdinalIgnoreCase)).ToString("N0");
            _statAccounts.ValueText = _allLogs.Count(x =>
                string.Equals(x.Action, "Onboarded", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Action, "Password Reset", StringComparison.OrdinalIgnoreCase) ||
                (x.Action ?? "").IndexOf("Edited", StringComparison.OrdinalIgnoreCase) >= 0 ||
                string.Equals(x.Action, "Deactivated", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.Action, "Reactivated", StringComparison.OrdinalIgnoreCase)).ToString("N0");
            _statToday.ValueText = _allLogs.Count(x => x.CreatedAt.ToLocalTime().Date == today).ToString("N0");
        }

        private void BindFiltered()
        {
            string q = (_filterBar.SearchQuery ?? "").Trim().ToLowerInvariant();
            string status = _filterBar.SelectedStatus ?? "All";

            var filtered = _allLogs.Where(x =>
            {
                if (!string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                {
                    if ((x.Action ?? "").IndexOf(status, StringComparison.OrdinalIgnoreCase) < 0)
                        return false;
                }
                if (!string.IsNullOrEmpty(q))
                {
                    string hay = string.Format("{0} {1} {2} {3}",
                        x.CompanyName ?? "",
                        x.Action ?? "",
                        x.Details ?? "",
                        x.PerformedBy ?? "").ToLowerInvariant();
                    if (!hay.Contains(q)) return false;
                }
                return true;
            }).ToList();

            var rows = filtered.Select(x => new
            {
                Source = x,
                Time = x.CreatedAt.ToLocalTime().ToString("MMM d, yyyy h:mm tt"),
                Business = string.IsNullOrWhiteSpace(x.CompanyName) ? ("Company #" + x.CompanyId) : x.CompanyName,
                x.Action,
                x.Details,
                PerformedBy = x.PerformedBy
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["PerformedBy"] != null) _grid.Columns["PerformedBy"].HeaderText = "Performed by";

            bool hasRows = rows.Count > 0;
            _grid.Visible = hasRows;
            _empty.Visible = !hasRows;
            _footer.UpdateCounts(rows.Count, _allLogs.Count, 0);
        }

        private void ShowSelectedDetails()
        {
            if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return;
            var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
            var item = prop != null ? prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as TenantAuditLogItem : null;
            if (item == null) return;

            string business = string.IsNullOrWhiteSpace(item.CompanyName) ? ("Company #" + item.CompanyId) : item.CompanyName;
            string msg = string.Format(
                "Business: {0}\r\nAction: {1}\r\nPerformed by: {2}\r\nTime: {3:MMM d, yyyy h:mm:ss tt}\r\n\r\nDetails:\r\n{4}",
                business,
                item.Action,
                item.PerformedBy,
                item.CreatedAt.ToLocalTime(),
                item.Details);
            MessageBox.Show(FindForm(), msg, "Audit Event #" + item.AuditLogId, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
