using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/view-tools")]
    public class ViewToolsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public ViewToolsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var tools = await db.InventoryItems.AsNoTracking()
                .Where(i => i.IsActive && i.ItemType == "Equipment")
                .OrderBy(i => i.ItemName)
                .Select(i => new
                {
                    i.InventoryItemId,
                    i.ItemName,
                    i.Category,
                    i.QuantityInStock,
                    i.Description
                }).ToListAsync();
            return Ok(tools);
        }
    }
}
