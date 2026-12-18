using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/terms-and-conditions")]
    public class TermsAndConditionsController : ControllerBase
    {
        private readonly MasterCrmDbContext _db;

        public TermsAndConditionsController(MasterCrmDbContext db) { _db = db; }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<TermsAndCondition>>> GetAll()
            => Ok(await _db.TermsAndConditions.AsNoTracking().OrderByDescending(x => x.Version).ToListAsync());

        [HttpPost]
        public async Task<ActionResult<TermsAndCondition>> Create(TermsAndCondition request)
        {
            if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
                return BadRequest("Title and content are required.");

            request.TermsAndConditionId = 0;
            request.Title = request.Title.Trim();
            request.Content = request.Content.Trim();
            request.CreatedAt = DateTime.UtcNow;
            if (request.EffectiveDate == default) request.EffectiveDate = DateTime.UtcNow;
            if (request.IsActive)
            {
                var active = await _db.TermsAndConditions.Where(x => x.IsActive).ToListAsync();
                foreach (var item in active) item.IsActive = false;
            }

            _db.TermsAndConditions.Add(request);
            await _db.SaveChangesAsync();
            return Created($"api/terms-and-conditions/{request.TermsAndConditionId}", request);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, TermsAndCondition request)
        {
            var item = await _db.TermsAndConditions.FindAsync(id);
            if (item == null) return NotFound();
            if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Content))
                return BadRequest("Title and content are required.");

            item.Title = request.Title.Trim();
            item.Content = request.Content.Trim();
            item.Version = request.Version;
            item.EffectiveDate = request.EffectiveDate;
            if (request.IsActive)
            {
                var active = await _db.TermsAndConditions.Where(x => x.IsActive && x.TermsAndConditionId != id).ToListAsync();
                foreach (var existing in active) existing.IsActive = false;
            }
            item.IsActive = request.IsActive;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _db.TermsAndConditions.FindAsync(id);
            if (item == null) return NotFound();
            _db.TermsAndConditions.Remove(item);
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }
}
