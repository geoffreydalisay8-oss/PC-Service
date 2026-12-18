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
    public sealed class GenerateReportView : ScreenBase
    {
        private readonly UserRole _role;
        private readonly ReportsController _controller = new ReportsController();
        private readonly ComboBox _reportType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 156 };
        private readonly DateTimePicker _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly DateTimePicker _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 118 };
        private readonly ComboBox _methodFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 136 };
        private readonly ComboBox _branchFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 156 };
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();

        public GenerateReportView(UserRole role)
        {
            _role = role;
            _from.Value = DateTime.Today.AddMonths(-1);
            _to.Value = DateTime.Today;

            var header = new PageHeader(
                "Generate report",
                "Filter operational reports and export as CSV or PDF.",
                "Generate preview",
                async (s, e) => await GenerateAsync());
            header.AddSecondaryAction("Generate CSV", (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "report"));
            header.AddSecondaryAction("Generate PDF", (s, e) => ExportPdf());

            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Theme.PageBg,
                WrapContents = true,
                AutoSize = true,
                Padding = new Padding(0, Theme.Space1, 0, Theme.Space2)
            };
            _reportType.Items.AddRange(new object[]
            {
                "Sales by method",
                "Daily sales",
                "Service history",
                "Repair status summary",
                "Technician workload"
            });
            if (_role == UserRole.Manager || !CurrentSession.AllowBranching)
            {
                _reportType.Items.Add("Inventory & low-stock");
                _reportType.Items.Add("Customer loyalty");
            }
            if (_role == UserRole.Admin && CurrentSession.AllowBranching)
            {
                _reportType.Items.Add("Branch summary");
            }
            _reportType.SelectedIndex = 0;
            _reportType.SelectedIndexChanged += async (s, e) => await GenerateAsync();
            Theme.ApplyInput(_reportType);

            _methodFilter.Items.AddRange(new object[] { "All methods", "Cash", "Card", "Bank Transfer", "E-Wallet" });
            _methodFilter.SelectedIndex = 0;
            Theme.ApplyInput(_methodFilter);

            filterBar.Controls.Add(new Label { Text = "Report", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(0, 6, 4, 0) });
            filterBar.Controls.Add(_reportType);
            filterBar.Controls.Add(new Label { Text = "From", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            filterBar.Controls.Add(_from);
            filterBar.Controls.Add(new Label { Text = "To", AutoSize = true, ForeColor = Theme.TextSecondary, Padding = new Padding(10, 6, 4, 0) });
            filterBar.Controls.Add(_to);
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
                b.Click += async (s, e) => { _from.Value = start; _to.Value = end; await GenerateAsync(); };
                filterBar.Controls.Add(b);
            };
            addPreset("Today", DateTime.Today, DateTime.Today);
            addPreset("This week", DateTime.Today.AddDays(-(int)DateTime.Today.DayOfWeek), DateTime.Today);
            addPreset("This month", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);
            addPreset("Last 30 days", DateTime.Today.AddDays(-30), DateTime.Today);

            var btnFilterCsv = new Button { Text = "CSV", AutoSize = true, Height = 28, Margin = new Padding(10, 0, 0, 0) };
            Theme.ApplyOutlineButton(btnFilterCsv);
            btnFilterCsv.Height = 28;
            btnFilterCsv.Click += (s, e) => ReportExporter.ExportGridToCsv(FindForm(), _grid, "sales-report");
            filterBar.Controls.Add(btnFilterCsv);

            var btnFilterPdf = new Button { Text = "PDF", AutoSize = true, Height = 28, Margin = new Padding(6, 0, 0, 0) };
            Theme.ApplyOutlineButton(btnFilterPdf);
            btnFilterPdf.Height = 28;
            btnFilterPdf.Click += (s, e) => ExportPdf();
            filterBar.Controls.Add(btnFilterPdf);

            _empty = new EmptyState("\u21E9", "No report generated yet", "Choose filters and click Generate preview.");
            _empty.Visible = true;
            _grid.Visible = false;

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(filterBar);
            Controls.Add(header);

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
            await GenerateAsync();
        }

        private async Task GenerateAsync()
        {
            if (_to.Value.Date < _from.Value.Date)
            {
                MessageBox.Show(FindForm(), "End date must be on or after start date.", "Generate report", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                int? branchId = _role == UserRole.Admin && _branchFilter.SelectedValue is int ? (int?)_branchFilter.SelectedValue : null;
                var selectedMethod = _methodFilter.SelectedIndex <= 0 ? null : _methodFilter.Text;
                var reportName = _reportType.Text;
                _grid.DataSource = null;

                if (reportName == "Sales by method")
                {
                    var sales = await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                    var rows = (sales.ByPaymentMethod ?? new List<SalesMethodRow>())
                        .Where(x => selectedMethod == null || string.Equals(x.PaymentMethod, selectedMethod, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    _grid.DataSource = rows;
                }
                else if (reportName == "Daily sales")
                {
                    var sales = await _controller.LoadSalesAsync(_from.Value, _to.Value, branchId);
                    _grid.DataSource = sales.DailySales ?? new List<SalesTrendRow>();
                }
                else if (reportName == "Service history")
                {
                    var history = await _controller.LoadServiceSummaryAsync();
                    var filtered = history.Where(x => x.PerformedDate.Date >= _from.Value.Date && x.PerformedDate.Date <= _to.Value.Date).ToList();
                    _grid.DataSource = filtered;
                }
                else if (reportName == "Repair status summary")
                {
                    var summary = await _controller.LoadFullServiceSummaryAsync();
                    _grid.DataSource = summary.StatusCounts ?? new List<StatusCountRow>();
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
                            Completed = g.Count(x => string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase)),
                            Overdue = g.Count(x => x.ExpectedCompletionDate.HasValue && x.ExpectedCompletionDate.Value.ToLocalTime().Date < DateTime.Today && !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                        })
                        .OrderByDescending(x => x.Assigned)
                        .ToList();
                    _grid.DataSource = rows;
                }
                else if (reportName == "Inventory & low-stock")
                {
                    var items = await _controller.LoadInventoryItemsAsync();
                    var rows = items.Select(x => new
                    {
                        Item = x.ItemName,
                        x.Category,
                        Type = x.ItemType,
                        InStock = x.QuantityInStock,
                        ReorderAt = x.ReorderLevel,
                        UnitPrice = x.UnitPrice,
                        StockValue = x.QuantityInStock * x.UnitPrice,
                        Status = x.QuantityInStock <= x.ReorderLevel ? "Low stock" : "Available"
                    }).OrderBy(x => x.InStock).ToList();
                    _grid.DataSource = rows;
                }
                else if (reportName == "Customer loyalty")
                {
                    var accounts = await _controller.LoadCustomerLoyaltyAsync();
                    var rows = accounts.Select(x => new
                    {
                        Customer = x.CustomerName,
                        Points = x.PointsBalance,
                        Tier = string.IsNullOrWhiteSpace(x.MembershipLevel) ? "Standard" : x.MembershipLevel,
                        EnrolledDate = x.EnrollmentDate
                    }).OrderByDescending(x => x.Points).ToList();
                    _grid.DataSource = rows;
                }
                else if (reportName == "Branch summary")
                {
                    var branches = await _controller.LoadBranchesAsync();
                    var rows = new List<object>();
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
                    }
                    _grid.DataSource = rows;
                }

                bool hasRows = _grid.Rows.Count > 0;
                _grid.Visible = hasRows;
                _empty.Visible = !hasRows;
                _footer.UpdateCounts(_grid.Rows.Count, _grid.Rows.Count, 0);
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Generate report", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ExportPdf()
        {
            if (_grid.Rows.Count == 0)
            {
                MessageBox.Show(FindForm(), "Generate a report with data before exporting PDF.", "Generate PDF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ReportExporter.ExportReportToPdf(
                FindForm(),
                _reportType.Text,
                "Range: " + _from.Value.ToString("MMM d, yyyy") + " to " + _to.Value.ToString("MMM d, yyyy") + "  |  Method: " + _methodFilter.Text,
                "Rows exported: " + _grid.Rows.Count,
                _grid);
        }
    }

}
