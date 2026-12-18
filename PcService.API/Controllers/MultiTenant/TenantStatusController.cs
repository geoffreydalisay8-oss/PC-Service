using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/tenant-status")]
    public class TenantStatusController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public TenantStatusController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        [HttpGet]
        public async Task<IActionResult> Get(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);

            return Ok(new
            {
                companyId,
                customerCount = await db.Customers.CountAsync(),
                inventoryItemCount = await db.InventoryItems.CountAsync(),
                supplierCount = await db.Suppliers.CountAsync()
            });
        }
    }
}
