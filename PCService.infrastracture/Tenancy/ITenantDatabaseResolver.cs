
using PCService.domain.entities;

namespace PCService.infrastracture.Tenancy
{
    public interface ITenantDatabaseResolver
    {
        Task<CompanyDatabase?> GetDatabaseAsync(int companyId);
    }
}
