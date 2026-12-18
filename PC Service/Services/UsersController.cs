using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class UsersController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<UserItem> Items { get; private set; } = new List<UserItem>();
        public List<TenantAdminOverviewItem> TenantAdmins { get; private set; } = new List<TenantAdminOverviewItem>();

        public async Task<List<UserItem>> LoadAsync()
        {
            Items = await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users")
                ?? new List<UserItem>();
            return Items;
        }

        public async Task<List<TenantAdminOverviewItem>> LoadTenantAdminsAsync()
        {
            TenantAdmins = await _client.GetAsync<List<TenantAdminOverviewItem>>("api/companies/admin-overview")
                ?? new List<TenantAdminOverviewItem>();
            return TenantAdmins;
        }

        public List<TenantAdminOverviewItem> FilterTenantAdmins(string query, string status)
        {
            IEnumerable<TenantAdminOverviewItem> q = TenantAdmins;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => x.IsActive && !string.Equals(x.SubscriptionStatus, "Expired", StringComparison.OrdinalIgnoreCase));
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => !x.IsActive || string.Equals(x.SubscriptionStatus, "Expired", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.CompanyName) && x.CompanyName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.FullName) && x.FullName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Username) && x.Username.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Email) && x.Email.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.PlanName) && x.PlanName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public List<UserItem> Filter(string query, string status)
        {
            IEnumerable<UserItem> q = Items;
            if (string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => x.IsActive);
            else if (string.Equals(status, "Inactive", StringComparison.OrdinalIgnoreCase)) q = q.Where(x => !x.IsActive);
            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.FullName) && x.FullName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Username) && x.Username.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Email) && x.Email.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.RoleName) && x.RoleName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task<List<RoleItem>> LoadRolesAsync() { return _client.GetAsync<List<RoleItem>>(_client.CompanyPath + "users/roles"); }
        public Task<List<BranchItem>> LoadBranchesAsync() { return _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches"); }
        public Task CreateAsync(CreateUserData data) { return _client.PostAsync(_client.CompanyPath + "users", data); }
        public Task UpdateAsync(int id, UpdateUserData data) { return _client.PutAsync(_client.CompanyPath + "users/" + id, data); }
        public Task SetActiveAsync(int id, bool isActive, string reason = null) { return _client.PutAsync(_client.CompanyPath + "users/" + id + "/active", new SetUserActiveData { IsActive = isActive, Reason = reason }); }
        public Task ResetPasswordAsync(int id, string password) { return _client.PutAsync(_client.CompanyPath + "users/" + id + "/password", new ResetUserPasswordData { Password = password }); }
        public async Task<List<SubscriptionItem>> LoadActivePlansAsync()
        {
            var plans = await _client.GetAsync<List<SubscriptionItem>>("api/subscriptions?plansOnly=true")
                ?? new List<SubscriptionItem>();
            return plans.Where(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public Task<OnboardBusinessResult> OnboardBusinessAsync(object payload) { return _client.PostForAsync<object, OnboardBusinessResult>("api/companies/onboard", payload); }
        public Task RenewSubscriptionAsync(int companyId, int months) { return _client.PostAsync("api/companies/" + companyId + "/subscription/renew", new { Months = months }); }
        public Task ChangeSubscriptionPlanAsync(int companyId, string planName, decimal price, int months) { return _client.PutAsync("api/companies/" + companyId + "/subscription/plan", new { PlanName = planName, Price = price, Months = months }); }
        public Task UpdateTenantAdminAsync(int companyId, int userId, object payload) { return _client.PutAsync("api/companies/" + companyId + "/admin-users/" + userId, payload); }
        public Task SetTenantAdminActiveAsync(int companyId, int userId, bool isActive, string reason = null) { return _client.PutAsync("api/companies/" + companyId + "/admin-users/" + userId + "/active", new { IsActive = isActive, Reason = reason }); }
        public Task ResetTenantAdminPasswordAsync(int companyId, int userId, string password) { return _client.PutAsync("api/companies/" + companyId + "/admin-users/" + userId + "/password", new { Password = password }); }
        public Task<List<TenantAuditLogItem>> LoadTenantAuditLogsAsync(int companyId) { return _client.GetAsync<List<TenantAuditLogItem>>("api/companies/" + companyId + "/audit-logs"); }
        public Task<List<TenantAuditLogItem>> LoadAllTenantAuditLogsAsync() { return _client.GetAsync<List<TenantAuditLogItem>>("api/companies/audit-logs"); }
        public Task<MasterBiDto> LoadMasterBiAsync() { return _client.GetAsync<MasterBiDto>("api/companies/master-bi"); }
        public void Dispose() { _client.Dispose(); }
    }

    public sealed class MasterBiDto
    {
        public int TotalBusinesses { get; set; }
        public int ActiveBusinesses { get; set; }
        public int SuspendedOrExpired { get; set; }
        public int ExpiringSoonCount { get; set; }
        public decimal ActiveSubscriptionRevenue { get; set; }
        public int BasicCount { get; set; }
        public int ProCount { get; set; }
        public int EnterpriseCount { get; set; }
    }

    public sealed class TenantAuditLogItem
    {
        public int AuditLogId { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; }
        public string Action { get; set; }
        public string Details { get; set; }
        public string PerformedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class TenantAdminOverviewItem
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; }
        public string CompanyName { get; set; }
        public bool CompanyIsActive { get; set; }
        public int UserId { get; set; }
        public string FullName { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public string RoleName { get; set; }
        public bool IsActive { get; set; }
        public int? SubscriptionId { get; set; }
        public string PlanName { get; set; }
        public decimal PlanPrice { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string SubscriptionStatus { get; set; }
    }

    public sealed class OnboardBusinessResult
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; }
        public string CompanyName { get; set; }
        public string DatabaseName { get; set; }
        public string AdminUsername { get; set; }
    }
}
