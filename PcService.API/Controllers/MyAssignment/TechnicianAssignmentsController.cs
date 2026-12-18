using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/technician-assignments")]
    public class TechnicianAssignmentsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public TechnicianAssignmentsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId, [FromQuery] int? technicianId)
        {
            if (User.IsInRole("Technician"))
            {
                if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                    return Forbid();
                if (technicianId.HasValue && technicianId.Value != currentUserId)
                    return Forbid();
                technicianId = currentUserId;
            }

            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await PCService.API.Services.BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, null);
            var query = db.TechnicianAssignments.AsNoTracking().AsQueryable();
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                query = query.Where(x => x.ServiceRequest.BranchId == effectiveBranchId.Value);
            if (technicianId.HasValue) query = query.Where(x => x.TechnicianId == technicianId.Value);
            var assignments = await query
                .Include(x => x.Technician)
                .Include(x => x.ServiceRequest)
                .OrderByDescending(x => x.AssignedDate)
                .Select(x => new TechnicianAssignmentResponse
                {
                    TechnicianAssignmentId = x.TechnicianAssignmentId,
                    ServiceRequestId = x.ServiceRequestId,
                    TechnicianId = x.TechnicianId,
                    TechnicianName = x.Technician.FullName,
                    RequestNumber = x.ServiceRequest.RequestNumber,
                    CustomerName = x.ServiceRequest.Customer.FullName,
                    DeviceType = x.ServiceRequest.Device.DeviceType,
                    DeviceBrand = x.ServiceRequest.Device.Brand,
                    DeviceModel = x.ServiceRequest.Device.Model,
                    ProblemDescription = x.ServiceRequest.ProblemDescription,
                    Status = x.ServiceRequest.RepairStatus.StatusName,
                    ExpectedCompletionDate = x.ServiceRequest.ExpectedCompletionDate,
                    AssignedDate = x.AssignedDate,
                    Remarks = x.Remarks
                }).ToListAsync();

            return Ok(assignments);
        }

        [HttpGet("technicians")]
        public async Task<IActionResult> GetTechnicians(int companyId)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            await using var db = await _factory.CreateAsync(companyId);
            var technicians = await db.Users.AsNoTracking()
                .Where(x => x.IsActive && x.Role.RoleName.ToLower() == "technician" &&
                    (!User.IsInRole("Technician") || x.UserId == currentUserId))
                .OrderBy(x => x.FullName)
                .Select(x => new { x.UserId, x.FullName })
                .ToListAsync();
            return Ok(technicians);
        }

        [HttpPost]
        public async Task<IActionResult> Assign(int companyId, AssignTechnicianRequest request)
        {
            if (request.ServiceRequestId <= 0 || request.TechnicianId <= 0)
                return BadRequest("Service request and technician are required.");
            await using var db = await _factory.CreateAsync(companyId);
            var serviceRequest = await db.ServiceRequests
                .Include(x => x.RepairStatus)
                .FirstOrDefaultAsync(x => x.ServiceRequestId == request.ServiceRequestId);
            if (serviceRequest == null)
                return BadRequest("Service request not found.");
            if (string.Equals(serviceRequest.RepairStatus.StatusName, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(serviceRequest.RepairStatus.StatusName, "Completed", StringComparison.OrdinalIgnoreCase))
                return Conflict("Cannot assign a technician to a completed or cancelled service request.");
            var technician = await db.Users.Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.UserId == request.TechnicianId && x.IsActive);
            if (technician == null || technician.Role.RoleName.ToLower() != "technician")
                return BadRequest("Select an active technician.");
            if (await db.TechnicianAssignments.AnyAsync(x =>
                x.ServiceRequestId == request.ServiceRequestId && x.TechnicianId == request.TechnicianId))
                return Conflict("This technician is already assigned to this service request.");

            var assignment = new TechnicianAssignment
            {
                ServiceRequestId = request.ServiceRequestId,
                TechnicianId = request.TechnicianId,
                AssignedDate = DateTime.UtcNow,
                Remarks = request.Remarks?.Trim()
            };
            db.TechnicianAssignments.Add(assignment);
            await db.SaveChangesAsync();
            return Ok(new { assignment.TechnicianAssignmentId });
        }
    }

    public class AssignTechnicianRequest
    {
        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }
        public string? Remarks { get; set; }
    }

    public sealed class TechnicianAssignmentResponse
    {
        public int TechnicianAssignmentId { get; set; }
        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }
        public string TechnicianName { get; set; } = string.Empty;
        public string RequestNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string DeviceBrand { get; set; } = string.Empty;
        public string DeviceModel { get; set; } = string.Empty;
        public string ProblemDescription { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime AssignedDate { get; set; }
        public string? Remarks { get; set; }
    }
}
