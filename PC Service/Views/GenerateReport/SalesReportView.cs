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
    public sealed class SalesReportView : ScreenBase
    {
        private readonly UserRole _role;
        private readonly ReportsController _controller = new ReportsController();
        private readonly DateTimePicker _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly DateTimePicker _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly ComboBox _methodFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 136 };
        private readonly ComboBox _branchFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 156 };
        private readonly ComboBox _reportType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 225 };
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont };

        // Tab 1: Sales (default)
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statCount;
        private readonly StatCardTile _statAvg;
        private readonly InteractiveChartPanel _salesChart;
        private readonly StyledGrid _salesGrid = new StyledGrid();
        private readonly ListFooter _salesFooter = new ListFooter();
        private readonly DetailPreviewBar _drillInfo = new DetailPreviewBar(48);

        // Tab 2: All reports (aligned with Dashboard + dynamic chart)
        private readonly InteractiveChartPanel _customChart;
        private readonly StyledGrid _customGrid = new StyledGrid();
        private readonly EmptyState _customEmpty;
        private readonly ListFooter _customFooter = new ListFooter();

        // Tab 4: Recent exports
        private readonly StyledGrid _exportsGrid = new StyledGrid();
        private readonly EmptyState _exportsEmpty;

        private List<ServiceHistoryItem> _history = new List<ServiceHistoryItem>();

        public SalesReportView(UserRole role)
        {
            _role = role;
            _from.Value = DateTime.Today.AddMonths(-1);
            _to.Value = DateTime.Today;

            var header = new PageHeader(
                "Reports",
                "Sales performance and exportable CRM operational reports.",
                "Apply filters",
                async (s, e) => await LoadAllAsync());
            header.AddSecondaryAction("Export CSV", (s, e) => ExportActiveCsv());
            header.AddSecondaryAction("Export PDF", (s, e) => ExportActivePdf());

            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Theme.PageBg,
                WrapContents = true,
                AutoSize = true,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space2)
            };
            filterBar.Controls.Add(new Label { Text = "From", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(0, 6, 4, 0) });
            filterBar.Controls.Add(_from);
            filterBar.Controls.Add(new Label { Text = "To", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            filterBar.Controls.Add(_to);

            _methodFilter.Items.AddRange(new object[] { "All methods", "Cash", "Card", "Bank Transfer", "E-Wallet" });
            _methodFilter.SelectedIndex = 0;
            _methodFilter.SelectedIndexChanged += async (s, e) => { BindSalesAndDeeperViews(); await LoadCustomReportAsync(); };
            Theme.ApplyInput(_methodFilter);
            filterBar.Controls.Add(new Label { Text = "Method", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            filterBar.Controls.Add(_methodFilter);

            if (_role == UserRole.Admin)
            {
                filterBar.Controls.Add(new Label { Text = "Branch", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
                Theme.ApplyInput(_branchFilter);
                filterBar.Controls.Add(_branchFilter);
            }

            Action<string, DateTime, DateTime> addPreset = (label, start, end) =>
            {
                var b = new Button { Text = label, AutoSize = true, Height = 28, Margin = new Padding(6, 0, 0, 0) };
                Theme.ApplyOutlineButton(b);
                b.Height = 28;
                b.Click += async (s, e) => { _from.Value = start; _to.Value = end; await LoadAllAsync(); };
                filterBar.Controls.Add(b);
            };
            addPreset("Today", DateTime.Today, DateTime.Today);
            addPreset("This week", DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today);
            addPreset("This month", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);
            addPreset("Last 30 days", DateTime.Today.AddDays(-30), DateTime.Today);

            // ---- Tab 1: Sales (default) ----
            var stats = new StatCardRow();
            _statTotal = stats.AddCard("Total sales", "\u20B10.00", Theme.Success);
            _statCount = stats.AddCard("Paid transactions", "0", Theme.Accent);
            _statAvg = stats.AddCard("Average sale", "\u20B10.00", Theme.PillProgressFg);

            _statTotal.SetClickAction((s, e) => { _methodFilter.SelectedIndex = 0; _drillInfo.SetContent("Total sales", "Total paid sales in selected range: " + _statTotal.ValueText); });
            _statCount.SetClickAction((s, e) => _drillInfo.SetContent("Paid transactions", _statCount.ValueText + " paid transaction(s) in selected range."));
            _statAvg.SetClickAction((s, e) => _drillInfo.SetContent("Average sale", "Average amount per payment: " + _statAvg.ValueText));

            _salesChart = new InteractiveChartPanel("Daily sales trend", "Click any point to inspect daily revenue", ChartKind.LineArea, true)
            {
                Dock = DockStyle.Top,
                Height = 175
            };
            _salesChart.SegmentClicked += (s, d) => _drillInfo.SetContent("Daily sales — " + d.Label, "Paid sales on " + d.Label + ": " + d.Value.ToString("C2", CultureInfo.CurrentCulture));

            var salesSpacer = new Panel { Dock = DockStyle.Top, Height = Theme.Space2, BackColor = Theme.PageBg };
            var salesTableCard = new SurfaceCard
            {
                Dock = DockStyle.Fill,
                MinimumSize = new Size(0, 220)
            };
            salesTableCard.Controls.Add(_salesGrid);
            salesTableCard.Controls.Add(_salesFooter);

            var salesTab = new TabPage("Sales") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2), AutoScroll = true };
            salesTab.Controls.Add(salesTableCard);
            salesTab.Controls.Add(salesSpacer);
            salesTab.Controls.Add(_drillInfo);
            salesTab.Controls.Add(_salesChart);
            salesTab.Controls.Add(stats);

            // ---- Tab 2: All reports (aligned with Dashboard charts + operational exports) ----
            if (_role == UserRole.Admin)
            {
                _reportType.Items.AddRange(new object[]
                {
                    "Sales by device category",
                    "Best vs. lowest-earning services",
                    "Promo vs. Regular sales",
                    "New vs. Returning Customer Revenue",
                    "Branch sales comparison",
                    "Inventory"
                });
            }
            else
            {
                _reportType.Items.AddRange(new object[]
                {
                    "Requests by status",
                    "Technician workload",
                    "New vs returning customers",
                    "Loyalty tier distribution",
                    "Payment methods",
                    "Inventory"
                });
            }
            _reportType.SelectedIndex = 0;
            _reportType.SelectedIndexChanged += async (s, e) => await LoadCustomReportAsync();
            Theme.ApplyInput(_reportType);

            var selectorBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Theme.PageBg,
                WrapContents = false,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
            };
            selectorBar.Controls.Add(new Label { Text = "Report type", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(0, 6, 8, 0) });
            selectorBar.Controls.Add(_reportType);

            _customChart = new InteractiveChartPanel("Report visual", "Updates per selected report", ChartKind.Donut, false)
            {
                Dock = DockStyle.Top,
                Height = 175
            };

            _customEmpty = new EmptyState("\u21E9", "No rows in this report", "Adjust the date range or choose another dataset.");
            _customEmpty.Visible = false;

            var customCard = new SurfaceCard();
            customCard.Controls.Add(_customEmpty);
            customCard.Controls.Add(_customGrid);
            customCard.Controls.Add(_customFooter);

            var exportTab = new TabPage("All reports") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            exportTab.Controls.Add(customCard);
            exportTab.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Theme.Space2, BackColor = Theme.PageBg });
            exportTab.Controls.Add(_customChart);
            exportTab.Controls.Add(selectorBar);

            // ---- Tab 4: Recent exports ----
            _exportsEmpty = new EmptyState("\u21E9", "No exports yet", "Export any report to CSV or PDF and it will appear here.");
            var exportsCard = new SurfaceCard();
            exportsCard.Controls.Add(_exportsEmpty);
            exportsCard.Controls.Add(_exportsGrid);
            var recentExportsTab = new TabPage("Recent exports") { BackColor = Theme.PageBg, Padding = new Padding(Theme.Space2) };
            recentExportsTab.Controls.Add(exportsCard);

            _tabs.TabPages.Add(salesTab);
            _tabs.TabPages.Add(exportTab);
            _tabs.TabPages.Add(recentExportsTab);

            Controls.Add(_tabs);
            Controls.Add(filterBar);
            Controls.Add(header);

            RefreshExportsGrid();
            _drillInfo.SetContent("Sales report", "Click any point on the Daily sales trend graph to inspect that day's sales.");
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            if (_role == UserRole.Admin && _branchFilter.Items.Count == 0)
            {
                try
                {
                    var branches = await _controller.LoadBranchesAsync();
                    var list = new List<BranchItem> { new BranchItem { BranchId = 0, BranchName = "All branches" } };
                    list.AddRange(branches);
                    _branchFilter.DataSource = list;
                    _branchFilter.DisplayMember = "BranchName";
                    _branchFilter.ValueMember = "BranchId";
                }
                catch { }
            }
            await LoadAllAsync();
        }

        private async Task LoadAllAsync()
        {
            if (_to.Value.Date < _from.Value.Date)
            {
                MessageBox.Show(FindForm(), "End date must be on or after start date.", "Reports", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                int? branchId = _role == UserRole.Admin && _branchFilter.SelectedValue is int ? (int?)_branchFilter.SelectedValue : null;
                await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                var allHistory = await _controller.LoadServiceSummaryAsync();
                _history = allHistory.Where(x => x.PerformedDate.Date >= _from.Value.Date && x.PerformedDate.Date <= _to.Value.Date).ToList();
                BindSalesAndDeeperViews();
                await LoadCustomReportAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Reports", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindSalesAndDeeperViews()
        {
            var report = _controller.CurrentSales;
            if (report == null) return;

            var selectedMethod = _methodFilter.SelectedIndex <= 0 ? null : _methodFilter.Text;
            var methods = (report.ByPaymentMethod ?? new List<SalesMethodRow>())
                .Where(x => selectedMethod == null || string.Equals(x.PaymentMethod, selectedMethod, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var daily = (report.DailySales ?? new List<SalesTrendRow>()).OrderBy(x => x.Date).ToList();

            decimal totalSales = selectedMethod == null ? report.TotalSales : methods.Sum(x => x.Amount);
            int txCount = selectedMethod == null ? report.TransactionCount : methods.Sum(x => x.Transactions);
            decimal avg = txCount > 0 ? totalSales / txCount : 0m;

            _statTotal.ValueText = totalSales.ToString("C2", CultureInfo.CurrentCulture);
            _statCount.ValueText = txCount.ToString();
            _statAvg.ValueText = avg.ToString("C2", CultureInfo.CurrentCulture);

            _salesGrid.DataSource = null;
            _salesGrid.DataSource = daily.Select(x => new
            {
                Date = x.Date.ToString("MMM d, yyyy"),
                Amount = x.Amount
            }).ToList();
            _salesFooter.UpdateCounts(daily.Count, daily.Count, 0);

            _salesChart.SetData(daily.Select(x => new ChartDatum { Key = x.Date.ToString("yyyy-MM-dd"), Label = x.Date.ToString("MMM d"), Value = x.Amount }));
        }

        private async Task LoadCustomReportAsync()
        {
            try
            {
                int? branchId = _role == UserRole.Admin && _branchFilter.SelectedValue is int ? (int?)_branchFilter.SelectedValue : null;
                var selectedMethod = _methodFilter.SelectedIndex <= 0 ? null : _methodFilter.Text;
                var reportName = _reportType.Text;
                _customGrid.DataSource = null;

                if (reportName == "Sales over time")
                {
                    var sales = _controller.CurrentSales ?? await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                    var daily = (sales.DailySales ?? new List<SalesTrendRow>()).OrderBy(x => x.Date).ToList();
                    _customGrid.DataSource = daily.Select(x => new
                    {
                        Date = x.Date.ToString("MMM d, yyyy"),
                        Revenue = x.Amount
                    }).ToList();
                    ConfigureCustomChart("1. Sales over time (\u20B1)", "Paid revenue trend in selected date range", ChartKind.LineArea, true);
                    _customChart.SetData(daily.Select(x => new ChartDatum { Key = x.Date.ToString("yyyy-MM-dd"), Label = x.Date.ToString("MMM d"), Value = x.Amount }));
                }
                else if (reportName == "Sales by device category" ||
                         reportName == "Best vs. lowest-earning services" ||
                         reportName == "Promo vs. Regular sales" ||
                         reportName == "New vs. Returning Customer Revenue")
                {
                    var adminCharts = await _controller.LoadAdminRevenueChartsAsync(_from.Value, _to.Value, branchId);
                    if (reportName == "Sales by device category")
                        BindAdminChartReport("2. Sales by device category (\u20B1)", "Laptop, Desktop, Printer, Monitor, Tablet", ChartKind.Donut, adminCharts.SalesByDeviceCategory, "Device Category");
                    else if (reportName == "Best vs. lowest-earning services")
                        BindAdminChartReport("3. Best vs. lowest-earning services (\u20B1)", "Ranked service types by revenue", ChartKind.HorizontalBar, adminCharts.ServicesByRevenue, "Service Type");
                    else if (reportName == "Promo vs. Regular sales")
                        BindAdminChartReport("4. Promo vs. Regular sales (\u20B1)", "Promotional vs regular-priced revenue", ChartKind.Donut, adminCharts.PromoVsRegular, "Sales Type");
                    else
                        BindAdminChartReport("5. New vs. Returning Customer Revenue (\u20B1)", "Repeat vs first-time customer revenue", ChartKind.HorizontalBar, adminCharts.SalesByDeviceBrand, "Customer Segment");
                }
                else if (reportName == "Sales")
                {
                    var sales = _controller.CurrentSales ?? await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                    var methods = (sales.ByPaymentMethod ?? new List<SalesMethodRow>())
                        .Where(x => selectedMethod == null || string.Equals(x.PaymentMethod, selectedMethod, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    _customGrid.DataSource = methods;
                    _customChart.Visible = true;
                    _customChart.SetData(methods.Select(x => new ChartDatum { Key = x.PaymentMethod, Label = x.PaymentMethod, Value = x.Amount }));
                }
                else if (reportName == "Requests by status")
                {
                    var reqs = await _controller.LoadRequestsAsync();
                    var filtered = reqs
                        .Where(r => r.RequestDate.ToLocalTime().Date >= _from.Value.Date && r.RequestDate.ToLocalTime().Date <= _to.Value.Date)
                        .Where(r => !branchId.HasValue || branchId.Value <= 0 || r.BranchId == branchId.Value)
                        .ToList();
                    int total = Math.Max(1, filtered.Count);
                    var grouped = filtered
                        .GroupBy(r => string.IsNullOrWhiteSpace(r.Status) ? "Pending" : r.Status)
                        .OrderByDescending(g => g.Count())
                        .ToList();
                    _customGrid.DataSource = grouped.Select(g => new
                    {
                        Status = g.Key,
                        Requests = g.Count(),
                        Share = ((decimal)g.Count() * 100m / total).ToString("0.0") + "%"
                    }).ToList();
                    _customChart.Visible = true;
                    _customChart.SetData(grouped.Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() }));
                }
                else if (reportName == "Payment methods")
                {
                    var sales = _controller.CurrentSales ?? await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                    var methods = (sales.ByPaymentMethod ?? new List<SalesMethodRow>())
                        .Where(x => selectedMethod == null || string.Equals(x.PaymentMethod, selectedMethod, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    _customGrid.DataSource = methods;
                    if (_customGrid.Columns["PaymentMethod"] != null) _customGrid.Columns["PaymentMethod"].HeaderText = "Payment method";
                    _customChart.Visible = true;
                    _customChart.SetData(methods.Select(x => new ChartDatum { Key = x.PaymentMethod, Label = x.PaymentMethod, Value = x.Amount }));
                }
                else if (reportName == "Inventory")
                {
                    var items = await _controller.LoadInventoryItemsAsync();
                    _customGrid.DataSource = items.Select(x => new
                    {
                        SKU = string.IsNullOrWhiteSpace(x.SKU) ? "\u2014" : x.SKU,
                        Item = x.ItemName,
                        x.Category,
                        Quantity = x.QuantityInStock,
                        ReorderLevel = x.ReorderLevel,
                        Status = x.QuantityInStock <= 0 ? "Out of stock" : (x.QuantityInStock <= x.ReorderLevel ? "Low stock" : "In stock")
                    }).OrderBy(x => x.Quantity).ToList();
                    ConfigureCustomChart("Inventory stock status", "In stock vs low/out of stock", ChartKind.Donut, false);
                    _customChart.SetData(new[]
                    {
                        new ChartDatum { Key = "In stock", Label = "In stock", Value = items.Count(x => x.QuantityInStock > x.ReorderLevel) },
                        new ChartDatum { Key = "Low stock", Label = "Low stock", Value = items.Count(x => x.QuantityInStock > 0 && x.QuantityInStock <= x.ReorderLevel) },
                        new ChartDatum { Key = "Out of stock", Label = "Out of stock", Value = items.Count(x => x.QuantityInStock <= 0) }
                    });
                }
                else if (reportName == "Loyalty tier distribution")
                {
                    var accounts = await _controller.LoadCustomerLoyaltyAsync();
                    _customGrid.DataSource = accounts.Select(x => new
                    {
                        Customer = x.CustomerName,
                        Points = x.PointsBalance,
                        Tier = string.IsNullOrWhiteSpace(x.MembershipLevel) ? "Standard" : x.MembershipLevel,
                        EnrolledDate = x.EnrollmentDate
                    }).OrderByDescending(x => x.Points).ToList();
                    _customChart.Visible = true;
                    _customChart.SetData(accounts.GroupBy(x => string.IsNullOrWhiteSpace(x.MembershipLevel) ? "Standard" : x.MembershipLevel)
                        .Select(g => new ChartDatum { Key = g.Key, Label = g.Key, Value = g.Count() }));
                }
                else if (reportName == "New vs returning customers")
                {
                    var settings = LoyaltySettingsStore.Load();
                    var customers = await _controller.LoadCustomersAsync();
                    var reqs = await _controller.LoadRequestsAsync();
                    var rows = customers.Select(c =>
                    {
                        var cr = reqs.Where(r => r.CustomerId == c.CustomerId).ToList();
                        DateTime? last = cr.Count > 0 ? (DateTime?)cr.Max(r => r.RequestDate).ToLocalTime() : null;
                        int days = last.HasValue ? Math.Max(0, (int)(DateTime.Today - last.Value.Date).TotalDays) : 0;
                        string status = (last.HasValue && days >= settings.InactivityDays) ? "Inactive" : (cr.Count >= 2 ? "Returning" : "New");
                        return new { Customer = c.FullName, Phone = c.ContactNumber, Visits = cr.Count, LastVisit = last, Status = status };
                    }).OrderByDescending(x => x.Visits).ToList();
                    _customGrid.DataSource = rows;
                    _customChart.Visible = true;
                    _customChart.SetData(new[]
                    {
                        new ChartDatum { Key = "Returning", Label = "Returning", Value = rows.Count(x => x.Status == "Returning") },
                        new ChartDatum { Key = "New", Label = "New", Value = rows.Count(x => x.Status == "New") },
                        new ChartDatum { Key = "Inactive", Label = "Inactive", Value = rows.Count(x => x.Status == "Inactive") }
                    });
                }
                else if (reportName == "Technician workload")
                {
                    var assignments = await _controller.LoadTechnicianAssignmentsAsync();
                    var rows = assignments
                        .GroupBy(x => string.IsNullOrWhiteSpace(x.TechnicianName) ? "Unassigned" : x.TechnicianName)
                        .Select(g => new
                        {
                            Technician = g.Key,
                            Assigned = g.Count(),
                            InProgress = g.Count(x => string.Equals(x.Status, "In Progress", StringComparison.OrdinalIgnoreCase)),
                            ReadyOrCompleted = g.Count(x => string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase)),
                            Overdue = g.Count(x => x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date < DateTime.Today && !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                        }).OrderByDescending(x => x.ReadyOrCompleted).ToList();
                    _customGrid.DataSource = rows;
                    _customChart.Visible = true;
                    _customChart.SetData(rows.Select(x => new ChartDatum { Key = x.Technician, Label = x.Technician, Value = x.ReadyOrCompleted }));
                }
                else if (reportName == "Branch sales comparison")
                {
                    var branches = await _controller.LoadBranchesAsync();
                    var rows = new List<object>();
                    var chartPoints = new List<ChartDatum>();
                    foreach (var b in branches)
                    {
                        var branchSales = await _controller.LoadSalesAsync(_from.Value, _to.Value, b.BranchId);
                        rows.Add(new
                        {
                            Branch = b.BranchName,
                            b.Address,
                            Contact = b.ContactNumber,
                            Status = b.IsActive ? "Active" : "Inactive",
                            Transactions = branchSales.TransactionCount,
                            TotalSales = branchSales.TotalSales
                        });
                        chartPoints.Add(new ChartDatum { Key = b.BranchName, Label = b.BranchName, Value = branchSales.TotalSales });
                    }
                    _customGrid.DataSource = rows;
                    ConfigureCustomChart("6. Branch sales comparison (\u20B1)", "Paid sales by branch", ChartKind.HorizontalBar, true);
                    _customChart.SetData(chartPoints);
                }

                bool hasRows = _customGrid.Rows.Count > 0;
                _customGrid.Visible = hasRows;
                _customEmpty.Visible = !hasRows;
                _customFooter.UpdateCounts(_customGrid.Rows.Count, _customGrid.Rows.Count, 0);
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Reports", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ConfigureCustomChart(string title, string subtitle, ChartKind kind, bool formatAsCurrency)
        {
            _customChart.Visible = true;
            _customChart.Title = title;
            _customChart.Subtitle = subtitle;
            _customChart.Kind = kind;
            _customChart.FormatAsCurrency = formatAsCurrency;
        }

        private void BindAdminChartReport(string title, string subtitle, ChartKind kind, List<KpiChartPointDto> points, string labelHeader)
        {
            var list = points ?? new List<KpiChartPointDto>();
            decimal total = list.Sum(x => x.Value);
            _customGrid.DataSource = list.Select(x => new
            {
                Category = x.Label,
                Revenue = x.Value,
                Share = total > 0m ? ((x.Value * 100m) / total).ToString("0.0") + "%" : "0.0%"
            }).ToList();
            if (_customGrid.Columns["Category"] != null)
                _customGrid.Columns["Category"].HeaderText = labelHeader;
            ConfigureCustomChart(title, subtitle, kind, true);
            _customChart.SetData(list.Select(x => new ChartDatum { Key = x.Key, Label = x.Label, Value = x.Value }));
        }

        private void RefreshExportsGrid()
        {
            var items = RecentExportsStore.GetAll();
            _exportsGrid.DataSource = null;
            _exportsGrid.DataSource = items;
            _exportsGrid.Visible = items.Count > 0;
            _exportsEmpty.Visible = items.Count == 0;
        }

        private DataGridView ActiveExportGrid { get { return _tabs.SelectedIndex == 1 ? (DataGridView)_customGrid : _salesGrid; } }

        private void ExportActiveCsv()
        {
            string name = _tabs.SelectedIndex == 1 ? _reportType.Text : "Sales Report";
            string prefix = name.ToLowerInvariant().Replace(" ", "-");
            ReportExporter.ExportGridToCsv(FindForm(), ActiveExportGrid, prefix);
            RecentExportsStore.Add(name, "CSV", _from.Value.ToString("MMM d, yyyy") + " - " + _to.Value.ToString("MMM d, yyyy"));
            RefreshExportsGrid();
        }

        private void ExportActivePdf()
        {
            var grid = ActiveExportGrid;
            string title = _tabs.SelectedIndex == 1 ? _reportType.Text : "Sales Report";
            string range = _from.Value.ToString("MMM d, yyyy") + " to " + _to.Value.ToString("MMM d, yyyy");
            string summary = _tabs.SelectedIndex == 1
                ? "Rows exported: " + grid.Rows.Count
                : "Total Sales: " + _statTotal.ValueText + "   |   Transactions: " + _statCount.ValueText + "   |   Average Sale: " + _statAvg.ValueText;
            ReportExporter.ExportReportToPdf(
                FindForm(),
                title,
                "Range: " + range + "  |  Method: " + _methodFilter.Text,
                summary,
                grid);
            RecentExportsStore.Add(title, "PDF", range);
            RefreshExportsGrid();
        }
    }

}
