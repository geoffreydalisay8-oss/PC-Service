
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/feedback-complaints")]
    public class FeedbackComplaintsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public FeedbackComplaintsController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        // GET: api/companies/1/feedback-complaints
        [HttpGet]
        public async Task<IActionResult> GetAll(
            int companyId,
            [FromQuery] string? type = null)
        {
            await using var db = await _factory.CreateAsync(companyId);

            var query = db.FeedbackComplaints.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(type))
            {
                query = query.Where(x => x.Type == type);
            }

            var records = await query
                .OrderByDescending(x => x.SubmittedAt)
                .ToListAsync();

            return Ok(records);
        }

        // POST: api/companies/1/feedback-complaints
        [HttpPost]
        public async Task<IActionResult> Create(
            int companyId,
            [FromBody] CreateFeedbackComplaintRequest request)
        {
            if (request == null)
                return BadRequest("A feedback or complaint record is required.");

            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest("Message is required.");

            if (request.Type != "Feedback" &&
                request.Type != "Complaint")
            {
                return BadRequest(
                    "Type must be Feedback or Complaint.");
            }

            await using var db = await _factory.CreateAsync(companyId);
            var record = new FeedbackComplaint
            {
                Type = request.Type,
                Message = request.Message.Trim(),
                Status = "Pending",
                SubmittedAt = DateTime.UtcNow
            };

            db.FeedbackComplaints.Add(record);
            await db.SaveChangesAsync();

            return Ok(record);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var record = await db.FeedbackComplaints
                .FirstOrDefaultAsync(x => x.FeedbackComplaintId == id);
            if (record == null)
                return NotFound("Record not found.");

            db.FeedbackComplaints.Remove(record);
            await db.SaveChangesAsync();
            return NoContent();
        }

        // PUT: api/companies/1/feedback-complaints/1
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(
            int companyId,
            int id,
            UpdateFeedbackComplaintRequest request)
        {
            await using var db = await _factory.CreateAsync(companyId);

            var record = await db.FeedbackComplaints
                .FirstOrDefaultAsync(x =>
                    x.FeedbackComplaintId == id);

            if (record == null)
                return NotFound("Record not found.");

            if (!string.IsNullOrWhiteSpace(request.Type))
            {
                if (request.Type != "Feedback" && request.Type != "Complaint")
                    return BadRequest("Type must be Feedback or Complaint.");

                record.Type = request.Type;
            }

            if (!string.IsNullOrWhiteSpace(request.Message))
                record.Message = request.Message.Trim();

            if (!string.IsNullOrWhiteSpace(request.Status))
                record.Status = request.Status.Trim();

            if (request.Resolution != null)
                record.Resolution = string.IsNullOrWhiteSpace(request.Resolution) ? null : request.Resolution.Trim();

            await db.SaveChangesAsync();

            return Ok(record);
        }
    }

    public class CreateFeedbackComplaintRequest
    {
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public class UpdateFeedbackComplaintRequest
    {
        public string? Type { get; set; }
        public string? Message { get; set; }
        public string? Status { get; set; }
        public string? Resolution { get; set; }
    }
}
