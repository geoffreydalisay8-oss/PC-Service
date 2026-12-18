using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class AssignmentsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<TechnicianAssignmentItem> Items { get; private set; } = new List<TechnicianAssignmentItem>();

        public async Task<List<TechnicianAssignmentItem>> LoadAsync(int technicianId)
        {
            Items = await _client.GetAsync<List<TechnicianAssignmentItem>>(
                _client.CompanyPath + "technician-assignments?technicianId=" + technicianId)
                ?? new List<TechnicianAssignmentItem>();
            return Items;
        }

        public List<TechnicianAssignmentItem> Filter(string query, string status)
        {
            IEnumerable<TechnicianAssignmentItem> q = Items;
            if (string.IsNullOrWhiteSpace(status) || string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                q = q.Where(x => !IsClosed(x.Status));
            }
            else if (!string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(status, "Overdue", StringComparison.OrdinalIgnoreCase))
                    q = q.Where(x => x.ExpectedCompletionDate.HasValue &&
                                     x.ExpectedCompletionDate.Value.ToLocalTime().Date <= DateTime.Today &&
                                     !IsClosed(x.Status));
                else
                    q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.RequestNumber) && x.RequestNumber.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.DeviceType) && x.DeviceType.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.DeviceBrand) && x.DeviceBrand.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.DeviceModel) && x.DeviceModel.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.ProblemDescription) && x.ProblemDescription.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task QuickUpdateStatusAsync(int serviceRequestId, string status, string remarks)
        {
            return _client.PutAsync(_client.CompanyPath + "service-requests/" + serviceRequestId + "/status", new
            {
                Status = status,
                ChangedByUserId = CurrentSession.UserId,
                Remarks = remarks
            });
        }

        private static bool IsClosed(string status)
        {
            var s = (status ?? "").ToLowerInvariant();
            return s.Contains("complete") || s.Contains("cancel");
        }

        public void Dispose() { _client.Dispose(); }
    }
}
