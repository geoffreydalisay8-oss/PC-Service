using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/service-types")]
    public class ServiceTypesController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ServiceTypesController(ITenantDbContextFactory factory) { _factory = factory; }

        // Upper bound for a single service fee. Raise it if you genuinely sell higher-priced services.
        private const decimal MaxServiceFee = 100_000m;

        private static string? ValidateFee(ServiceType request)
        {
            if (string.IsNullOrWhiteSpace(request.ServiceName)) return "Service name is required.";
            if (request.ServiceName.Trim().Length > 150) return "Service name is too long.";
            if (request.ServiceFee < 0) return "Service fee cannot be negative.";
            if (request.ServiceFee > MaxServiceFee)
                return $"Service fee cannot exceed {MaxServiceFee:N2}.";
            return null;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<ServiceType>>> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            return Ok(await db.ServiceTypes.AsNoTracking().OrderBy(x => x.ServiceName).ToListAsync());
        }

        [HttpPost]
        public async Task<ActionResult<ServiceType>> Create(int companyId, ServiceType request)
        {
            var error = ValidateFee(request);
            if (error != null) return BadRequest(error);
            await using var db = await _factory.CreateAsync(companyId);
            var item = new ServiceType
            {
                ServiceName = request.ServiceName.Trim(),
                Description = request.Description?.Trim(),
                ServiceFee = Math.Round(request.ServiceFee, 2),
                IsActive = request.IsActive
            };
            db.ServiceTypes.Add(item);
            await db.SaveChangesAsync();
            return Ok(item);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, ServiceType request)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.ServiceTypes.FindAsync(id);
            if (item == null) return NotFound();
            var error = ValidateFee(request);
            if (error != null) return BadRequest(error);
            item.ServiceName = request.ServiceName.Trim();
            item.Description = request.Description?.Trim();
            item.ServiceFee = Math.Round(request.ServiceFee, 2);
            item.IsActive = request.IsActive;
            await db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.ServiceTypes.FindAsync(id);
            if (item == null) return NotFound();

            // Soft delete: existing requests keep referencing this service type.
            item.IsActive = false;
            await db.SaveChangesAsync();
            return NoContent();
        }
    }
}