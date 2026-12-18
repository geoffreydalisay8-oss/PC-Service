using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.Entities;
using PCService.infrastracture.data;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/devices")]
    public class DevicesController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;

        public DevicesController(MasterCrmDbContext context)
        {
            _context = context;
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Device>> GetById(int id)
        {
            var device = await _context.Devices
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.DeviceId == id);

            return device == null ? NotFound() : Ok(device);
        }

        [HttpPost]
        public async Task<ActionResult<Device>> Create([FromBody] CreateDeviceRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.DeviceCode) ||
                string.IsNullOrWhiteSpace(request.DeviceName))
            {
                return BadRequest("Device code and device name are required.");
            }

            var companyExists = await _context.Companies
                .AnyAsync(x => x.CompanyId == request.CompanyId);

            if (!companyExists)
            {
                return BadRequest("Company does not exist.");
            }

            var device = new Device
            {
                CompanyId = request.CompanyId,
                DeviceCode = request.DeviceCode.Trim(),
                DeviceName = request.DeviceName.Trim(),
                IsActive = request.IsActive
            };

            _context.Devices.Add(device);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = device.DeviceId }, device);
        }
    }

    public sealed class CreateDeviceRequest
    {
        public int CompanyId { get; set; }
        public string DeviceCode { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }
}
