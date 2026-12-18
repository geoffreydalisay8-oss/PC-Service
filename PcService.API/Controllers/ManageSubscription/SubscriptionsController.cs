using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/subscriptions")]
    public class SubscriptionsController : ControllerBase
    {
        private readonly MasterCrmDbContext _db;

        public SubscriptionsController(MasterCrmDbContext db) { _db = db; }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Subscription>>> GetAll([FromQuery] int? companyId = null, [FromQuery] bool plansOnly = false)
        {
            if (companyId.HasValue)
            {
                var companySubs = await _db.Subscriptions.AsNoTracking()
                    .Where(x => x.CompanyId == companyId.Value)
                    .OrderByDescending(x => x.EndDate)
                    .ToListAsync();
                if (companySubs.Count > 0)
                    return Ok(companySubs);
            }

            if (plansOnly || !companyId.HasValue)
            {
                return Ok(await _db.Subscriptions.AsNoTracking()
                    .Where(x => x.CompanyId == null)
                    .OrderBy(x => x.Price)
                    .ToListAsync());
            }

            return Ok(await _db.Subscriptions.AsNoTracking()
                .Where(x => x.CompanyId == null)
                .OrderByDescending(x => x.StartDate)
                .ToListAsync());
        }

        [HttpPost]
        public async Task<ActionResult<Subscription>> Create(Subscription request)
        {
            if (string.IsNullOrWhiteSpace(request.PlanName)) return BadRequest("Plan name is required.");
            if (request.Price < 0) return BadRequest("Price cannot be negative.");
            if (request.EndDate < request.StartDate) return BadRequest("End date cannot be before start date.");

            request.SubscriptionId = 0;
            _db.Subscriptions.Add(request);
            await _db.SaveChangesAsync();
            return Created($"api/subscriptions/{request.SubscriptionId}", request);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, Subscription request)
        {
            var item = await _db.Subscriptions.FindAsync(id);
            if (item == null) return NotFound();
            if (string.IsNullOrWhiteSpace(request.PlanName)) return BadRequest("Plan name is required.");

            item.PlanName = request.PlanName.Trim();
            item.Price = request.Price;
            item.StartDate = request.StartDate;
            item.EndDate = request.EndDate;
            item.Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status.Trim();
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _db.Subscriptions.FindAsync(id);
            if (item == null) return NotFound();
            _db.Subscriptions.Remove(item);
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
