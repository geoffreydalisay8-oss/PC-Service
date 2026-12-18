
using PCService.infrastracture.data;

namespace PCService.infrastracture.Tenancy
{
    public interface ITenantDbContextFactory
    {
        Task<TenantCrmDbContext> CreateAsync(int companyId);
    }
}
