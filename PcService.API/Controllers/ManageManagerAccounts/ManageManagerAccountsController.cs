using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/manager-accounts")]
    public class ManageManagerAccountsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ManageManagerAccountsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var managers = await db.Users.AsNoTracking()
                .Include(u => u.Role)
                .Include(u => u.Branch)
                .Where(u => u.Role.RoleName == "Manager")
                .OrderBy(u => u.FullName)
                .Select(u => new
                {
                    u.UserId,
                    u.FullName,
                    u.Username,
                    u.Email,
                    RoleName = u.Role.RoleName,
                    BranchName = u.Branch != null ? u.Branch.BranchName : "Unassigned",
                    u.IsActive
                }).ToListAsync();
            return Ok(managers);
        }
    }
}
