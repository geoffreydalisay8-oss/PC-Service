
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;

namespace PCService.infrastracture.Tenancy
{
    public class TenantDatabaseResolver : ITenantDatabaseResolver
    {
        private readonly MasterCrmDbContext _context;

        public TenantDatabaseResolver(MasterCrmDbContext context)
        {
            _context = context;
        }

        public Task<CompanyDatabase?> GetDatabaseAsync(int companyId)
        {
            return _context.CompanyDatabases
                .AsNoTracking()
                .FirstOrDefaultAsync(database =>
                    database.CompanyId == companyId && database.IsActive);
        }
    }
}
