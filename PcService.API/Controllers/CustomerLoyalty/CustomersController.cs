
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/customers")]
    public class CustomersController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public CustomersController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        // GET: api/companies/1/customers
        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using (var db = await _factory.CreateAsync(companyId))
            {
                var customers = await db.Customers
                    .AsNoTracking()
                    .OrderBy(x => x.FullName)
                    .Select(x => new CustomerLookupResponse
                    {
                        CustomerId = x.CustomerId,
                        FullName = x.FullName,
                        ContactNumber = x.ContactNumber,
                        Email = x.Email,
                        Address = x.Address
                    })
                    .ToListAsync();

                return Ok(customers);
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var customer = await db.Customers.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CustomerId == id);
            if (customer == null) return NotFound("Customer not found.");
            if (User.IsInRole("Technician"))
            {
                if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var technicianId))
                    return Forbid();
                var isAssignedCustomer = await db.TechnicianAssignments.AnyAsync(assignment =>
                    assignment.TechnicianId == technicianId &&
                    assignment.ServiceRequest.CustomerId == id);
                if (!isAssignedCustomer) return Forbid();
            }
            return Ok(ToResponse(customer));
        }

        [HttpGet("{id:int}/devices")]
        public async Task<IActionResult> GetDevices(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            if (!await db.Customers.AnyAsync(x => x.CustomerId == id))
                return NotFound("Customer not found.");

            var devices = await db.Devices.AsNoTracking()
                .Where(x => x.CustomerId == id)
                .OrderByDescending(x => x.DeviceId)
                .Select(x => new
                {
                    x.DeviceId,
                    x.CustomerId,
                    x.DeviceType,
                    x.Brand,
                    x.Model,
                    x.SerialNumber
                })
                .ToListAsync();
            return Ok(devices);
        }

        [HttpPost]
        public async Task<IActionResult> Create(int companyId, [FromBody] SaveCustomerRequest request)
        {
            var validation = Validate(request);
            if (validation != null)
                return BadRequest(validation);

            await using var db = await _factory.CreateAsync(companyId);
            var phone = request.ContactNumber.Trim();
            var email = request.Email.Trim().ToLowerInvariant();
            var duplicate = await db.Customers.AsNoTracking().AnyAsync(c =>
                c.ContactNumber.Trim() == phone || c.Email.Trim().ToLower() == email);
            if (duplicate)
                return Conflict("A customer with the same phone number or email address already exists.");

            var customer = new PCService.domain.entities.Customer();
            Apply(customer, request);
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
            return CreatedAtAction(nameof(GetById), new { companyId, id = customer.CustomerId }, ToResponse(customer));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, [FromBody] SaveCustomerRequest request)
        {
            var validation = Validate(request);
            if (validation != null)
                return BadRequest(validation);

            await using var db = await _factory.CreateAsync(companyId);
            var customer = await db.Customers.FirstOrDefaultAsync(x => x.CustomerId == id);
            if (customer == null)
                return NotFound("Customer not found.");

            var phone = request.ContactNumber.Trim();
            var email = request.Email.Trim().ToLowerInvariant();
            var duplicate = await db.Customers.AsNoTracking().AnyAsync(c =>
                c.CustomerId != id && (c.ContactNumber.Trim() == phone || c.Email.Trim().ToLower() == email));
            if (duplicate)
                return Conflict("Another customer with the same phone number or email address already exists.");

            Apply(customer, request);
            await db.SaveChangesAsync();
            return Ok(ToResponse(customer));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var customer = await db.Customers.FirstOrDefaultAsync(x => x.CustomerId == id);
            if (customer == null)
                return NotFound("Customer not found.");

            var hasRelatedRecords = await db.Devices.AnyAsync(x => x.CustomerId == id) ||
                await db.ServiceRequests.AnyAsync(x => x.CustomerId == id) ||
                await db.FeedbackComplaints.AnyAsync(x => x.CustomerId == id);
            if (hasRelatedRecords)
                return Conflict("This customer has related service or concern records and cannot be deleted.");

            db.Customers.Remove(customer);
            await db.SaveChangesAsync();
            return NoContent();
        }

        private static string? Validate(SaveCustomerRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.FullName))
                return "Full name is required.";
            if (string.IsNullOrWhiteSpace(request.ContactNumber))
                return "Contact number is required.";
            if (string.IsNullOrWhiteSpace(request.Email))
                return "Email address is required.";
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email.Trim()))
                return "Enter a valid email address.";
            if (string.IsNullOrWhiteSpace(request.Address))
                return "Address is required.";
            return null;
        }

        private static void Apply(PCService.domain.entities.Customer customer, SaveCustomerRequest request)
        {
            customer.FullName = request.FullName.Trim();
            customer.ContactNumber = request.ContactNumber.Trim();
            customer.Email = request.Email.Trim();
            customer.Address = request.Address.Trim();
        }

        private static CustomerLookupResponse ToResponse(PCService.domain.entities.Customer customer)
        {
            return new CustomerLookupResponse
            {
                CustomerId = customer.CustomerId,
                FullName = customer.FullName,
                ContactNumber = customer.ContactNumber,
                Email = customer.Email,
                Address = customer.Address
            };
        }
    }

    public class SaveCustomerRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }

    public class CustomerLookupResponse
    {
        public int CustomerId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }
}
