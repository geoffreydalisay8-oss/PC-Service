using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class AdminDashboardSnapshot
    {
        public List<BranchItem> Branches { get; set; }
        public List<UserItem> Managers { get; set; }
        public SalesReport Sales { get; set; }
        public List<ServiceHistoryItem> History { get; set; }
    }

    public sealed class DashboardController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();

        public async Task<List<ServiceRequestItem>> LoadRequestsAsync()
        {
            var items = await _client.GetAsync<List<ServiceRequestItem>>(_client.CompanyPath + "service-requests")
                ?? new List<ServiceRequestItem>();
            return items.OrderByDescending(x => x.RequestDate).ToList();
        }

        public async Task<List<TechnicianAssignmentItem>> LoadTechnicianAssignmentsAsync(int technicianId)
        {
            var items = await _client.GetAsync<List<TechnicianAssignmentItem>>(
                _client.CompanyPath + "technician-assignments?technicianId=" + technicianId)
                ?? new List<TechnicianAssignmentItem>();
            return items.OrderByDescending(x => x.AssignedDate).ToList();
        }

        public async Task<List<InventoryItem>> LoadInventoryAsync()
        {
            try
            {
                return await _client.GetAsync<List<InventoryItem>>(_client.CompanyPath + "inventory-items")
                    ?? new List<InventoryItem>();
            }
            catch { return new List<InventoryItem>(); }
        }

        public async Task<List<CustomerItem>> LoadCustomersAsync()
        {
            try
            {
                return await _client.GetAsync<List<CustomerItem>>(_client.CompanyPath + "customers")
                    ?? new List<CustomerItem>();
            }
            catch { return new List<CustomerItem>(); }
        }

        public async Task<List<CustomerLoyaltyItem>> LoadLoyaltyAsync()
        {
            try
            {
                return await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty")
                    ?? new List<CustomerLoyaltyItem>();
            }
            catch { return new List<CustomerLoyaltyItem>(); }
        }

        public async Task<List<BranchItem>> LoadBranchesAsync()
        {
            try
            {
                return await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches")
                    ?? new List<BranchItem>();
            }
            catch { return new List<BranchItem>(); }
        }

        public async Task<List<UserItem>> LoadUsersAsync()
        {
            try
            {
                return await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users")
                    ?? new List<UserItem>();
            }
            catch { return new List<UserItem>(); }
        }

        public async Task<AdminDashboardSnapshot> LoadAdminSnapshotAsync()
        {
            var from = Uri.EscapeDataString(DateTime.Today.AddDays(-30).ToUniversalTime().ToString("o"));
            var to = Uri.EscapeDataString(DateTime.Today.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));

            var branches = await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches") ?? new List<BranchItem>();
            var users = await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users") ?? new List<UserItem>();
            var sales = await _client.GetAsync<SalesReport>(_client.CompanyPath + "reports/sales?from=" + from + "&to=" + to)
                ?? new SalesReport { ByPaymentMethod = new List<SalesMethodRow>(), DailySales = new List<SalesTrendRow>() };
            var summary = await _client.GetAsync<ServiceSummary>(_client.CompanyPath + "reports/service-summary");

            return new AdminDashboardSnapshot
            {
                Branches = branches,
                Managers = users,
                Sales = sales,
                History = summary == null || summary.RecentHistory == null ? new List<ServiceHistoryItem>() : summary.RecentHistory
            };
        }

        public async Task<AdminRevenueChartsDto> LoadAdminRevenueChartsAsync(DateTime fromDate, DateTime toDate, int? branchId)
        {
            var from = Uri.EscapeDataString(fromDate.Date.ToUniversalTime().ToString("o"));
            var to = Uri.EscapeDataString(toDate.Date.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));
            var url = _client.CompanyPath + "reports/admin-revenue-charts?from=" + from + "&to=" + to;
            if (branchId.HasValue && branchId.Value > 0)
                url += "&branchId=" + branchId.Value;
            try
            {
                return await _client.GetAsync<AdminRevenueChartsDto>(url) ?? new AdminRevenueChartsDto();
            }
            catch { return new AdminRevenueChartsDto(); }
        }

        public async Task<KpiDrilldownDto> LoadKpiDrilldownAsync(string kpiKey, DateTime fromDate, DateTime toDate, int? branchId)
        {
            var from = Uri.EscapeDataString(fromDate.Date.ToUniversalTime().ToString("o"));
            var to = Uri.EscapeDataString(toDate.Date.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));
            var url = _client.CompanyPath + "reports/kpi-drilldown?kpi=" + Uri.EscapeDataString(kpiKey) + "&from=" + from + "&to=" + to;
            if (branchId.HasValue && branchId.Value > 0)
                url += "&branchId=" + branchId.Value;
            return await _client.GetAsync<KpiDrilldownDto>(url) ?? new KpiDrilldownDto
            {
                KpiKey = kpiKey,
                KpiTitle = kpiKey,
                PeriodLabel = fromDate.ToString("MMM dd, yyyy") + " – " + toDate.ToString("MMM dd, yyyy"),
                BranchLabel = "All branches",
                Description = "No data is available for this period."
            };
        }

        public static string BuildChartDescription(
            string title,
            bool isTimeSeries,
            bool formatAsCurrency,
            IList<PCServicesSystem.Views.Components.ChartDatum> items)
        {
            Func<decimal, string> fmt = v => formatAsCurrency ? "₱" + v.ToString("#,##0.00") : v.ToString("N0");
            string lower = (title ?? string.Empty).ToLowerInvariant();
            string fixedSentence;
            if (lower.Contains("sales over time"))
                fixedSentence = "This chart tracks paid sales revenue over time across the selected period.";
            else if (lower.Contains("device category"))
                fixedSentence = "This chart breaks down paid repair revenue by device category (Laptop, Desktop, Printer, Monitor, Tablet).";
            else if (lower.Contains("lowest-earning") || lower.Contains("best vs"))
                fixedSentence = "This chart ranks repair service types from highest-earning to lowest-earning revenue.";
            else if (lower.Contains("promo"))
                fixedSentence = "This chart compares paid revenue from promotional discounts against regular-priced repairs.";
            else if (lower.Contains("device brand"))
                fixedSentence = "This chart compares paid repair revenue across hardware brands.";
            else if (lower.Contains("status"))
                fixedSentence = "This chart shows the distribution of repair orders across each workflow status.";
            else if (lower.Contains("payment"))
                fixedSentence = "This chart breaks down total paid revenue by customer payment method.";
            else if (lower.Contains("technician") || lower.Contains("workload"))
                fixedSentence = "This chart compares completed service work logs recorded by each technician.";
            else if (lower.Contains("returning") || lower.Contains("retention"))
                fixedSentence = "This chart compares returning customers (2 or more orders) against one-time new customers.";
            else if (lower.Contains("customer activity"))
                fixedSentence = "This chart breaks down customers into Returning, New, and Inactive groups so you can spot low repeat visits or inactive customers needing a win-back promotion.";
            else if (lower.Contains("revenue by service"))
                fixedSentence = "This chart ranks repair services in your branch from highest-earning to lowest-earning revenue so you can spot services that need a promotion.";
            else if (lower.Contains("branch sales analysis"))
                fixedSentence = "This chart analyzes paid sales across all active branches so you can spot low-income branches that need a promotion.";
            else if (lower.Contains("branch"))
                fixedSentence = "This chart compares paid sales performance across active branches.";
            else if (lower.Contains("inventory"))
                fixedSentence = "This chart summarizes inventory items by stock availability status.";
            else if (lower.Contains("loyalty"))
                fixedSentence = "This chart shows enrolled loyalty members grouped by membership tier.";
            else
                fixedSentence = "This chart summarizes performance across the selected categories.";

            if (items == null || items.Count == 0)
                return fixedSentence + " No data was recorded in this period.";

            decimal total = items.Sum(x => x.Value);
            var ordered = items.OrderByDescending(x => x.Value).ToList();
            var top = ordered.First();
            decimal topShare = total > 0 ? (top.Value / total) * 100m : 0m;

            if (isTimeSeries && items.Count >= 2)
            {
                decimal avg = items.Average(x => x.Value);
                return string.Format(
                    "{0} Total recorded value is {1} across {2} period(s) (average {3} per period), peaking on {4} at {5}.",
                    fixedSentence, fmt(total), items.Count, fmt(avg), top.Label, fmt(top.Value));
            }

            return string.Format(
                "{0} Total recorded value is {1} across {2} group(s), led by {3} with {4} ({5:N1}% share).",
                fixedSentence, fmt(total), items.Count, top.Label, fmt(top.Value), topShare);
        }

        public async Task<List<RetentionActionDto>> LoadRetentionActionsAsync(string kpiKey = null, string status = null, int? branchId = null)
        {
            var qs = new List<string>();
            if (!string.IsNullOrWhiteSpace(kpiKey)) qs.Add("kpiKey=" + Uri.EscapeDataString(kpiKey));
            if (!string.IsNullOrWhiteSpace(status)) qs.Add("status=" + Uri.EscapeDataString(status));
            if (branchId.HasValue && branchId.Value > 0) qs.Add("branchId=" + branchId.Value);
            var url = _client.CompanyPath + "retention-actions" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
            try
            {
                return await _client.GetAsync<List<RetentionActionDto>>(url) ?? new List<RetentionActionDto>();
            }
            catch { return new List<RetentionActionDto>(); }
        }

        public Task CreateRetentionActionAsync(object payload)
        {
            return _client.PostAsync(_client.CompanyPath + "retention-actions", payload);
        }

        public Task UpdateRetentionActionAsync(int retentionActionId, object payload)
        {
            return _client.PutAsync(_client.CompanyPath + "retention-actions/" + retentionActionId, payload);
        }

        public Task DeleteRetentionActionAsync(int retentionActionId)
        {
            return _client.DeleteAsync(_client.CompanyPath + "retention-actions/" + retentionActionId);
        }

        public void Dispose() { _client.Dispose(); }
    }
}
