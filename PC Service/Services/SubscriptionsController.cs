using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class SubscriptionsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<SubscriptionItem> Items { get; private set; } = new List<SubscriptionItem>();

        public async Task<List<SubscriptionItem>> LoadAsync(bool plansOnly = true)
        {
            var url = plansOnly ? "api/subscriptions?plansOnly=true" : "api/subscriptions";
            Items = await _client.GetAsync<List<SubscriptionItem>>(url)
                ?? new List<SubscriptionItem>();
            return Items;
        }

        public async Task<List<SubscriptionItem>> LoadForCompanyAsync()
        {
            var segments = (_client.CompanyPath ?? string.Empty).Trim('/').Split('/');
            var cid = segments.Length > 0 ? segments[segments.Length - 1] : "1";
            Items = await _client.GetAsync<List<SubscriptionItem>>("api/subscriptions?companyId=" + cid)
                ?? new List<SubscriptionItem>();
            return Items;
        }

        public List<SubscriptionItem> Filter(string query, string status)
        {
            IEnumerable<SubscriptionItem> q = Items;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase))
                    q = q.Where(x => !string.Equals(x.Status, "Active", StringComparison.OrdinalIgnoreCase));
                else
                    q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x => !string.IsNullOrEmpty(x.PlanName) && x.PlanName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return q.ToList();
        }

        public Task CreateAsync(SubscriptionItem data) { return _client.PostAsync("api/subscriptions", data); }
        public Task UpdateAsync(int id, SubscriptionItem data) { return _client.PutAsync("api/subscriptions/" + id, data); }
        public void Dispose() { _client.Dispose(); }
    }
}
