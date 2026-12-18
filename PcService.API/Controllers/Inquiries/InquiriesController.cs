
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/inquiries")]
    public class InquiriesController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public InquiriesController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        // GET: api/companies/1/inquiries
        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);

            var inquiries = await db.Inquiries
                .AsNoTracking()
                .OrderByDescending(x => x.InquiryDate)
                .ToListAsync();

            return Ok(inquiries);
        }

        // GET: api/companies/1/inquiries/1
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);

            var inquiry = await db.Inquiries
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.InquiryId == id);

            if (inquiry == null)
                return NotFound("Inquiry not found.");

            return Ok(inquiry);
        }

        // POST: api/companies/1/inquiries
        [HttpPost]
        public async Task<IActionResult> Create(
            int companyId,
            [FromBody] CreateInquiryRequest request)
        {
            var validation = Validate(request);
            if (validation != null)
                return BadRequest(validation);

            await using var db = await _factory.CreateAsync(companyId);

            var inquiry = new Inquiry
            {
                FullName = request.FullName.Trim(),
                Address = request.Address?.Trim() ?? string.Empty,
                Phone = request.Phone?.Trim() ?? string.Empty,
                Email = request.Email?.Trim() ?? string.Empty,
                Subject = request.Subject.Trim(),
                Message = request.Message.Trim(),
                Status = "Pending",
                InquiryDate = DateTime.UtcNow
            };

            db.Inquiries.Add(inquiry);
            await db.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetById),
                new { companyId, id = inquiry.InquiryId },
                inquiry);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(
            int companyId,
            int id,
            [FromBody] UpdateInquiryRequest request)
        {
            if (request == null)
                return BadRequest("Request body is required.");

            await using var db = await _factory.CreateAsync(companyId);
            var inquiry = await db.Inquiries.FirstOrDefaultAsync(x => x.InquiryId == id);
            if (inquiry == null)
                return NotFound("Inquiry not found.");

            if (!string.IsNullOrWhiteSpace(request.FullName)) inquiry.FullName = request.FullName.Trim();
            if (!string.IsNullOrWhiteSpace(request.Address)) inquiry.Address = request.Address.Trim();
            if (!string.IsNullOrWhiteSpace(request.Phone)) inquiry.Phone = request.Phone.Trim();
            if (!string.IsNullOrWhiteSpace(request.Email)) inquiry.Email = request.Email.Trim();
            if (!string.IsNullOrWhiteSpace(request.Subject)) inquiry.Subject = request.Subject.Trim();
            if (!string.IsNullOrWhiteSpace(request.Message)) inquiry.Message = request.Message.Trim();
            if (!string.IsNullOrWhiteSpace(request.Note))
            {
                var stamp = DateTime.Now.ToString("MMM d h:mm tt");
                inquiry.Message = string.IsNullOrWhiteSpace(inquiry.Message)
                    ? $"[Note {stamp}]: {request.Note.Trim()}"
                    : inquiry.Message + $"\r\n[Note {stamp}]: {request.Note.Trim()}";
            }
            if (!string.IsNullOrWhiteSpace(request.Status))
                inquiry.Status = request.Status.Trim();

            await db.SaveChangesAsync();
            return Ok(inquiry);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var inquiry = await db.Inquiries.FirstOrDefaultAsync(x => x.InquiryId == id);
            if (inquiry == null)
                return NotFound("Inquiry not found.");

            db.Inquiries.Remove(inquiry);
            await db.SaveChangesAsync();
            return NoContent();
        }

        private static string? Validate(CreateInquiryRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.FullName))
                return "Full name is required.";
            if (string.IsNullOrWhiteSpace(request.Phone) && string.IsNullOrWhiteSpace(request.Email))
                return "Provide a phone number or email address so you can be contacted.";
            if (!string.IsNullOrWhiteSpace(request.Email) &&
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email.Trim()))
                return "Enter a valid email address.";
            if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Message))
                return "Subject and message are required.";
            return null;
        }

        private static string? Validate(UpdateInquiryRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.FullName))
                return "Full name is required.";
            if (string.IsNullOrWhiteSpace(request.Phone) && string.IsNullOrWhiteSpace(request.Email))
                return "Provide a phone number or email address so you can be contacted.";
            if (!string.IsNullOrWhiteSpace(request.Email) &&
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email.Trim()))
                return "Enter a valid email address.";
            if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Message))
                return "Subject and message are required.";
            return null;
        }

        // PUT: api/companies/1/inquiries/1/status
        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(
            int companyId,
            int id,
            UpdateInquiryStatusRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Status))
                return BadRequest("Status is required.");

            await using var db = await _factory.CreateAsync(companyId);

            var inquiry = await db.Inquiries
                .FirstOrDefaultAsync(x => x.InquiryId == id);

            if (inquiry == null)
                return NotFound("Inquiry not found.");

            inquiry.Status = request.Status.Trim();

            await db.SaveChangesAsync();

            return Ok(inquiry);
        }
    }

    public class CreateInquiryRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? Status { get; set; }
    }

    public class UpdateInquiryRequest
    {
        public string? FullName { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Subject { get; set; }
        public string? Message { get; set; }
        public string? Status { get; set; }
        public string? Note { get; set; }
    }

    public class UpdateInquiryStatusRequest
    {
        public string Status { get; set; } = string.Empty;
    }

}
