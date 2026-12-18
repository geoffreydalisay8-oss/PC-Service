using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/branches")]
    public class BranchesController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        private readonly MasterCrmDbContext _masterDb;
        public BranchesController(ITenantDbContextFactory factory, MasterCrmDbContext masterDb)
        {
            _factory = factory;
            _masterDb = masterDb;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Branch>>> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            return Ok(await db.Branches.AsNoTracking().OrderBy(x => x.BranchName).ToListAsync());
        }

        [HttpPost]
        public async Task<ActionResult<Branch>> Create(int companyId, Branch request)
        {
            if (string.IsNullOrWhiteSpace(request.BranchName)) return BadRequest("Branch name is required.");
            await using var db = await _factory.CreateAsync(companyId);

            if (request.IsActive)
            {
                var activeSub = await _masterDb.Subscriptions.AsNoTracking()
                    .Where(s => s.CompanyId == companyId && s.Status == "Active" && s.EndDate >= DateTime.Today)
                    .OrderByDescending(s => s.Price)
                    .FirstOrDefaultAsync()
                    ?? await _masterDb.Subscriptions.AsNoTracking()
                    .Where(s => s.CompanyId == null && s.Status == "Active" && s.EndDate >= DateTime.Today)
                    .OrderByDescending(s => s.Price)
                    .FirstOrDefaultAsync();
                if (activeSub != null)
                {
                    var plan = (activeSub.PlanName ?? "").ToLowerInvariant();
                    bool isEnterprise = plan.Contains("enterprise") || plan.Contains("tenant c");
                    int maxBranches = isEnterprise ? int.MaxValue : 1;
                    int currentActive = await db.Branches.CountAsync(b => b.IsActive);
                    if (currentActive >= maxBranches)
                        return Conflict($"Multi-branching is available on Enterprise (Tenant C) plans. Your current plan ({activeSub.PlanName}) allows up to {maxBranches} active branch.");
                }
            }

            var branch = new Branch
            {
                BranchName = request.BranchName.Trim(),
                Address = request.Address?.Trim() ?? string.Empty,
                ContactNumber = request.ContactNumber?.Trim() ?? string.Empty,
                IsActive = request.IsActive
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            return Ok(branch);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, Branch request)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var branch = await db.Branches.FindAsync(id);
            if (branch == null) return NotFound();
            if (string.IsNullOrWhiteSpace(request.BranchName)) return BadRequest("Branch name is required.");
            branch.BranchName = request.BranchName.Trim();
            branch.Address = request.Address?.Trim() ?? string.Empty;
            branch.ContactNumber = request.ContactNumber?.Trim() ?? string.Empty;
            branch.IsActive = request.IsActive;
            await db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var branch = await db.Branches.FindAsync(id);
            if (branch == null) return NotFound();
            db.Branches.Remove(branch);
            await db.SaveChangesAsync();
            return NoContent();
        }
    }
}
