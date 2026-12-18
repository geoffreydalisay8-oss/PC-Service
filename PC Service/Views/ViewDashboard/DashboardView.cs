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
    public sealed class DashboardView : ScreenBase
    {
        private readonly UserRole _role;
        private readonly DashboardController _controller = new DashboardController();
        private readonly ReportsController _reports = new ReportsController();
        private readonly StatCardTile _c1;
        private readonly StatCardTile _c2;
        private readonly StatCardTile _c3;
        private readonly StatCardTile _c4;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Label _sectionTitle;
        private List<ServiceRequestItem> _cachedRequests = new List<ServiceRequestItem>();
        private List<TechnicianAssignmentItem> _cachedAssignments = new List<TechnicianAssignmentItem>();
        private List<ServiceHistoryItem> _cachedHistory = new List<ServiceHistoryItem>();
        private string _activeKpiFilter;

        // All 7 interactive CRM charts in a scrollable 2-column grid
        private InteractiveChartPanel _g1RevenueTrend;
        private InteractiveChartPanel _g2PaymentMethods;
        private InteractiveChartPanel _g3RepairPipeline;
        private InteractiveChartPanel _g4TechWorkload;
        private InteractiveChartPanel _g5Retention;
        private InteractiveChartPanel _g6LoyaltyTiers;
        private InteractiveChartPanel _g7BranchSales;
        private InteractiveChartPanel _g8InventoryHealth;
        private InteractiveChartPanel _gAdminDeviceCategory;
        private InteractiveChartPanel _gAdminServicesRev;
        private InteractiveChartPanel _gAdminPromoVsRegular;
        private InteractiveChartPanel _gAdminDeviceBrand;
        private DetailPreviewBar _drillInfo;

        // Admin dashboard filter controls
        private ComboBox _adminBranchFilter;
        private ComboBox _adminPeriodFilter;
        private DateTimePicker _adminFrom;
        private DateTimePicker _adminTo;
        private bool _suppressAdminFilterEvents;
        private List<BranchItem> _adminBranches = new List<BranchItem>();

        // Cached datasets for KPI Analytics popups
        private SalesReport _cachedSales;
        private SalesReport _cachedTodaySales;
        private List<InventoryItem> _cachedInventory = new List<InventoryItem>();
        private List<UserItem> _cachedManagers = new List<UserItem>();
        private List<ChartDatum> _cachedBranchSalesChart = new List<ChartDatum>();
        private List<ChartDatum> _cachedRetentionChart = new List<ChartDatum>();
        private string _selectedKpiKey = "retention-rate";
        private string _selectedKpiTitle = "Retention Rate";
        private string _selectedChartName = "Dashboard KPI";
        private string _selectedMetricValue = "";
        private string _selectedReasonHint = "";

        public DashboardView(UserRole role)
        {
            _role = role;
            bool isTech = role == UserRole.Technician;
            bool isAdmin = role == UserRole.Admin;

            var header = new PageHeader(
                "Dashboard",
                isAdmin ? "Company-wide revenue, repair pipeline, and technician performance at a glance."
                : isTech ? "Overview of your assigned repair queue and recent activity."
                : "Workshop revenue, active repairs, and technician performance at a glance.");
            if (!isTech)
            {
                header.AddSecondaryAction("+ Retention action", async (s, e) => await ShowCreateRetentionDialogAsync(
                    _selectedKpiKey,
                    _selectedKpiTitle,
                    _selectedChartName,
                    string.IsNullOrWhiteSpace(_selectedMetricValue) ? (_c4 != null ? _c4.ValueText : _c1.ValueText) : _selectedMetricValue,
                    GetActivePeriodLabel(),
                    GetSelectedAdminBranchId(),
                    _selectedReasonHint));
                header.AddSecondaryAction("Retention actions", async (s, e) => await ShowRetentionManagementDialogAsync());
                if (isAdmin)
                    header.AddSecondaryAction("Promotion approvals", async (s, e) => await ShowPromotionApprovalsDialogAsync());
            }

            var stats = new StatCardRow();
            if (isAdmin || !isTech)
            {
                if (isAdmin)
                {
                    _c1 = stats.AddCard("Total revenue", "₱0.00", Theme.Success);
                    _c2 = stats.AddCard("Active branches", "0", Theme.Accent);
                    _c3 = stats.AddCard("Manager accounts", "0", Theme.PillProgressFg);
                    _c4 = stats.AddCard("Service work logs", "0", Theme.Warning);
                }
                else
                {
                    _c1 = stats.AddCard("Open requests", "0", Theme.Accent);
                    _c2 = stats.AddCard("Revenue today", "₱0.00", Theme.Success);
                    _c3 = stats.AddCard("Low stock items", "0", Theme.Danger);
                    _c4 = stats.AddCard("Retention rate", "0%", Theme.PillProgressFg);
                }

                _drillInfo = new DetailPreviewBar(64);
                _drillInfo.SetContent("Dashboard overview", "Click any KPI card or chart bar/slice to inspect analytics. Deeper breakdowns live in Reports.");

                if (isAdmin)
                {
                    _c1.SetClickAction((s, e) => OpenKpiDrilldown("total-revenue", "Total Revenue"));
                    _c2.SetClickAction((s, e) => OpenKpiDrilldown("active-branches", "Active Branches"));
                    _c3.SetClickAction((s, e) => OpenKpiDrilldown("manager-accounts", "Manager & Team Accounts"));
                    _c4.SetClickAction((s, e) => OpenKpiDrilldown("service-work-logs", "Service Work Logs"));
                }
                else
                {
                    _c1.SetClickAction((s, e) => OpenKpiDrilldown("open-requests", "Open Requests"));
                    _c2.SetClickAction((s, e) => OpenKpiDrilldown("revenue-today", "Revenue Today"));
                    _c3.SetClickAction((s, e) => OpenKpiDrilldown("low-stock-items", "Low Stock Items"));
                    _c4.SetClickAction((s, e) => OpenKpiDrilldown("retention-rate", "Retention Rate"));
                }

                _g1RevenueTrend = new InteractiveChartPanel("1. Sales over time (₱)", "Paid revenue trend — click a point", ChartKind.LineArea, true);
                _g3RepairPipeline = new InteractiveChartPanel("2. Requests by status", "Click a status bar to inspect count", ChartKind.Bar, false);
                _g2PaymentMethods = new InteractiveChartPanel("3. Payment methods", "Click a slice to inspect share", ChartKind.Donut, true);
                _g4TechWorkload = new InteractiveChartPanel("4. Technician workload", "Click a technician to inspect logs", ChartKind.HorizontalBar, false);
                _g5Retention = new InteractiveChartPanel("5. New vs returning customers", "Customer retention breakdown", ChartKind.Donut, false);
                _g6LoyaltyTiers = new InteractiveChartPanel("6. Loyalty tier distribution", "Enrolled customers by tier", ChartKind.Donut, false);
                _g7BranchSales = new InteractiveChartPanel("6. Branch sales comparison (₱)", "Paid sales by branch", ChartKind.HorizontalBar, true);
                _g8InventoryHealth = new InteractiveChartPanel("4. Inventory stock status", "In stock vs low/out of stock", ChartKind.Donut, false);

                // Admin Money + CRM charts (#2–#5)
                _gAdminDeviceCategory = new InteractiveChartPanel("2. Sales by device category (₱)", "Laptop, Desktop, Printer, Monitor, Tablet", ChartKind.Donut, true);
                _gAdminServicesRev = new InteractiveChartPanel("3. Best vs. lowest-earning services (₱)", "Ranked service types by revenue", ChartKind.HorizontalBar, true);
                _gAdminPromoVsRegular = new InteractiveChartPanel("4. Promo vs. Regular sales (₱)", "Promotional vs regular-priced revenue", ChartKind.Donut, true);
                _gAdminDeviceBrand = new InteractiveChartPanel("5. New vs. Returning Customer Revenue (₱)", "Repeat vs first-time customer revenue", ChartKind.HorizontalBar, true);

                _g1RevenueTrend.SegmentClicked += (s, d) => SetChartSelection("total-revenue", "Total Revenue", "1. Sales over time (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Daily sales — " + d.Label, "Paid sales on " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _g3RepairPipeline.SegmentClicked += (s, d) => SetChartSelection("open-requests", "Open Requests", "2. Requests by status", d.Value.ToString("N0") + " requests", "Request status — " + d.Label, d.Value.ToString("N0") + " repair request(s) currently in '" + d.Label + "'.");
                _g2PaymentMethods.SegmentClicked += (s, d) => SetChartSelection("payment-methods", "Payment Methods", "3. Payment methods", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Payment method — " + d.Label, "Collected via " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _g4TechWorkload.SegmentClicked += (s, d) => ShowTechnicianDrilldown(d.Key);
                _g5Retention.SegmentClicked += (s, d) => SetChartSelection("retention-rate", "Retention Rate", "5. New vs returning customers", d.Value.ToString("N0") + " customers", "Customer retention — " + d.Label, d.Value.ToString("N0") + " customer(s) in '" + d.Label + "'.");
                _g6LoyaltyTiers.SegmentClicked += (s, d) => SetChartSelection("loyalty-tiers", "Loyalty Tier Distribution", "6. Loyalty tier distribution", d.Value.ToString("N0") + " members", "Loyalty tier — " + d.Label, d.Value.ToString("N0") + " enrolled member(s) in " + d.Label + ".");
                _g7BranchSales.SegmentClicked += (s, d) => SetChartSelection("branch-sales", "Branch Sales Comparison", "6. Branch sales comparison (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Branch sales — " + d.Label, "Paid sales for " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _g8InventoryHealth.SegmentClicked += (s, d) => SetChartSelection("low-stock-items", "Low Stock Items", "4. Inventory stock status", d.Value.ToString("N0") + " items", "Inventory — " + d.Label, d.Value.ToString("N0") + " inventory item(s) currently '" + d.Label + "'.");
                _gAdminDeviceCategory.SegmentClicked += (s, d) => SetChartSelection("device-category", "Sales by Device Category", "2. Sales by device category (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Device category — " + d.Label, "Paid revenue for " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _gAdminServicesRev.SegmentClicked += (s, d) => SetChartSelection("services-revenue", "Best vs. Lowest-Earning Services", "3. Best vs. lowest-earning services (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Service revenue — " + d.Label, "Revenue from " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _gAdminPromoVsRegular.SegmentClicked += (s, d) => SetChartSelection("promo-vs-regular", "Promo vs. Regular Sales", "4. Promo vs. Regular sales (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Sales type — " + d.Label, d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));
                _gAdminDeviceBrand.SegmentClicked += (s, d) => SetChartSelection("new-vs-returning", "New vs. Returning Customer Revenue", "5. New vs. Returning Customer Revenue (₱)", "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture), "Customer type — " + d.Label, "Paid revenue from " + d.Label + ": ₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture));

                var chartScroll = new Panel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    BackColor = Theme.PageBg
                };
                var chartGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 765,
                    ColumnCount = 2,
                    RowCount = 3,
                    BackColor = Theme.PageBg
                };
                chartGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                chartGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                chartGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 255F));
                chartGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 255F));
                chartGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 255F));

                foreach (var c in new[] { _g1RevenueTrend, _g3RepairPipeline, _g2PaymentMethods, _g4TechWorkload, _g5Retention, _g6LoyaltyTiers, _g7BranchSales, _g8InventoryHealth, _gAdminDeviceCategory, _gAdminServicesRev, _gAdminPromoVsRegular, _gAdminDeviceBrand })
                {
                    c.Dock = DockStyle.Fill;
                    c.Margin = new Padding(Theme.Space2);
                }
                if (isAdmin)
                {
                    chartGrid.Controls.Add(_g1RevenueTrend, 0, 0);
                    chartGrid.Controls.Add(_gAdminDeviceCategory, 1, 0);
                    chartGrid.Controls.Add(_gAdminServicesRev, 0, 1);
                    chartGrid.Controls.Add(_gAdminPromoVsRegular, 1, 1);
                    chartGrid.Controls.Add(_gAdminDeviceBrand, 0, 2);
                    chartGrid.Controls.Add(_g7BranchSales, 1, 2);
                }
                else
                {
                    chartGrid.Controls.Add(_g1RevenueTrend, 0, 0);
                    chartGrid.Controls.Add(_g3RepairPipeline, 1, 0);
                    chartGrid.Controls.Add(_g2PaymentMethods, 0, 1);
                    chartGrid.Controls.Add(_g4TechWorkload, 1, 1);
                    chartGrid.Controls.Add(_g5Retention, 0, 2);
                    chartGrid.Controls.Add(_g6LoyaltyTiers, 1, 2);
                }
                chartScroll.Controls.Add(chartGrid);

                if (isAdmin)
                {
                    var adminFilterBar = BuildAdminFilterBar();
                    Controls.Add(chartScroll);
                    Controls.Add(_drillInfo);
                    Controls.Add(stats);
                    Controls.Add(adminFilterBar);
                    Controls.Add(header);
                }
                else
                {
                    Controls.Add(chartScroll);
                    Controls.Add(_drillInfo);
                    Controls.Add(stats);
                    Controls.Add(header);
                }

                Disposed += (s, e) => { _controller.Dispose(); _reports.Dispose(); };
                return;
            }

            // Technician dashboard: 3 cards (Assigned to me, Due today, Completed this week) + "Next up" list
            _c1 = stats.AddCard("Assigned to me", "0", Theme.Accent);
            _c2 = stats.AddCard("Due today", "0", Theme.Warning);
            _c3 = stats.AddCard("Completed this week", "0", Theme.Success);

            _c1.SetClickAction((s, e) => { ToggleKpiFilter("Active", _c1); OpenTechAssignedKpi(); });
            _c2.SetClickAction((s, e) => { ToggleKpiFilter("DueToday", _c2); OpenTechDueTodayKpi(); });
            _c3.SetClickAction((s, e) => { ToggleKpiFilter("CompletedWeek", _c3); OpenTechCompletedWeekKpi(); });

            _sectionTitle = new Label
            {
                Text = "Next up (sorted by target date)",
                Dock = DockStyle.Top,
                Height = 32,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextPrimary,
                Padding = new Padding(0, Theme.Space1, 0, 0)
            };

            _empty = new EmptyState("\u25A3", "All caught up", "No repair tickets match this filter.");
            _empty.Visible = false;

            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenSelectedRequest(); };

            var techCard = new SurfaceCard();
            techCard.Controls.Add(_empty);
            techCard.Controls.Add(_grid);
            techCard.Controls.Add(_footer);

            Controls.Add(techCard);
            Controls.Add(_sectionTitle);
            Controls.Add(stats);
            Controls.Add(header);

            Disposed += (s, e) => { _controller.Dispose(); _reports.Dispose(); };
        }

        private Control BuildAdminFilterBar()
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                WrapContents = true,
                AutoSize = true,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space2)
            };

            _adminBranchFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 165 };
            Theme.ApplyInput(_adminBranchFilter);
            _adminBranchFilter.Items.Add("All branches");
            _adminBranchFilter.SelectedIndex = 0;
            _adminBranchFilter.SelectedIndexChanged += async (s, e) =>
            {
                if (_suppressAdminFilterEvents) return;
                await LoadScreenAsync();
            };

            _adminPeriodFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 128 };
            Theme.ApplyInput(_adminPeriodFilter);
            _adminPeriodFilter.Items.AddRange(new object[] { "Last 7 days", "Last 30 days", "Last 90 days", "This year", "All time", "Custom" });
            _adminPeriodFilter.SelectedIndex = 1; // Last 30 days

            _adminFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 112, Value = DateTime.Today.AddDays(-30) };
            _adminTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 112, Value = DateTime.Today };

            _adminPeriodFilter.SelectedIndexChanged += async (s, e) =>
            {
                if (_suppressAdminFilterEvents) return;
                var choice = _adminPeriodFilter.SelectedItem as string;
                if (string.Equals(choice, "Custom", StringComparison.OrdinalIgnoreCase)) return;

                _suppressAdminFilterEvents = true;
                try
                {
                    _adminTo.Value = DateTime.Today;
                    if (choice == "Last 7 days") _adminFrom.Value = DateTime.Today.AddDays(-7);
                    else if (choice == "Last 30 days") _adminFrom.Value = DateTime.Today.AddDays(-30);
                    else if (choice == "Last 90 days") _adminFrom.Value = DateTime.Today.AddDays(-90);
                    else if (choice == "This year") _adminFrom.Value = new DateTime(DateTime.Today.Year, 1, 1);
                    else if (choice == "All time") _adminFrom.Value = new DateTime(2020, 1, 1);
                }
                finally { _suppressAdminFilterEvents = false; }

                await LoadScreenAsync();
            };

            EventHandler onCustomDate = (s, e) =>
            {
                if (_suppressAdminFilterEvents) return;
                _suppressAdminFilterEvents = true;
                try { _adminPeriodFilter.SelectedItem = "Custom"; }
                finally { _suppressAdminFilterEvents = false; }
            };
            _adminFrom.ValueChanged += onCustomDate;
            _adminTo.ValueChanged += onCustomDate;

            var btnApply = new Button { Text = "Apply", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
            Theme.ApplyPrimaryButton(btnApply);
            btnApply.Height = 28;
            btnApply.Click += async (s, e) => await LoadScreenAsync();

            var btnReset = new Button { Text = "Reset", AutoSize = true, Margin = new Padding(6, 0, 0, 0) };
            Theme.ApplyOutlineButton(btnReset);
            btnReset.Height = 28;
            btnReset.Click += async (s, e) =>
            {
                _suppressAdminFilterEvents = true;
                try
                {
                    if (_adminBranchFilter.Items.Count > 0) _adminBranchFilter.SelectedIndex = 0;
                    _adminPeriodFilter.SelectedIndex = 1; // Last 30 days
                    _adminFrom.Value = DateTime.Today.AddDays(-30);
                    _adminTo.Value = DateTime.Today;
                }
                finally { _suppressAdminFilterEvents = false; }
                await LoadScreenAsync();
            };

            bar.Controls.Add(new Label { Text = "Branch", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(0, 6, 4, 0) });
            bar.Controls.Add(_adminBranchFilter);
            bar.Controls.Add(new Label { Text = "Period", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            bar.Controls.Add(_adminPeriodFilter);
            bar.Controls.Add(new Label { Text = "From", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            bar.Controls.Add(_adminFrom);
            bar.Controls.Add(new Label { Text = "To", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            bar.Controls.Add(_adminTo);
            bar.Controls.Add(btnApply);
            bar.Controls.Add(btnReset);

            return bar;
        }

        private int? GetSelectedAdminBranchId()
        {
            if (_adminBranchFilter == null || _adminBranchFilter.SelectedIndex <= 0) return null;
            int idx = _adminBranchFilter.SelectedIndex - 1;
            return idx >= 0 && idx < _adminBranches.Count ? (int?)_adminBranches[idx].BranchId : null;
        }

        private void SyncAdminBranchDropdown(List<BranchItem> activeBranches)
        {
            if (_adminBranchFilter == null) return;
            var prevBranchId = GetSelectedAdminBranchId();
            _adminBranches = activeBranches.OrderBy(b => b.BranchName).ToList();

            _suppressAdminFilterEvents = true;
            try
            {
                _adminBranchFilter.Items.Clear();
                _adminBranchFilter.Items.Add("All branches");
                int targetIndex = 0;
                for (int i = 0; i < _adminBranches.Count; i++)
                {
                    _adminBranchFilter.Items.Add(_adminBranches[i].BranchName);
                    if (prevBranchId.HasValue && _adminBranches[i].BranchId == prevBranchId.Value)
                        targetIndex = i + 1;
                }
                _adminBranchFilter.SelectedIndex = targetIndex;
            }
            finally { _suppressAdminFilterEvents = false; }
        }

        private void ShowTechnicianDrilldown(string technician)
        {
            var logs = _cachedHistory.Where(x => string.Equals(x.TechnicianName ?? "Unassigned", technician, StringComparison.OrdinalIgnoreCase)).ToList();
            if (_drillInfo != null) _drillInfo.SetContent("Technician work logs — " + technician, logs.Count + " logged work entry(s).");
        }

        private void PopulateDashboardCharts(SalesReport sales, ServiceSummary summary)
        {
            var daily = (sales == null || sales.DailySales == null ? new List<SalesTrendRow>() : sales.DailySales).OrderBy(x => x.Date).ToList();
            var methods = sales == null || sales.ByPaymentMethod == null ? new List<SalesMethodRow>() : sales.ByPaymentMethod;
            var statuses = summary == null || summary.StatusCounts == null ? new List<StatusCountRow>() : summary.StatusCounts;
            var history = summary == null || summary.RecentHistory == null ? new List<ServiceHistoryItem>() : summary.RecentHistory;

            _g1RevenueTrend.SetData(daily.Select(x => new ChartDatum { Key = x.Date.ToString("yyyy-MM-dd"), Label = x.Date.ToString("MMM d"), Value = x.Amount }));
            _g2PaymentMethods.SetData(methods.Select(x => new ChartDatum { Key = x.PaymentMethod, Label = x.PaymentMethod, Value = x.Amount }));
            _g3RepairPipeline.SetData(statuses.Select(x => new ChartDatum { Key = x.Status, Label = x.Status, Value = x.Count }));

            var byTech = history
                .GroupBy(x => string.IsNullOrWhiteSpace(x.TechnicianName) ? "Unassigned" : x.TechnicianName)
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() });
            _g4TechWorkload.SetData(byTech);
        }

        private void ToggleKpiFilter(string key, StatCardTile tile)
        {
            bool clear = _activeKpiFilter == key || key == "All";
            _activeKpiFilter = clear ? null : key;
            if (_c1 != null) _c1.IsSelected = !clear && tile == _c1;
            if (_c2 != null) _c2.IsSelected = !clear && tile == _c2;
            if (_c3 != null) _c3.IsSelected = !clear && tile == _c3;
            if (_c4 != null) _c4.IsSelected = !clear && tile == _c4;
            BindDashboardGrid();
        }

        private static string ComputePriority(DateTime? targetDate, string status)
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

        private void BindDashboardGrid()
        {
            if (_role == UserRole.Technician)
            {
                var weekAgo = DateTime.Today.AddDays(-7);
                IEnumerable<TechnicianAssignmentItem> q = _cachedAssignments;
                if (_activeKpiFilter == "DueToday")
                    q = q.Where(x => x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date <= DateTime.Today &&
                                     !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                                     !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
                else if (_activeKpiFilter == "CompletedWeek")
                    q = q.Where(x => (string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase)) &&
                                     x.AssignedDate.ToLocalTime().Date >= weekAgo);
                else
                    q = q.Where(x => !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                                     !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));

                var rows = q
                    .OrderBy(x => x.ExpectedCompletionDate ?? DateTime.MaxValue)
                    .ThenBy(x => x.AssignedDate)
                    .Take(20)
                    .Select(x => new
                    {
                        x.ServiceRequestId,
                        RequestNo = x.RequestNumber,
                        Device = (x.DeviceType + " " + x.DeviceBrand + " " + x.DeviceModel).Trim(),
                        Issue = x.ProblemDescription,
                        Priority = ComputePriority(x.ExpectedCompletionDate, x.Status),
                        TargetDate = x.ExpectedCompletionDate,
                        Status = x.Status
                    }).ToList();

                _grid.DataSource = null;
                _grid.DataSource = rows;
                if (_grid.Columns["ServiceRequestId"] != null) _grid.Columns["ServiceRequestId"].Visible = false;
                if (_grid.Columns["RequestNo"] != null) _grid.Columns["RequestNo"].HeaderText = "Request #";
                if (_grid.Columns["TargetDate"] != null) _grid.Columns["TargetDate"].HeaderText = "Target date";
                _grid.Visible = rows.Count > 0;
                _empty.Visible = rows.Count == 0;
                _footer.UpdateCounts(rows.Count, _cachedAssignments.Count, 0);
            }
            else
            {
                IEnumerable<ServiceRequestItem> q = _cachedRequests;
                if (_activeKpiFilter == "PendingHold")
                    q = q.Where(x => string.Equals(x.Status, "Approved", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Status, "On Hold", StringComparison.OrdinalIgnoreCase));
                else if (!string.IsNullOrEmpty(_activeKpiFilter))
                    q = q.Where(x => string.Equals(x.Status, _activeKpiFilter, StringComparison.OrdinalIgnoreCase));

                var rows = q.Take(20).Select(x => new
                {
                    x.ServiceRequestId,
                    RequestNo = x.RequestNumber,
                    Customer = x.CustomerName,
                    Device = (x.DeviceBrand + " " + x.DeviceModel).Trim(),
                    Technician = x.AssignedTechnicians,
                    Status = x.Status,
                    ExpectedDate = x.ExpectedCompletionDate
                }).ToList();

                _grid.DataSource = null;
                _grid.DataSource = rows;
                if (_grid.Columns["ServiceRequestId"] != null) _grid.Columns["ServiceRequestId"].Visible = false;
                _grid.Visible = rows.Count > 0;
                _empty.Visible = rows.Count == 0;
                _footer.UpdateCounts(rows.Count, _cachedRequests.Count, 0);
            }
        }

        private void OpenSelectedRequest()
        {
            if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return;
            var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("ServiceRequestId");
            if (prop == null) return;
            var id = prop.GetValue(_grid.CurrentRow.DataBoundItem, null);
            if (id is int && (int)id > 0)
            {
                using (var dlg = new ServiceRequestDetailsForm((int)id))
                    dlg.ShowDialog(FindForm());
            }
        }

        public override void OnShortcutDetails() { OpenSelectedRequest(); }

        public override async Task LoadScreenAsync()
        {
            try
            {
                if (_role == UserRole.Admin)
                {
                    var fromDate = _adminFrom != null ? _adminFrom.Value.Date : DateTime.Today.AddDays(-30);
                    var toDate = _adminTo != null ? _adminTo.Value.Date : DateTime.Today;
                    if (fromDate > toDate)
                    {
                        var tmp = fromDate;
                        fromDate = toDate;
                        toDate = tmp;
                        _suppressAdminFilterEvents = true;
                        try { _adminFrom.Value = fromDate; _adminTo.Value = toDate; }
                        finally { _suppressAdminFilterEvents = false; }
                    }

                    var branches = await _controller.LoadBranchesAsync();
                    var managers = await _controller.LoadUsersAsync();
                    var activeBranches = branches.Where(x => x.IsActive).ToList();
                    SyncAdminBranchDropdown(activeBranches);
                    int? selectedBranchId = GetSelectedAdminBranchId();
                    var selectedBranchName = selectedBranchId.HasValue
                        ? (activeBranches.FirstOrDefault(b => b.BranchId == selectedBranchId.Value)?.BranchName ?? "Selected branch")
                        : "All branches";

                    var sales = await _reports.LoadSalesAsync(fromDate, toDate, selectedBranchId);
                    var fullSummary = await _reports.LoadFullServiceSummaryAsync();
                    var customers = await _controller.LoadCustomersAsync();
                    var requests = new List<ServiceRequestItem>();
                    try { requests = await _controller.LoadRequestsAsync(); } catch { }
                    var loyalty = await _controller.LoadLoyaltyAsync();
                    var inventory = await _reports.LoadInventoryItemsAsync();

                    if (IsDisposed || Disposing) return;

                    // Filter requests by branch & date range
                    var branchRequests = selectedBranchId.HasValue
                        ? requests.Where(r => r.BranchId == selectedBranchId.Value).ToList()
                        : requests;
                    var filteredRequests = branchRequests
                        .Where(r => r.RequestDate.ToLocalTime().Date >= fromDate && r.RequestDate.ToLocalTime().Date <= toDate)
                        .ToList();

                    // Filter service history by branch (via request IDs) & date range
                    var allHistory = fullSummary.RecentHistory ?? new List<ServiceHistoryItem>();
                    var branchRequestIds = new HashSet<int>(branchRequests.Select(r => r.ServiceRequestId));
                    var filteredHistory = allHistory
                        .Where(h => h.PerformedDate.ToLocalTime().Date >= fromDate && h.PerformedDate.ToLocalTime().Date <= toDate)
                        .Where(h => !selectedBranchId.HasValue || branchRequestIds.Contains(h.ServiceRequestId))
                        .ToList();

                    _cachedHistory = filteredHistory;

                    // KPI cards reflect active filter
                    var filteredManagers = selectedBranchId.HasValue
                        ? managers.Where(u => u.BranchId == selectedBranchId.Value).ToList()
                        : managers;
                    _cachedSales = sales;
                    _cachedManagers = filteredManagers;
                    _cachedInventory = inventory;
                    _c1.ValueText = Theme.FormatCompactCurrency(sales.TotalSales);
                    _c2.ValueText = selectedBranchId.HasValue ? "1" : activeBranches.Count.ToString();
                    _c3.ValueText = filteredManagers.Count.ToString();
                    _c4.ValueText = filteredHistory.Count.ToString();

                    var filteredSummary = new ServiceSummary
                    {
                        StatusCounts = filteredRequests
                            .GroupBy(r => string.IsNullOrWhiteSpace(r.Status) ? "Pending" : r.Status)
                            .OrderByDescending(g => g.Count())
                            .Select(g => new StatusCountRow { Status = g.Key, Count = g.Count() })
                            .ToList(),
                        RecentHistory = filteredHistory
                    };
                    PopulateDashboardCharts(sales, filteredSummary);

                    // Admin Money Charts #2–#5 (aggregated server-side via GroupBy)
                    var adminCharts = await _controller.LoadAdminRevenueChartsAsync(fromDate, toDate, selectedBranchId);
                    if (IsDisposed || Disposing) return;
                    _gAdminDeviceCategory.SetData((adminCharts.SalesByDeviceCategory ?? new List<KpiChartPointDto>()).Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));
                    _gAdminServicesRev.SetData((adminCharts.ServicesByRevenue ?? new List<KpiChartPointDto>()).Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));
                    _gAdminPromoVsRegular.SetData((adminCharts.PromoVsRegular ?? new List<KpiChartPointDto>()).Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));
                    _gAdminDeviceBrand.SetData((adminCharts.SalesByDeviceBrand ?? new List<KpiChartPointDto>()).Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));

                    // Chart 4 (Admin): Inventory stock status
                    _g8InventoryHealth.SetData(new[]
                    {
                        new ChartDatum { Key = "In stock", Label = "In stock", Value = inventory.Count(x => x.QuantityInStock > x.ReorderLevel) },
                        new ChartDatum { Key = "Low stock", Label = "Low stock", Value = inventory.Count(x => x.QuantityInStock > 0 && x.QuantityInStock <= x.ReorderLevel) },
                        new ChartDatum { Key = "Out of stock", Label = "Out of stock", Value = inventory.Count(x => x.QuantityInStock <= 0) }
                    });

                    // Chart 5: New vs returning customers (filtered)
                    var visits = filteredRequests.GroupBy(r => r.CustomerId).ToDictionary(g => g.Key, g => g.Count());
                    bool isUnfilteredAllTime = !selectedBranchId.HasValue && _adminPeriodFilter != null &&
                                               string.Equals(_adminPeriodFilter.SelectedItem as string, "All time", StringComparison.OrdinalIgnoreCase);
                    int totalC = isUnfilteredAllTime ? Math.Max(customers.Count, visits.Count) : visits.Count;
                    int retC = visits.Count(kv => kv.Value >= 2);
                    _g5Retention.SetData(new[]
                    {
                        new ChartDatum { Key = "Returning", Label = "Returning", Value = retC },
                        new ChartDatum { Key = "New", Label = "New", Value = Math.Max(0, totalC - retC) }
                    });

                    // Chart 6: Loyalty tier distribution
                    _g6LoyaltyTiers.SetData(loyalty
                        .GroupBy(x => string.IsNullOrWhiteSpace(x.MembershipLevel) ? "Standard" : x.MembershipLevel)
                        .OrderByDescending(g => g.Count())
                        .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() }));

                    // Chart 7: Branch sales comparison (uses selected date range & branch filter)
                    var branchesToCompare = selectedBranchId.HasValue
                        ? activeBranches.Where(b => b.BranchId == selectedBranchId.Value).ToList()
                        : activeBranches;
                    var branchChart = new List<ChartDatum>();
                    foreach (var b in branchesToCompare)
                    {
                        var bSales = selectedBranchId.HasValue
                            ? sales
                            : await _reports.LoadSalesAsync(fromDate, toDate, b.BranchId);
                        branchChart.Add(new ChartDatum { Key = b.BranchName, Label = b.BranchName, Value = bSales.TotalSales });
                    }
                    _cachedBranchSalesChart = branchChart.OrderByDescending(x => x.Value).ToList();
                    _g7BranchSales.SetData(_cachedBranchSalesChart);

                    if (_drillInfo != null)
                    {
                        _drillInfo.SetContent(
                            "Filter: " + selectedBranchName + " · " + fromDate.ToString("MMM d, yyyy") + " – " + toDate.ToString("MMM d, yyyy"),
                            "Showing " + filteredRequests.Count + " request(s), " + filteredHistory.Count + " work log(s), and " + sales.TotalSales.ToString("C2", CultureInfo.CurrentCulture) + " in paid sales. Click any chart to inspect.");
                    }
                    return;
                }

                if (_role == UserRole.Technician)
                {
                    _cachedAssignments = await _controller.LoadTechnicianAssignmentsAsync(CurrentSession.UserId);
                    var weekAgo = DateTime.Today.AddDays(-7);
                    int active = _cachedAssignments.Count(x =>
                        !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
                    int dueToday = _cachedAssignments.Count(x =>
                        x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date <= DateTime.Today &&
                        !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase));
                    int completedWeek = _cachedAssignments.Count(x =>
                        (string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase)) &&
                        x.AssignedDate.ToLocalTime().Date >= weekAgo);

                    _c1.ValueText = active.ToString();
                    _c2.ValueText = dueToday.ToString();
                    _c3.ValueText = completedWeek.ToString();
                    BindDashboardGrid();
                }
                else
                {
                    _cachedRequests = await _controller.LoadRequestsAsync();
                    var sales = await _reports.LoadSalesAsync(DateTime.Today.AddDays(-30), DateTime.Today, null);
                    var todaySales = await _reports.LoadSalesAsync(DateTime.Today, DateTime.Today, null);
                    var fullSummary = await _reports.LoadFullServiceSummaryAsync();
                    var inventory = await _controller.LoadInventoryAsync();
                    var customers = await _controller.LoadCustomersAsync();
                    var loyalty = await _controller.LoadLoyaltyAsync();
                    _cachedSales = sales;
                    _cachedTodaySales = todaySales;
                    _cachedInventory = inventory;
                    _cachedHistory = fullSummary.RecentHistory ?? new List<ServiceHistoryItem>();

                    int lowStock = inventory.Count(x => x.QuantityInStock <= x.ReorderLevel);
                    var visitsByCustomer = _cachedRequests.GroupBy(r => r.CustomerId).ToDictionary(g => g.Key, g => g.Count());
                    int totalCust = Math.Max(customers.Count, visitsByCustomer.Count);
                    int returningCust = visitsByCustomer.Count(kv => kv.Value >= 2);
                    int newCust = Math.Max(0, totalCust - returningCust);
                    decimal retentionPct = totalCust > 0 ? (returningCust * 100m / totalCust) : 0m;

                    _c1.ValueText = _cachedRequests.Count(x => !x.IsClosed).ToString();
                    _c2.ValueText = Theme.FormatCompactCurrency(todaySales.TotalSales);
                    _c3.ValueText = lowStock.ToString();
                    _c4.ValueText = retentionPct.ToString("0.#", CultureInfo.CurrentCulture) + "%";
                    PopulateDashboardCharts(sales, fullSummary);

                    // Chart 5: New vs Returning customers
                    _cachedRetentionChart = new List<ChartDatum>
                    {
                        new ChartDatum { Key = "Returning", Label = "Returning", Value = returningCust },
                        new ChartDatum { Key = "New", Label = "New", Value = newCust }
                    };
                    _g5Retention.SetData(_cachedRetentionChart);

                    // Chart 6: Loyalty tier distribution
                    _g6LoyaltyTiers.SetData(loyalty
                        .GroupBy(x => string.IsNullOrWhiteSpace(x.MembershipLevel) ? "Standard" : x.MembershipLevel)
                        .OrderByDescending(g => g.Count())
                        .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() }));
                }
            }
            catch (OperationCanceledException)
            {
                // Ignore canceled requests when switching screens or reloading
            }
            catch (ObjectDisposedException)
            {
                // Ignore if user navigated away while data was loading
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(FindForm(), ex.Message, "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---- Clickable KPI Analytics Popup Handlers ----

        private void OpenKpiDrilldown(string kpiKey, string kpiTitle)
        {
            var fromDate = _adminFrom != null ? _adminFrom.Value.Date : DateTime.Today.AddDays(-30);
            var toDate = _adminTo != null ? _adminTo.Value.Date : DateTime.Today;
            if (fromDate > toDate) { var t = fromDate; fromDate = toDate; toDate = t; }
            int? branchId = GetSelectedAdminBranchId();
            string branchName = branchId.HasValue
                ? (_adminBranches.FirstOrDefault(b => b.BranchId == branchId.Value)?.BranchName ?? "Selected branch")
                : "All branches";
            string meta = string.Format("{0:MMM dd, yyyy} – {1:MMM dd, yyyy}   \u2022   {2}", fromDate, toDate, branchName);

            using (var dlg = new KpiDrilldownDialog(
                kpiTitle,
                meta,
                () => _controller.LoadKpiDrilldownAsync(kpiKey, fromDate, toDate, branchId),
                async (actionType, entityId) => await HandleKpiRowDoubleClickAsync(actionType, entityId),
                async (dto) =>
                {
                    string metricVal = dto.SummaryMetrics != null && dto.SummaryMetrics.Count > 0
                        ? dto.SummaryMetrics[0].Value
                        : "—";
                    string chartName = dto.PrimaryChart != null ? dto.PrimaryChart.Title : dto.KpiTitle;
                    await ShowCreateRetentionDialogAsync(
                        dto.KpiKey ?? kpiKey,
                        dto.KpiTitle ?? kpiTitle,
                        chartName,
                        metricVal,
                        dto.PeriodLabel ?? meta,
                        branchId,
                        dto.Description);
                }))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private async Task HandleKpiRowDoubleClickAsync(string actionType, int entityId)
        {
            if (string.Equals(actionType, "none", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (string.Equals(actionType, "customer", StringComparison.OrdinalIgnoreCase))
                {
                    using (var loyaltyCtrl = new CustomerLoyaltyController())
                    {
                        var dir = await loyaltyCtrl.LoadDirectoryAsync();
                        var row = dir.FirstOrDefault(x => x.CustomerId == entityId);
                        if (row != null)
                        {
                            using (var popup = await loyaltyCtrl.BuildCustomerPopupAsync(row))
                                popup.ShowDialog(FindForm());
                        }
                    }
                    return;
                }

                using (var details = new ServiceRequestDetailsForm(entityId))
                    details.ShowDialog(FindForm());
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(FindForm(), ex.Message, "Details", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenAdminRevenueKpi()
        {
            var daily = (_cachedSales?.DailySales ?? new List<SalesTrendRow>())
                .OrderBy(x => x.Date)
                .Select(x => new ChartDatum { Key = x.Date.ToString("yyyy-MM-dd"), Label = x.Date.ToString("MMM d"), Value = x.Amount })
                .ToList();
            var methods = (_cachedSales?.ByPaymentMethod ?? new List<SalesMethodRow>())
                .Select(m => (object)new { PaymentMethod = m.PaymentMethod, Transactions = m.Transactions, Amount = m.Amount })
                .ToList();

            string desc = "Total Revenue shows the total paid sales collected for your selected branch and date range (" + _c1.ValueText + ").\r\n" +
                          "• Rising bars/lines mean strong customer demand and steady repair completions.\r\n" +
                          "• If sales dip, review your slower branches or launch a targeted Promotion in Customer Loyalty.";

            using (var dlg = new KpiAnalyticsDialog(
                "Total revenue", _c1.ValueText, Theme.Success, desc,
                "Daily Paid Sales Trend", "Paid revenue by date in selected range",
                ChartKind.LineArea, true, daily, methods.Count > 0 ? methods : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenAdminBranchesKpi()
        {
            var data = _cachedBranchSalesChart ?? new List<ChartDatum>();
            var rows = _adminBranches
                .Select(b => (object)new { Branch = b.BranchName, Address = b.Address, Contact = b.ContactNumber, Status = b.IsActive ? "Active" : "Inactive" })
                .ToList();

            string desc = "Active Branches shows how many branch locations are currently operating (" + _c2.ValueText + ").\r\n" +
                          "• The chart compares paid sales across each active branch for your selected date range.\r\n" +
                          "• Use this to spot your top-performing branches and support slower locations with promos or staffing.";

            using (var dlg = new KpiAnalyticsDialog(
                "Active branches", _c2.ValueText, Theme.Accent, desc,
                "Sales by Active Branch", "Paid sales comparison across active branches",
                ChartKind.HorizontalBar, true, data, rows.Count > 0 ? rows : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenAdminAccountsKpi()
        {
            var byRole = _cachedManagers
                .GroupBy(u => string.IsNullOrWhiteSpace(u.RoleName) ? "User" : u.RoleName)
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() })
                .ToList();
            var rows = _cachedManagers
                .Select(u => (object)new { Name = u.FullName, Username = u.Username, Role = u.RoleName, Branch = string.IsNullOrWhiteSpace(u.BranchName) ? "All branches" : u.BranchName, Status = u.IsActive ? "Active" : "Inactive" })
                .ToList();

            string desc = "Manager & Staff Accounts shows the registered user accounts matching your filter (" + _c3.ValueText + ").\r\n" +
                          "• The chart breaks down your team by role (Admin, Manager, Technician, Staff).\r\n" +
                          "• Make sure every active branch has an assigned Manager and enough Technicians to avoid repair delays.";

            using (var dlg = new KpiAnalyticsDialog(
                "Manager accounts", _c3.ValueText, Theme.PillProgressFg, desc,
                "Accounts by Role", "Distribution of registered accounts",
                ChartKind.Donut, false, byRole, rows.Count > 0 ? rows : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenAdminWorkLogsKpi()
        {
            var byTech = _cachedHistory
                .GroupBy(h => string.IsNullOrWhiteSpace(h.TechnicianName) ? "Unassigned" : h.TechnicianName)
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() })
                .ToList();
            var rows = _cachedHistory
                .Take(30)
                .Select(h => (object)new { RequestNo = h.RequestNumber, Technician = h.TechnicianName, Customer = h.CustomerName, Date = h.PerformedDate, WorkDone = h.Description })
                .ToList();

            string desc = "Service Work Logs counts the repair work entries recorded by technicians in your selected range (" + _c4.ValueText + ").\r\n" +
                          "• Higher counts indicate active workshop output and completed diagnostics/repairs.\r\n" +
                          "• If one technician has far more logs than others, consider balancing assignments across the team.";

            using (var dlg = new KpiAnalyticsDialog(
                "Service work logs", _c4.ValueText, Theme.Warning, desc,
                "Work Logs by Technician", "Number of logged repair entries per technician",
                ChartKind.HorizontalBar, false, byTech, rows.Count > 0 ? rows : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenManagerOpenRequestsKpi()
        {
            var open = _cachedRequests.Where(x => !x.IsClosed).ToList();
            var byStatus = open
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Status) ? "Pending" : x.Status)
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() })
                .ToList();
            var rows = open
                .Take(30)
                .Select(x => (object)new { RequestNo = x.RequestNumber, Customer = x.CustomerName, Device = (x.DeviceBrand + " " + x.DeviceModel).Trim(), Technician = x.AssignedTechnicians, Status = x.Status })
                .ToList();

            string desc = "Open Requests shows all active repair tickets that are not yet completed or cancelled (" + _c1.ValueText + ").\r\n" +
                          "• Watch for tickets piling up in 'Pending' (needs technician assignment) or 'Ready for Pickup' (needs customer follow-up).\r\n" +
                          "• Keeping open requests moving prevents workshop bottlenecks and improves customer satisfaction.";

            using (var dlg = new KpiAnalyticsDialog(
                "Open requests", _c1.ValueText, Theme.Accent, desc,
                "Open Requests by Status", "Current active repair queue breakdown",
                ChartKind.Bar, false, byStatus, rows.Count > 0 ? rows : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenManagerRevenueTodayKpi()
        {
            var todayMethods = _cachedTodaySales?.ByPaymentMethod ?? new List<SalesMethodRow>();
            var useMethods = todayMethods.Count > 0 ? todayMethods : (_cachedSales?.ByPaymentMethod ?? new List<SalesMethodRow>());
            var data = useMethods.Select(m => new ChartDatum { Key = m.PaymentMethod, Label = m.PaymentMethod, Value = m.Amount }).ToList();
            var subtitle = todayMethods.Count > 0 ? "Today's paid sales by payment method" : "No payments today yet — showing 30-day payment method mix";

            string desc = "Revenue Today tracks the total paid sales collected today (" + _c2.ValueText + ").\r\n" +
                          "• The chart shows which payment methods (Cash, Card, E-Wallet, Bank Transfer) customers are using.\r\n" +
                          "• Remind Staff to record payments promptly when releasing Ready for Pickup devices.";

            using (var dlg = new KpiAnalyticsDialog(
                "Revenue today", _c2.ValueText, Theme.Success, desc,
                "Payment Methods Breakdown", subtitle,
                ChartKind.Donut, true, data))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenManagerLowStockKpi()
        {
            var lowItems = _cachedInventory.Where(x => x.QuantityInStock <= x.ReorderLevel).OrderBy(x => x.QuantityInStock).ToList();
            var chartSource = lowItems.Count > 0 ? lowItems : _cachedInventory.OrderBy(x => x.QuantityInStock).Take(8).ToList();
            var data = chartSource.Select(i => new ChartDatum { Key = i.ItemName, Label = i.ItemName, Value = i.QuantityInStock }).ToList();
            var rows = chartSource.Select(i => (object)new
            {
                Item = i.ItemName,
                Category = i.Category,
                Type = i.ItemType,
                InStock = i.QuantityInStock,
                Status = i.QuantityInStock <= 0 ? "Out of stock" : (i.QuantityInStock <= i.ReorderLevel ? "Low stock" : "In stock")
            }).ToList();

            string desc = "Low Stock Items counts consumables and parts running low or out of stock (" + _c3.ValueText + ").\r\n" +
                          "• Items with 0 stock can delay repairs and cause 'Waiting for Parts' bottlenecks.\r\n" +
                          "• Go to Inventory & Tools to restock low items before they run out completely.";

            using (var dlg = new KpiAnalyticsDialog(
                "Low stock items", _c3.ValueText, Theme.Danger, desc,
                lowItems.Count > 0 ? "Items Needing Restock" : "Lowest Stock Items",
                "Current quantity on hand",
                ChartKind.HorizontalBar, false, data, rows.Count > 0 ? rows : null))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenManagerRetentionKpi()
        {
            var data = _cachedRetentionChart ?? new List<ChartDatum>();
            string desc = "Retention Rate measures the percentage of customers who have visited 2 or more times (" + _c4.ValueText + ").\r\n" +
                          "• A higher returning share means customers trust your service and come back for future repairs.\r\n" +
                          "• To boost retention, use Customer Loyalty to enroll customers, send Win-Back messages, and promote active discounts.";

            using (var dlg = new KpiAnalyticsDialog(
                "Retention rate", _c4.ValueText, Theme.PillProgressFg, desc,
                "New vs Returning Customers", "One-time vs repeat customer breakdown",
                ChartKind.Donut, false, data))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenTechAssignedKpi()
        {
            var active = _cachedAssignments.Where(x =>
                !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            var byStatus = active
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Status) ? "Pending" : x.Status)
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() })
                .ToList();

            string desc = "Assigned to Me shows all open repair tickets currently assigned to you (" + _c1.ValueText + ").\r\n" +
                          "• Focus first on 'In Progress' and 'Pending' tickets so devices move smoothly to 'Ready for Pickup'.";

            using (var dlg = new KpiAnalyticsDialog(
                "Assigned to me", _c1.ValueText, Theme.Accent, desc,
                "My Active Jobs by Status", "Breakdown of your current open queue",
                ChartKind.Bar, false, byStatus))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenTechDueTodayKpi()
        {
            var active = _cachedAssignments.Where(x =>
                !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            var byPriority = active
                .GroupBy(x => ComputePriority(x.ExpectedCompletionDate, x.Status))
                .OrderByDescending(g => g.Count())
                .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() })
                .ToList();

            string desc = "Due Today shows your assigned repairs whose target completion date is today or overdue (" + _c2.ValueText + ").\r\n" +
                          "• Prioritize 'Urgent' items first so customers can pick up their devices on time.";

            using (var dlg = new KpiAnalyticsDialog(
                "Due today", _c2.ValueText, Theme.Warning, desc,
                "My Queue by Priority", "Urgent (due today/overdue) vs High and Normal",
                ChartKind.Donut, false, byPriority))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void OpenTechCompletedWeekKpi()
        {
            var weekAgo = DateTime.Today.AddDays(-7);
            var done = _cachedAssignments.Where(x =>
                (string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase)) &&
                x.AssignedDate.ToLocalTime().Date >= weekAgo).ToList();
            var byDay = done
                .GroupBy(x => x.AssignedDate.ToLocalTime().Date)
                .OrderBy(g => g.Key)
                .Select(g => new ChartDatum { Key = g.Key.ToString("yyyy-MM-dd"), Label = g.Key.ToString("MMM d"), Value = g.Count() })
                .ToList();

            string desc = "Completed This Week counts the repairs you finished or marked Ready for Pickup in the last 7 days (" + _c3.ValueText + ").\r\n" +
                          "• This tracks your weekly repair output and turnaround pace.";

            using (var dlg = new KpiAnalyticsDialog(
                "Completed this week", _c3.ValueText, Theme.Success, desc,
                "Weekly Completed Repairs", "Jobs completed or ready for pickup over the last 7 days",
                ChartKind.Bar, false, byDay))
            {
                dlg.ShowDialog(FindForm());
            }
        }

        private void SetChartSelection(string kpiKey, string kpiTitle, string chartName, string metricValue, string drillTitle, string drillBody)
        {
            _selectedKpiKey = kpiKey;
            _selectedKpiTitle = kpiTitle;
            _selectedChartName = chartName;
            _selectedMetricValue = metricValue;
            _selectedReasonHint = drillBody;
            _drillInfo.SetContent(drillTitle, drillBody + "  (Click '+ Retention action' to log an action for this KPI.)");
        }

        private string GetActivePeriodLabel()
        {
            var fromDate = _adminFrom != null ? _adminFrom.Value.Date : DateTime.Today.AddDays(-30);
            var toDate = _adminTo != null ? _adminTo.Value.Date : DateTime.Today;
            if (fromDate > toDate) { var t = fromDate; fromDate = toDate; toDate = t; }
            return string.Format("{0:MMM dd, yyyy} – {1:MMM dd, yyyy}", fromDate, toDate);
        }

        private async Task ShowCreateRetentionDialogAsync(
            string kpiKey,
            string kpiTitle,
            string chartName,
            string metricValue,
            string reportingPeriod,
            int? branchId,
            string reasonHint)
        {
            var kpiOptions = new[]
            {
                new { Key = "retention-rate", Title = "Retention Rate", Chart = "5. New vs returning customers", Metric = _c4 != null ? _c4.ValueText : metricValue },
                new { Key = "total-revenue", Title = "Total Revenue", Chart = "1. Sales over time (₱)", Metric = _c1 != null ? _c1.ValueText : metricValue },
                new { Key = "open-requests", Title = "Open Requests", Chart = "2. Requests by status", Metric = _c1 != null ? _c1.ValueText : metricValue },
                new { Key = "low-stock-items", Title = "Low Stock Items", Chart = "4. Inventory stock status", Metric = _c3 != null ? _c3.ValueText : metricValue },
                new { Key = "branch-sales", Title = "Branch Sales Comparison", Chart = "6. Branch sales comparison (₱)", Metric = metricValue },
                new { Key = "new-vs-returning", Title = "New vs. Returning Customer Revenue", Chart = "5. New vs. Returning Customer Revenue (₱)", Metric = metricValue },
                new { Key = "promo-vs-regular", Title = "Promo vs. Regular Sales", Chart = "4. Promo vs. Regular sales (₱)", Metric = metricValue },
                new { Key = "services-revenue", Title = "Best vs. Lowest-Earning Services", Chart = "3. Best vs. lowest-earning services (₱)", Metric = metricValue }
            };

            bool created = false;
            using (var dlg = new Form
            {
                Text = "Create KPI retention record",
                Size = new Size(520, 580),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtTitle = new TextBox
                {
                    Location = new Point(24, 42),
                    Width = 456,
                    Text = string.IsNullOrWhiteSpace(kpiTitle) ? "Retention Action" : ("Improve " + kpiTitle)
                };
                Theme.ApplyInput(txtTitle);

                var cboKpi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 102), Width = 456 };
                foreach (var opt in kpiOptions) cboKpi.Items.Add(opt.Title);
                int initIdx = Array.FindIndex(kpiOptions, x => string.Equals(x.Key, kpiKey, StringComparison.OrdinalIgnoreCase));
                cboKpi.SelectedIndex = initIdx >= 0 ? initIdx : 0;
                Theme.ApplyInput(cboKpi);

                var txtMetric = new TextBox { Location = new Point(24, 162), Width = 216, Text = string.IsNullOrWhiteSpace(metricValue) ? "—" : metricValue };
                var txtTarget = new TextBox { Location = new Point(264, 162), Width = 216, Text = "" };
                Theme.ApplyInput(txtMetric);
                Theme.ApplyInput(txtTarget);

                var txtPeriod = new TextBox { Location = new Point(24, 222), Width = 456, ReadOnly = true, Text = reportingPeriod ?? GetActivePeriodLabel() };
                Theme.ApplyInput(txtPeriod);

                string defaultReason = !string.IsNullOrWhiteSpace(reasonHint)
                    ? reasonHint
                    : string.Format("{0} is currently {1} for {2}. Action needed to improve performance.", kpiTitle, metricValue, reportingPeriod);

                var txtReason = new TextBox { Location = new Point(24, 282), Width = 456, Height = 72, Multiline = true, Text = defaultReason };
                var txtPlan = new TextBox { Location = new Point(24, 382), Width = 456, Height = 82, Multiline = true };
                Theme.ApplyInput(txtReason);
                Theme.ApplyInput(txtPlan);

                cboKpi.SelectedIndexChanged += (s, e) =>
                {
                    if (cboKpi.SelectedIndex >= 0 && cboKpi.SelectedIndex < kpiOptions.Length)
                    {
                        var sel = kpiOptions[cboKpi.SelectedIndex];
                        if (string.IsNullOrWhiteSpace(txtMetric.Text) || txtMetric.Text == "—")
                            txtMetric.Text = sel.Metric;
                    }
                };

                var btnSave = new Button { Text = "Save retention record", Location = new Point(226, 484), Size = new Size(160, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new Point(394, 484), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtTitle.Text))
                    {
                        MessageBox.Show(dlg, "Please enter a retention title.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(txtReason.Text))
                    {
                        MessageBox.Show(dlg, "Please enter the reason based on the KPI result.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(txtPlan.Text))
                    {
                        MessageBox.Show(dlg, "Please enter the recommended action to improve this KPI.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    var chosen = kpiOptions[Math.Max(0, cboKpi.SelectedIndex)];
                    string finalKey = string.Equals(chosen.Title, kpiTitle, StringComparison.OrdinalIgnoreCase) ? kpiKey : chosen.Key;
                    string finalChart = string.Equals(chosen.Title, kpiTitle, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(chartName) ? chartName : chosen.Chart;

                    try
                    {
                        btnSave.Enabled = false;
                        await _controller.CreateRetentionActionAsync(new
                        {
                            RetentionTitle = txtTitle.Text.Trim(),
                            KpiKey = finalKey,
                            KpiTitle = chosen.Title,
                            ChartName = finalChart,
                            MetricValue = txtMetric.Text.Trim(),
                            TargetMetric = txtTarget.Text.Trim(),
                            ReportingPeriod = txtPeriod.Text.Trim(),
                            BranchId = branchId,
                            Reason = txtReason.Text.Trim(),
                            ActionPlan = txtPlan.Text.Trim(),
                            Status = "Pending"
                        });
                        created = true;
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnSave.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Retention action", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Retention Title", Location = new Point(24, 20), AutoSize = true, Font = Theme.SmallBoldFont }, txtTitle,
                    new Label { Text = "Linked KPI / Graph", Location = new Point(24, 80), AutoSize = true, Font = Theme.SmallBoldFont }, cboKpi,
                    new Label { Text = "KPI Value at Creation", Location = new Point(24, 140), AutoSize = true, Font = Theme.SmallBoldFont }, txtMetric,
                    new Label { Text = "Target Goal (optional)", Location = new Point(264, 140), AutoSize = true, Font = Theme.SmallBoldFont }, txtTarget,
                    new Label { Text = "Reporting Period", Location = new Point(24, 200), AutoSize = true, Font = Theme.SmallBoldFont }, txtPeriod,
                    new Label { Text = "Reason (based on KPI result)", Location = new Point(24, 260), AutoSize = true, Font = Theme.SmallBoldFont }, txtReason,
                    new Label { Text = "Recommended Action / Solution", Location = new Point(24, 360), AutoSize = true, Font = Theme.SmallBoldFont }, txtPlan,
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                dlg.ShowDialog(FindForm());
            }

            if (created)
            {
                MessageBox.Show(
                    FindForm(),
                    "Retention record saved to the database! Opening Retention Management so you can view and track it.",
                    "Retention record created",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                await ShowRetentionManagementDialogAsync();
            }
        }

        private async Task ShowRetentionManagementDialogAsync()
        {
            using (var dlg = new Form
            {
                Text = "Retention Management",
                Size = new Size(1060, 680),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Theme.PageBg,
                Font = Theme.BodyFont
            })
            using (var view = new RetentionManagementView { Dock = DockStyle.Fill })
            {
                dlg.Controls.Add(view);
                dlg.Shown += async (s, e) => await view.LoadScreenAsync();
                dlg.ShowDialog(FindForm());
            }
            await Task.CompletedTask;
        }

        private async Task ShowPromotionApprovalsDialogAsync()
        {
            using (var loyaltyCtrl = new CustomerLoyaltyController())
            using (var dlg = new Form
            {
                Text = "Admin Promotion Approvals & History",
                Size = new Size(1040, 650),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Theme.PageBg,
                Font = Theme.BodyFont
            })
            {
                var header = new PageHeader("Promotion approvals", "Review Manager promotion proposals, approve or reject with a reason, and view approval history.");
                var grid = new StyledGrid();
                var preview = new DetailPreviewBar(76);
                var footer = new ListFooter();
                var empty = new EmptyState("\u2605", "No promotion proposals in this view", "Switch filter to see approval history or wait for Manager proposals.");
                empty.Visible = false;

                var cboView = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 270 };
                cboView.Items.AddRange(new object[] { "Pending Approval", "Approval History (Approved / Rejected)", "All Promotions" });
                cboView.SelectedIndex = 0;
                Theme.ApplyInput(cboView);

                var btnApprove = new Button { Text = "Approve", Width = 96, Height = 32, Enabled = false };
                var btnReject = new Button { Text = "Reject", Width = 90, Height = 32, Enabled = false };
                var btnToggle = new Button { Text = "Deactivate", Width = 104, Height = 32, Enabled = false };
                var btnDetails = new Button { Text = "View details", Width = 108, Height = 32, Enabled = false };
                var btnDelete = new Button { Text = "Delete", Width = 84, Height = 32, Enabled = false };
                Theme.ApplyPrimaryButton(btnApprove);
                btnApprove.BackColor = Theme.Success;
                Theme.ApplyDangerOutlineButton(btnReject);
                Theme.ApplyOutlineButton(btnToggle);
                Theme.ApplyOutlineButton(btnDetails);
                Theme.ApplyDangerOutlineButton(btnDelete);

                var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.PageBg, Padding = new Padding(12, 6, 12, 6) };
                bar.Controls.Add(new Label { Text = "View:", AutoSize = true, Padding = new Padding(0, 6, 6, 0), ForeColor = Theme.TextSecondary });
                bar.Controls.Add(cboView);
                bar.Controls.Add(btnApprove);
                bar.Controls.Add(btnReject);
                bar.Controls.Add(btnToggle);
                bar.Controls.Add(btnDetails);
                bar.Controls.Add(btnDelete);

                Func<PromotionItem> getSelected = () =>
                {
                    object bound = null;
                    if (grid.CurrentRow != null && grid.CurrentRow.DataBoundItem != null)
                        bound = grid.CurrentRow.DataBoundItem;
                    else if (grid.SelectedRows.Count > 0 && grid.SelectedRows[0].DataBoundItem != null)
                        bound = grid.SelectedRows[0].DataBoundItem;
                    if (bound == null) return null;
                    var prop = bound.GetType().GetProperty("Source");
                    return prop != null ? prop.GetValue(bound, null) as PromotionItem : null;
                };

                Action bind = () =>
                {
                    int mode = cboView.SelectedIndex;
                    var filtered = loyaltyCtrl.Promotions.Where(p =>
                    {
                        if (mode == 0) return string.Equals(p.ApprovalStatus, "Pending Approval", StringComparison.OrdinalIgnoreCase);
                        if (mode == 1) return !string.Equals(p.ApprovalStatus, "Pending Approval", StringComparison.OrdinalIgnoreCase);
                        return true;
                    }).Select(p => new
                    {
                        Source = p,
                        Promotion = p.PromoName,
                        Discount = p.DiscountDisplay,
                        Target = p.TargetGroup,
                        Schedule = p.StartDate.ToString("MMM d") + " – " + p.EndDate.ToString("MMM d, yyyy"),
                        ProposedBy = string.IsNullOrWhiteSpace(p.ProposedByName) ? "\u2014" : p.ProposedByName,
                        Approval = string.IsNullOrWhiteSpace(p.ApprovalStatus) ? "Approved" : p.ApprovalStatus,
                        Active = p.IsActive ? "Yes" : "No",
                        ReviewedBy = string.IsNullOrWhiteSpace(p.ReviewedByName) ? "\u2014" : p.ReviewedByName,
                        RejectionReason = string.IsNullOrWhiteSpace(p.RejectionReason) ? "\u2014" : p.RejectionReason
                    }).ToList();

                    grid.DataSource = null;
                    grid.DataSource = filtered;
                    if (grid.Columns["Source"] != null) grid.Columns["Source"].Visible = false;
                    grid.Visible = filtered.Count > 0;
                    empty.Visible = filtered.Count == 0;
                    if (filtered.Count > 0 && grid.Rows.Count > 0)
                    {
                        grid.ClearSelection();
                        grid.Rows[0].Selected = true;
                        if (grid.Columns["Promotion"] != null && grid.Columns["Promotion"].Visible)
                            grid.CurrentCell = grid.Rows[0].Cells["Promotion"];
                    }
                    footer.UpdateCounts(filtered.Count, loyaltyCtrl.Promotions.Count, filtered.Count > 0 ? 1 : 0);
                };

                Action updateSel = () =>
                {
                    var p = getSelected();
                    bool has = p != null;
                    bool isPending = has && string.Equals(p.ApprovalStatus, "Pending Approval", StringComparison.OrdinalIgnoreCase);
                    bool isApproved = has && string.Equals(p.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase);
                    btnApprove.Enabled = isPending;
                    btnReject.Enabled = isPending;
                    btnToggle.Enabled = isApproved;
                    btnToggle.Text = has && !p.IsActive ? "Activate" : "Deactivate";
                    btnDetails.Enabled = has;
                    btnDelete.Enabled = has;
                    if (p == null)
                    {
                        preview.SetContent("Proposal details", "Select a promotion proposal to inspect its business reason and review history.");
                        return;
                    }
                    string title = p.PromoName + " (" + p.DiscountDisplay + " • " + p.TargetGroup + ")";
                    string body = "Category: " + (string.IsNullOrWhiteSpace(p.ReasonCategory) ? "General" : p.ReasonCategory)
                        + "  |  Reason: " + (string.IsNullOrWhiteSpace(p.Notes) ? "—" : p.Notes)
                        + (string.IsNullOrWhiteSpace(p.RejectionReason) ? "" : "  |  Rejection: " + p.RejectionReason);
                    preview.SetContent(title, body);
                };

                Action showDetailsPopup = () =>
                {
                    var p = getSelected();
                    if (p == null) return;
                    string msg = string.Format(
                        "Promotion: {0}\r\nDiscount: {1}\r\nTarget Group: {2}\r\nSchedule: {3:MMM d, yyyy} – {4:MMM d, yyyy}\r\n" +
                        "Approval Status: {5}\r\nActive: {6}\r\nProposed By: {7}\r\nReviewed By: {8}\r\n\r\n" +
                        "Reason Category: {9}\r\nBusiness Justification:\r\n{10}" +
                        "{11}",
                        p.PromoName, p.DiscountDisplay, p.TargetGroup, p.StartDate, p.EndDate,
                        string.IsNullOrWhiteSpace(p.ApprovalStatus) ? "Approved" : p.ApprovalStatus,
                        p.IsActive ? "Yes" : "No",
                        string.IsNullOrWhiteSpace(p.ProposedByName) ? "—" : p.ProposedByName,
                        string.IsNullOrWhiteSpace(p.ReviewedByName) ? "—" : p.ReviewedByName,
                        string.IsNullOrWhiteSpace(p.ReasonCategory) ? "General" : p.ReasonCategory,
                        string.IsNullOrWhiteSpace(p.Notes) ? "—" : p.Notes,
                        string.IsNullOrWhiteSpace(p.RejectionReason) ? "" : ("\r\n\r\nRejection Reason:\r\n" + p.RejectionReason));
                    MessageBox.Show(dlg, msg, "Promotion Proposal Details", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };

                Func<Task> reload = async () =>
                {
                    await loyaltyCtrl.LoadPromotionsAsync();
                    bind();
                    updateSel();
                };

                cboView.SelectedIndexChanged += (s, e) => { bind(); updateSel(); };
                grid.SelectionChanged += (s, e) => updateSel();
                grid.CellClick += (s, e) => updateSel();
                grid.RowEnter += (s, e) => updateSel();
                grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) showDetailsPopup(); };
                btnDetails.Click += (s, e) => showDetailsPopup();

                btnToggle.Click += async (s, e) =>
                {
                    var p = getSelected();
                    if (p == null) return;
                    try
                    {
                        await loyaltyCtrl.UpdatePromotionAsync(p.PromotionId, new PromotionItem
                        {
                            PromotionId = p.PromotionId,
                            PromoName = p.PromoName,
                            DiscountType = p.DiscountType,
                            DiscountValue = p.DiscountValue,
                            TargetGroup = p.TargetGroup,
                            StartDate = p.StartDate,
                            EndDate = p.EndDate,
                            IsActive = !p.IsActive,
                            Notes = p.Notes,
                            ReasonCategory = p.ReasonCategory
                        });
                        await reload();
                        ToastNotification.Show(dlg, !p.IsActive ? "Promotion activated." : "Promotion deactivated.");
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Toggle status", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                btnDelete.Click += async (s, e) =>
                {
                    var p = getSelected();
                    if (p == null) return;
                    if (!ConfirmDialog.Show(dlg, "Delete promotion", "Delete \"" + p.PromoName + "\" permanently?", "Delete"))
                        return;
                    try
                    {
                        await loyaltyCtrl.DeletePromotionAsync(p.PromotionId);
                        await reload();
                        ToastNotification.Show(dlg, "Promotion deleted.");
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Delete", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                btnApprove.Click += async (s, e) =>
                {
                    var p = getSelected();
                    if (p == null) return;
                    if (!ConfirmDialog.Show(dlg, "Approve promotion", "Approve \"" + p.PromoName + "\" (" + p.DiscountDisplay + ")?\r\nScheduled: " + p.StartDate.ToString("MMM d, yyyy") + " – " + p.EndDate.ToString("MMM d, yyyy"), "Approve"))
                        return;
                    try
                    {
                        await loyaltyCtrl.DecidePromotionAsync(p.PromotionId, true, null);
                        await reload();
                        ToastNotification.Show(dlg, "Promotion approved.");
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Approve", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                btnReject.Click += async (s, e) =>
                {
                    var p = getSelected();
                    if (p == null) return;
                    string rejReason = null;
                    using (var rd = new Form
                    {
                        Text = "Reject promotion proposal",
                        Size = new Size(440, 250),
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        StartPosition = FormStartPosition.CenterParent,
                        MaximizeBox = false,
                        MinimizeBox = false,
                        BackColor = Theme.CardBg,
                        Font = Theme.BodyFont
                    })
                    {
                        var txt = new TextBox { Location = new Point(20, 48), Width = 384, Height = 90, Multiline = true };
                        Theme.ApplyInput(txt);
                        var ok = new Button { Text = "Reject", Location = new Point(220, 154), Size = new Size(94, 34) };
                        var cancel = new Button { Text = "Cancel", Location = new Point(322, 154), Size = new Size(82, 34), DialogResult = DialogResult.Cancel };
                        Theme.ApplyDangerOutlineButton(ok);
                        Theme.ApplyOutlineButton(cancel);
                        ok.Click += (s2, e2) =>
                        {
                            if (string.IsNullOrWhiteSpace(txt.Text))
                            {
                                MessageBox.Show(rd, "Rejection reason is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                return;
                            }
                            rejReason = txt.Text.Trim();
                            rd.DialogResult = DialogResult.OK;
                            rd.Close();
                        };
                        rd.Controls.AddRange(new Control[]
                        {
                            new Label { Text = "Rejection reason (required):", Location = new Point(20, 20), AutoSize = true, Font = Theme.SmallBoldFont },
                            txt, ok, cancel
                        });
                        if (rd.ShowDialog(dlg) != DialogResult.OK) return;
                    }
                    try
                    {
                        await loyaltyCtrl.DecidePromotionAsync(p.PromotionId, false, rejReason);
                        await reload();
                        ToastNotification.Show(dlg, "Promotion rejected.");
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Reject", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                var card = new SurfaceCard();
                card.Controls.Add(empty);
                card.Controls.Add(grid);
                card.Controls.Add(preview);
                card.Controls.Add(footer);

                dlg.Controls.Add(card);
                dlg.Controls.Add(bar);
                dlg.Controls.Add(header);
                dlg.Shown += async (s, e) => await reload();
                dlg.ShowDialog(FindForm());
            }
        }
    }

}
