using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class RecentExportEntry
    {
        public DateTime ExportedAt { get; set; }
        public string ReportName { get; set; }
        public string Format { get; set; }
        public string DateRange { get; set; }
        public string ExportedBy { get; set; }
    }

    public static class RecentExportsStore
    {
        private static readonly List<RecentExportEntry> _entries = new List<RecentExportEntry>();
        public static void Add(string reportName, string format, string dateRange)
        {
            _entries.Insert(0, new RecentExportEntry
            {
                ExportedAt = DateTime.Now,
                ReportName = reportName,
                Format = format,
                DateRange = dateRange,
                ExportedBy = CurrentSession.Username ?? "User"
            });
            if (_entries.Count > 25) _entries.RemoveAt(_entries.Count - 1);
        }
        public static List<RecentExportEntry> GetAll() { return _entries.ToList(); }
    }

    public sealed class ReportsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public SalesReport CurrentSales { get; private set; }
        public List<BranchItem> Branches { get; private set; } = new List<BranchItem>();

        public async Task<List<BranchItem>> LoadBranchesAsync()
        {
            Branches = await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches")
                ?? new List<BranchItem>();
            return Branches;
        }

        public async Task<SalesReport> LoadSalesAsync(DateTime fromDate, DateTime toDate, int? branchId)
        {
            var from = Uri.EscapeDataString(fromDate.Date.ToUniversalTime().ToString("o"));
            var to = Uri.EscapeDataString(toDate.Date.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));
            var url = _client.CompanyPath + "reports/sales?from=" + from + "&to=" + to;
            if (branchId.HasValue && branchId.Value > 0)
                url += "&branchId=" + branchId.Value;
            CurrentSales = await _client.GetAsync<SalesReport>(url) ?? new SalesReport
            {
                ByPaymentMethod = new List<SalesMethodRow>(),
                DailySales = new List<SalesTrendRow>()
            };
            return CurrentSales;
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

        public async Task<List<ServiceHistoryItem>> LoadServiceSummaryAsync()
        {
            var summary = await LoadFullServiceSummaryAsync();
            return summary.RecentHistory ?? new List<ServiceHistoryItem>();
        }

        public async Task<ServiceSummary> LoadFullServiceSummaryAsync()
        {
            return await _client.GetAsync<ServiceSummary>(_client.CompanyPath + "reports/service-summary")
                ?? new ServiceSummary { StatusCounts = new List<StatusCountRow>(), RecentHistory = new List<ServiceHistoryItem>() };
        }

        public async Task<List<TechnicianAssignmentItem>> LoadTechnicianAssignmentsAsync()
        {
            try
            {
                return await _client.GetAsync<List<TechnicianAssignmentItem>>(_client.CompanyPath + "technician-assignments")
                    ?? new List<TechnicianAssignmentItem>();
            }
            catch { return new List<TechnicianAssignmentItem>(); }
        }

        public async Task<List<InventoryItem>> LoadInventoryItemsAsync()
        {
            try
            {
                return await _client.GetAsync<List<InventoryItem>>(_client.CompanyPath + "inventory-items")
                    ?? new List<InventoryItem>();
            }
            catch { return new List<InventoryItem>(); }
        }

        public async Task<List<CustomerLoyaltyItem>> LoadCustomerLoyaltyAsync()
        {
            try
            {
                return await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty")
                    ?? new List<CustomerLoyaltyItem>();
            }
            catch { return new List<CustomerLoyaltyItem>(); }
        }

        public async Task<List<PaymentItem>> LoadPaymentsAsync()
        {
            try
            {
                return await _client.GetAsync<List<PaymentItem>>(_client.CompanyPath + "payments")
                    ?? new List<PaymentItem>();
            }
            catch { return new List<PaymentItem>(); }
        }

        public async Task<List<ServiceRequestItem>> LoadRequestsAsync()
        {
            try
            {
                return await _client.GetAsync<List<ServiceRequestItem>>(_client.CompanyPath + "service-requests")
                    ?? new List<ServiceRequestItem>();
            }
            catch { return new List<ServiceRequestItem>(); }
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

        public void Dispose() { _client.Dispose(); }
    }
}
