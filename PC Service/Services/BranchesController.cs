using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class BranchesController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<BranchItem> Items { get; private set; } = new List<BranchItem>();

        public async Task<List<BranchItem>> LoadAsync()
        {
            Items = await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches")
                ?? new List<BranchItem>();
            return Items;
        }

        public List<BranchItem> Filter(string query, string status)
        {
            IEnumerable<BranchItem> q = Items;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => x.IsActive);
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => !x.IsActive);
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.BranchName) && x.BranchName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Address) && x.Address.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.ContactNumber) && x.ContactNumber.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task CreateAsync(BranchItem data) { return _client.PostAsync(_client.CompanyPath + "branches", data); }
        public Task UpdateAsync(int id, BranchItem data) { return _client.PutAsync(_client.CompanyPath + "branches/" + id, data); }

        public async Task<List<UserItem>> LoadUsersAsync()
        {
            try { return await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users") ?? new List<UserItem>(); }
            catch { return new List<UserItem>(); }
        }

        public Task AssignManagerToBranchAsync(UserItem manager, int branchId)
        {
            return _client.PutAsync(_client.CompanyPath + "users/" + manager.UserId, new UpdateUserData
            {
                FullName = manager.FullName,
                Username = manager.Username,
                Email = manager.Email,
                RoleId = manager.RoleId,
                BranchId = branchId
            });
        }

        public void Dispose() { _client.Dispose(); }
    }
}
