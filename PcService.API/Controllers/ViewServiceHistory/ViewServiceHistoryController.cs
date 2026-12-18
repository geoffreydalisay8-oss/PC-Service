using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/service-history")]
    public class ViewServiceHistoryController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ViewServiceHistoryController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await PCService.API.Services.BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, null);
            var query = db.ServiceHistories.AsNoTracking();
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                query = query.Where(h => h.ServiceRequest.BranchId == effectiveBranchId.Value);

            var rows = await query
                .OrderByDescending(h => h.ServiceDate)
                .Take(100)
                .Select(h => new
                {
                    h.ServiceHistoryId,
                    h.ServiceRequestId,
                    RequestNumber = h.ServiceRequest.RequestNumber,
                    CustomerName = h.ServiceRequest.Customer.FullName,
                    TechnicianName = h.Technician != null ? h.Technician.FullName : "Unassigned",
                    h.Description,
                    h.ServiceDate,
                    h.Remarks
                }).ToListAsync();
            return Ok(rows);
        }
    }
}
