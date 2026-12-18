using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class ServiceHistoryController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<ServiceHistoryItem> Items { get; private set; } = new List<ServiceHistoryItem>();

        public async Task<List<ServiceHistoryItem>> LoadAsync(UserRole role)
        {
            var path = _client.CompanyPath + "reports/service-summary";
            if (role == UserRole.Technician) path += "?technicianId=" + CurrentSession.UserId;
            var summary = await _client.GetAsync<ServiceSummary>(path);
            Items = summary == null || summary.RecentHistory == null
                ? new List<ServiceHistoryItem>()
                : summary.RecentHistory.OrderByDescending(x => x.PerformedDate).ToList();
            foreach (var item in Items)
            {
                if (string.IsNullOrWhiteSpace(item.Status))
                    item.Status = "Completed";
            }
            return Items;
        }

        public List<ServiceHistoryItem> Filter(string query, DateTime? fromDate = null, DateTime? toDate = null, string deviceType = null, string technicianName = null, string status = null)
        {
            IEnumerable<ServiceHistoryItem> q = Items;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.Status ?? "", status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (fromDate.HasValue) q = q.Where(x => x.PerformedDate.Date >= fromDate.Value.Date);
            if (toDate.HasValue) q = q.Where(x => x.PerformedDate.Date <= toDate.Value.Date);
            if (!string.IsNullOrWhiteSpace(deviceType) && !string.Equals(deviceType, "All devices", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => !string.IsNullOrEmpty(x.Device) && x.Device.IndexOf(deviceType.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
            if (!string.IsNullOrWhiteSpace(technicianName) && !string.Equals(technicianName, "All technicians", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.TechnicianName ?? "", technicianName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(query)) return q.ToList();
            var t = query.Trim();
            return q.Where(x =>
                (!string.IsNullOrEmpty(x.RequestNumber) && x.RequestNumber.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.CustomerName) && x.CustomerName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.Device) && x.Device.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.SerialNumber) && x.SerialNumber.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.Description) && x.Description.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.Remarks) && x.Remarks.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                (!string.IsNullOrEmpty(x.TechnicianName) && x.TechnicianName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                x.ServiceRequestId.ToString().IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        public void Dispose() { _client.Dispose(); }
    }
}
