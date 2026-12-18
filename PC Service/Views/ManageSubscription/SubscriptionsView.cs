using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public sealed class SubscriptionsView : ScreenBase
    {
        private readonly SubscriptionsController _controller = new SubscriptionsController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statActive;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEdit;
        private readonly Button _btnToggle;

        public SubscriptionsView()
        {
            var header = new PageHeader(
                "Subscription plans",
                "Create and manage subscription plan templates, pricing, and tier limits.",
                "+ Add plan",
                async (s, e) => await AddAsync());
            _btnEdit = header.AddSecondaryAction("Edit", async (s, e) => await EditAsync());
            _btnToggle = header.AddSecondaryAction("Deactivate / Activate", async (s, e) => await ToggleStatusAsync());

            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total plans", "0", Theme.Accent);
            _statActive = stats.AddCard("Active", "0", Theme.Success);

            _filterBar = new FilterBar("Search plan name...", new[] { "All", "Active", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statActive.SetClickAction((s, e) => _filterBar.SelectChip("Active", true));

            _empty = new EmptyState("\u2605", "No subscription plans yet", "Create a subscription plan for tenant companies.", "Add plan", async (s, e) => await AddAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await EditAsync(); };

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
                var items = await _controller.LoadAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statActive.ValueText = items.Count(x => string.Equals(x.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToString();
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x =>
            {
                var plan = (x.PlanName ?? string.Empty).ToLowerInvariant();
                string limits = (plan.Contains("enterprise") || plan.Contains("tenant c")) ? "Branching + Business Intelligence + Actions"
                    : ((plan.Contains("pro") || plan.Contains("tenant b")) ? "Business Intelligence + Actions"
                    : "Main transaction + Data Collection");
                int months = ((x.EndDate.Year - x.StartDate.Year) * 12) + (x.EndDate.Month - x.StartDate.Month);
                if (months < 1) months = 12;
                string duration = months == 1 ? "1 month" : (months + " months");
                string displayStatus = string.Equals(x.Status, "Active", StringComparison.OrdinalIgnoreCase) ? "Active" : "Inactive";
                return new
                {
                    Source = x,
                    Plan = x.PlanName,
                    Price = x.Price,
                    Duration = duration,
                    PlanLimits = limits,
                    Status = displayStatus
                };
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            if (_grid.Columns["PlanLimits"] != null) _grid.Columns["PlanLimits"].HeaderText = "Plan limits";
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private SubscriptionItem SelectedPlan
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as SubscriptionItem;
            }
        }

        private void UpdateSelectionState()
        {
            var plan = SelectedPlan;
            bool has = plan != null;
            _btnEdit.Enabled = has;
            _btnToggle.Enabled = has;
            _btnToggle.Text = has && string.Equals(plan.Status, "Active", StringComparison.OrdinalIgnoreCase) ? "Deactivate plan" : "Activate plan";
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task AddAsync()
        {
            using (var dlg = new SubscriptionEditorForm())
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.CreateAsync(dlg.Data); await LoadScreenAsync(); ToastNotification.Show(FindForm(), "Subscription plan created."); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task EditAsync()
        {
            var plan = SelectedPlan;
            if (plan == null) return;
            using (var dlg = new SubscriptionEditorForm(plan))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { await _controller.UpdateAsync(plan.SubscriptionId, dlg.Data); await LoadScreenAsync(); ToastNotification.Show(FindForm(), "Subscription plan updated."); }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task ToggleStatusAsync()
        {
            var plan = SelectedPlan;
            if (plan == null) return;
            bool isActive = string.Equals(plan.Status, "Active", StringComparison.OrdinalIgnoreCase);
            string nextStatus = isActive ? "Inactive" : "Active";
            if (!ConfirmDialog.Show(FindForm(), isActive ? "Deactivate plan" : "Activate plan", "Set \"" + plan.PlanName + "\" status to " + nextStatus + "?", isActive ? "Deactivate" : "Activate"))
                return;
            try
            {
                await _controller.UpdateAsync(plan.SubscriptionId, new SubscriptionItem
                {
                    SubscriptionId = plan.SubscriptionId,
                    PlanName = plan.PlanName,
                    Price = plan.Price,
                    StartDate = plan.StartDate,
                    EndDate = plan.EndDate,
                    Status = nextStatus
                });
                await LoadScreenAsync();
                ToastNotification.Show(FindForm(), "Subscription marked " + nextStatus + ".");
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = AddAsync(); }
    }

}
