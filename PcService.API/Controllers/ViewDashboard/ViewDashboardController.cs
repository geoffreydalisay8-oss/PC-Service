using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/dashboard")]
    public class ViewDashboardController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ViewDashboardController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var totalPaid = await db.Payments.AsNoTracking()
                .Where(p => p.PaymentStatus == "Paid")
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            var openRequests = await db.ServiceRequests.AsNoTracking()
                .CountAsync(r => r.RepairStatus.StatusName != "Completed" && r.RepairStatus.StatusName != "Cancelled");
            var activeBranches = await db.Branches.AsNoTracking().CountAsync(b => b.IsActive);
            return Ok(new { TotalPaid = totalPaid, OpenRequests = openRequests, ActiveBranches = activeBranches });
        }
    }
}
