using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/admin-accounts")]
    public class ManageAdminAccountsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ManageAdminAccountsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var admins = await db.Users.AsNoTracking()
                .Include(u => u.Role)
                .Include(u => u.Branch)
                .Where(u => u.Role.RoleName == "Admin")
                .OrderBy(u => u.FullName)
                .Select(u => new
                {
                    u.UserId,
                    u.FullName,
                    u.Username,
                    u.Email,
                    RoleName = u.Role.RoleName,
                    BranchName = u.Branch != null ? u.Branch.BranchName : "All branches",
                    u.IsActive
                }).ToListAsync();
            return Ok(admins);
        }
    }
}
