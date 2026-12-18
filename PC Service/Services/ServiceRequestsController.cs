using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Controllers
{
    public sealed class FollowUpTaskItem
    {
        public int Id { get; set; }
        public string CustomerName { get; set; }
        public string RequestNumber { get; set; }
        public string TaskType { get; set; }
        public DateTime DueDate { get; set; }
        public bool IsCompleted { get; set; }
    }

    /// <summary>Persistent store for follow-up tasks generated on device release (3 days) and complaint resolution (2 days).</summary>
    public static class FollowUpTaskStore
    {
        private static int _nextId = 1;
        private static bool _loaded;
        private static readonly List<FollowUpTaskItem> _tasks = new List<FollowUpTaskItem>();

        private static string FilePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCServicesSystem");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "followup-tasks.tsv");
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        var parts = line.Split('\t');
                        if (parts.Length < 6) continue;
                        int id; DateTime due; bool done;
                        if (!int.TryParse(parts[0], out id)) continue;
                        if (!DateTime.TryParse(parts[4], out due)) due = DateTime.Today;
                        bool.TryParse(parts[5], out done);
                        _tasks.Add(new FollowUpTaskItem
                        {
                            Id = id,
                            CustomerName = parts[1],
                            RequestNumber = parts[2],
                            TaskType = parts[3],
                            DueDate = due,
                            IsCompleted = done
                        });
                        if (id >= _nextId) _nextId = id + 1;
                    }
                    return;
                }
            }
            catch { }

            // Seed initial sample follow-ups so Staff can test Follow-ups right away
            _tasks.Add(new FollowUpTaskItem { Id = _nextId++, CustomerName = "Maria Santos", RequestNumber = "SR-2026-0198", TaskType = "Check satisfaction and ask for rating", DueDate = DateTime.Today, IsCompleted = false });
            _tasks.Add(new FollowUpTaskItem { Id = _nextId++, CustomerName = "Juan Dela Cruz", RequestNumber = "SR-2026-0199", TaskType = "Post-repair check-in (laptop fan & thermal paste)", DueDate = DateTime.Today.AddDays(1), IsCompleted = false });
            _tasks.Add(new FollowUpTaskItem { Id = _nextId++, CustomerName = "Carlo Mendoza", RequestNumber = "SR-2026-0201", TaskType = "Confirm SSD upgrade performance", DueDate = DateTime.Today.AddDays(2), IsCompleted = false });
            Save();
        }

        private static void Save()
        {
            try
            {
                var lines = _tasks.Select(x => string.Join("\t",
                    x.Id,
                    (x.CustomerName ?? "").Replace("\t", " "),
                    (x.RequestNumber ?? "").Replace("\t", " "),
                    (x.TaskType ?? "").Replace("\t", " "),
                    x.DueDate.ToString("yyyy-MM-dd"),
                    x.IsCompleted));
                File.WriteAllLines(FilePath, lines);
            }
            catch { }
        }

        public static IReadOnlyList<FollowUpTaskItem> GetPending()
        {
            EnsureLoaded();
            return _tasks.Where(x => !x.IsCompleted).OrderBy(x => x.DueDate).ToList();
        }

        public static void Add(string customerName, string requestNumber, string taskType, int dueInDays)
        {
            EnsureLoaded();
            _tasks.Add(new FollowUpTaskItem
            {
                Id = _nextId++,
                CustomerName = customerName ?? "Customer",
                RequestNumber = requestNumber ?? "\u2014",
                TaskType = taskType,
                DueDate = DateTime.Today.AddDays(dueInDays),
                IsCompleted = false
            });
            Save();
        }

        public static void MarkDone(int id)
        {
            EnsureLoaded();
            var task = _tasks.FirstOrDefault(x => x.Id == id);
            if (task != null)
            {
                task.IsCompleted = true;
                Save();
            }
        }

        public static void Reschedule(int id, int addDays)
        {
            EnsureLoaded();
            var task = _tasks.FirstOrDefault(x => x.Id == id);
            if (task != null)
            {
                task.DueDate = DateTime.Today.AddDays(Math.Max(1, addDays));
                Save();
            }
        }

        public static void SyncReadyForPickup(IEnumerable<ServiceRequestItem> allRequests)
        {
            EnsureLoaded();
            if (allRequests == null) return;
            var readyByReq = allRequests
                .Where(x => string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(x => x.RequestNumber ?? ("#" + x.ServiceRequestId), StringComparer.OrdinalIgnoreCase);

            bool changed = false;

            // Auto-complete pickup reminders whose requests are no longer Ready for Pickup
            foreach (var t in _tasks.Where(x => !x.IsCompleted &&
                x.TaskType != null && x.TaskType.IndexOf("Ready for Pickup", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (!readyByReq.ContainsKey(t.RequestNumber ?? ""))
                {
                    t.IsCompleted = true;
                    changed = true;
                }
            }

            // Ensure every Ready for Pickup request has a pickup follow-up task
            foreach (var kv in readyByReq)
            {
                bool exists = _tasks.Any(x =>
                    string.Equals(x.RequestNumber, kv.Key, StringComparison.OrdinalIgnoreCase) &&
                    x.TaskType != null && x.TaskType.IndexOf("Ready for Pickup", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!exists)
                {
                    _tasks.Add(new FollowUpTaskItem
                    {
                        Id = _nextId++,
                        CustomerName = kv.Value.CustomerName ?? "Customer",
                        RequestNumber = kv.Key,
                        TaskType = "Notify customer \u2014 Ready for Pickup",
                        DueDate = DateTime.Today,
                        IsCompleted = false
                    });
                    changed = true;
                }
            }

            if (changed) Save();
        }
    }

    public sealed class ServiceRequestsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<ServiceRequestItem> AllItems { get; private set; } = new List<ServiceRequestItem>();

        public async Task<List<ServiceRequestItem>> LoadAsync()
        {
            AllItems = await _client.GetAsync<List<ServiceRequestItem>>(_client.CompanyPath + "service-requests")
                ?? new List<ServiceRequestItem>();
            AllItems = AllItems.OrderByDescending(x => x.RequestDate).ToList();
            return AllItems;
        }

        public List<ServiceRequestItem> Filter(string query, string status)
        {
            IEnumerable<ServiceRequestItem> q = AllItems;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(status, "Overdue", StringComparison.OrdinalIgnoreCase))
                    q = q.Where(x => x.IsOverdue);
                else if (string.Equals(status, "Unassigned", StringComparison.OrdinalIgnoreCase))
                    q = q.Where(x => !x.IsClosed && string.IsNullOrWhiteSpace(x.AssignedTechnicians));
                else
                    q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(query))
            {
                var term = query.Trim();
                q = q.Where(x =>
                    Contains(x.RequestNumber, term) ||
                    Contains(x.CustomerName, term) ||
                    Contains(x.DeviceBrand, term) ||
                    Contains(x.DeviceModel, term) ||
                    Contains(x.ProblemDescription, term) ||
                    Contains(x.AssignedTechnicians, term));
            }
            return q.ToList();
        }

        public Task CreateAsync(CreateServiceRequestData payload)
        {
            return _client.PostAsync(_client.CompanyPath + "service-requests", payload);
        }

        public async Task<List<ServiceTypeItem>> LoadActiveServiceTypesAsync()
        {
            var list = await _client.GetAsync<List<ServiceTypeItem>>(_client.CompanyPath + "service-types")
                ?? new List<ServiceTypeItem>();
            return list.Where(x => x.IsActive).OrderBy(x => x.ServiceName).ToList();
        }

        public Task UpdateAsync(
            int serviceRequestId,
            int? serviceTypeId,
            string deviceType,
            string deviceBrand,
            string deviceModel,
            string serialNumber,
            string problemDescription,
            DateTime? expectedCompletionDate,
            string remarks)
        {
            return _client.PutAsync(_client.CompanyPath + "service-requests/" + serviceRequestId, new
            {
                ServiceTypeId = serviceTypeId,
                DeviceType = deviceType,
                DeviceBrand = deviceBrand,
                DeviceModel = deviceModel,
                SerialNumber = serialNumber,
                ProblemDescription = problemDescription,
                ExpectedCompletionDate = expectedCompletionDate,
                Remarks = remarks
            });
        }

        public Task UpdateStatusAsync(int serviceRequestId, string status, string remarks)
        {
            return _client.PutAsync(_client.CompanyPath + "service-requests/" + serviceRequestId + "/status", new
            {
                Status = status,
                ChangedByUserId = CurrentSession.UserId,
                Remarks = remarks
            });
        }

        public Task LogNotificationAsync(string requestNumber, string templateKey, string message)
        {
            return _client.PostAsync(_client.CompanyPath + "customer-loyalty/notify", new
            {
                RequestNumber = requestNumber,
                Channel = "SMS/Email",
                TemplateKey = templateKey,
                Message = message
            });
        }

        public async Task<CustomerPopup> BuildCustomerPopupAsync(int customerId, string fallbackName)
        {
            CustomerItem customer = null;
            try { customer = await _client.GetAsync<CustomerItem>(_client.CompanyPath + "customers/" + customerId); }
            catch { }

            var custRequests = AllItems.Where(x => x.CustomerId == customerId).OrderByDescending(x => x.RequestDate).ToList();
            int completedCount = custRequests.Count(x => string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase));
            var lastVisit = custRequests.Select(x => (DateTime?)x.RequestDate).FirstOrDefault();
            string status = !lastVisit.HasValue || (DateTime.UtcNow - lastVisit.Value.ToUniversalTime()).TotalDays > 90
                ? "Inactive"
                : (completedCount >= 2 ? "Returning" : "New");

            var events = new List<TimelineEvent>();
            foreach (var r in custRequests)
            {
                events.Add(new TimelineEvent
                {
                    Timestamp = r.RequestDate,
                    Title = "Service request " + r.RequestNumber + " (" + r.Status + ")",
                    Detail = (r.DeviceBrand + " " + r.DeviceModel).Trim() + " \u2014 " + (r.ProblemDescription ?? ""),
                    Category = r.Status
                });
                if (r.ActualCompletionDate.HasValue)
                {
                    events.Add(new TimelineEvent
                    {
                        Timestamp = r.ActualCompletionDate.Value,
                        Title = "Completed " + r.RequestNumber,
                        Detail = "Final/Estimated: " + (r.FinalCost ?? r.EstimatedCost).ToString("C2") + " | Balance: " + r.BalanceDue.ToString("C2"),
                        Category = "Completed"
                    });
                }
            }

            return new CustomerPopup(
                customer != null && !string.IsNullOrWhiteSpace(customer.FullName) ? customer.FullName : fallbackName,
                customer == null ? "" : customer.ContactNumber,
                customer == null ? "" : customer.Email,
                status,
                completedCount >= 5 ? "Gold" : completedCount >= 2 ? "Silver" : "Standard",
                completedCount * 10,
                events.OrderByDescending(x => x.Timestamp));
        }

        private static bool Contains(string source, string term)
        {
            return !string.IsNullOrEmpty(source) && source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void Dispose() { _client.Dispose(); }
    }
}
