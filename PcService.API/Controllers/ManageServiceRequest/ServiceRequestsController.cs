using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.API.Services;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/service-requests")]
    public class ServiceRequestsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        private readonly EmailService _emailService;

        public ServiceRequestsController(ITenantDbContextFactory factory, EmailService emailService)
        {
            _factory = factory;
            _emailService = emailService;
        }

        private static readonly Dictionary<string, string[]> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Pending"] = new[] { "Approved", "In Progress", "On Hold", "Cancelled" },
            ["Approved"] = new[] { "In Progress", "On Hold", "Cancelled" },
            ["In Progress"] = new[] { "On Hold", "Ready for Pickup", "Completed", "Cancelled" },
            ["On Hold"] = new[] { "In Progress", "Cancelled" },
            ["Ready for Pickup"] = new[] { "Completed", "In Progress", "Cancelled" },
            ["Completed"] = Array.Empty<string>(),
            ["Cancelled"] = Array.Empty<string>()
        };

        private static readonly HashSet<string> TechnicianOwnedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "In Progress", "On Hold", "Ready for Pickup", "Completed"
        };

        private static readonly HashSet<string> StaffOwnedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Completed", "Cancelled"
        };

        [HttpGet]
        public async Task<IActionResult> GetAll(
            int companyId,
            [FromQuery] string? status,
            [FromQuery] string? search,
            [FromQuery] int? branchId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            branchId = await BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, branchId);
            var query = db.ServiceRequests.AsNoTracking();
            if (User.IsInRole("Technician"))
            {
                if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var technicianId))
                    return Forbid();
                query = query.Where(request => db.TechnicianAssignments
                    .Any(assignment => assignment.ServiceRequestId == request.ServiceRequestId &&
                        assignment.TechnicianId == technicianId));
            }

            if (!string.IsNullOrWhiteSpace(status) && !status.Trim().Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                var statusFilter = status.Trim().ToLower();
                query = query.Where(x => x.RepairStatus.StatusName.ToLower() == statusFilter);
            }

            if (branchId.HasValue && branchId.Value > 0)
                query = query.Where(x => x.BranchId == branchId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(x =>
                    x.RequestNumber.ToLower().Contains(term) ||
                    x.Customer.FullName.ToLower().Contains(term) ||
                    x.Device.Brand.ToLower().Contains(term) ||
                    x.Device.Model.ToLower().Contains(term) ||
                    x.Device.SerialNumber.ToLower().Contains(term) ||
                    x.ProblemDescription.ToLower().Contains(term));
            }

            var rows = await query
                .OrderByDescending(x => x.RequestDate)
                .Select(x => new
                {
                    x.ServiceRequestId,
                    x.RequestNumber,
                    x.CustomerId,
                    CustomerName = x.Customer.FullName,
                    x.Device.DeviceType,
                    DeviceBrand = x.Device.Brand,
                    DeviceModel = x.Device.Model,
                    x.Device.SerialNumber,
                    x.BranchId,
                    BranchName = x.Branch != null ? x.Branch.BranchName : string.Empty,
                    x.ProblemDescription,
                    Status = x.RepairStatus.StatusName,
                    x.RequestDate,
                    x.ExpectedCompletionDate,
                    x.ActualCompletionDate,
                    x.EstimatedCost,
                    x.FinalCost,
                    PaidAmount = x.Payments
                        .Where(payment => payment.PaymentStatus == "Paid")
                        .Sum(payment => (decimal?)payment.Amount) ?? 0m,
                    TechnicianNames = x.Assignments.Select(a => a.Technician.FullName).ToList()
                })
                .ToListAsync();

            var requests = rows.Select(x => new ServiceRequestResponse
            {
                ServiceRequestId = x.ServiceRequestId,
                RequestNumber = x.RequestNumber,
                CustomerId = x.CustomerId,
                CustomerName = x.CustomerName,
                DeviceType = x.DeviceType,
                DeviceBrand = x.DeviceBrand,
                DeviceModel = x.DeviceModel,
                SerialNumber = x.SerialNumber,
                BranchId = x.BranchId,
                BranchName = x.BranchName,
                ProblemDescription = x.ProblemDescription,
                Status = x.Status,
                RequestDate = x.RequestDate,
                ExpectedCompletionDate = x.ExpectedCompletionDate,
                ActualCompletionDate = x.ActualCompletionDate,
                EstimatedCost = x.EstimatedCost,
                FinalCost = x.FinalCost,
                BalanceDue = Math.Max(0m, (x.FinalCost ?? x.EstimatedCost) - x.PaidAmount),
                PaymentStatus = (x.FinalCost ?? x.EstimatedCost) <= 0m ? "No Charge" :
                    x.PaidAmount >= (x.FinalCost ?? x.EstimatedCost) ? "Paid" :
                    x.PaidAmount > 0m ? "Partially Paid" : "Unpaid",
                AssignedTechnicians = string.Join(", ", x.TechnicianNames.Distinct())
            }).ToList();

            return Ok(requests);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            if (User.IsInRole("Technician"))
            {
                if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var technicianId))
                    return Forbid();
                var isAssigned = await db.TechnicianAssignments
                    .AnyAsync(x => x.ServiceRequestId == id && x.TechnicianId == technicianId);
                if (!isAssigned)
                    return Forbid();
            }

            var detail = await db.ServiceRequests.AsNoTracking()
                .Where(x => x.ServiceRequestId == id)
                .Select(x => new ServiceRequestDetailResponse
                {
                    ServiceRequestId = x.ServiceRequestId,
                    RequestNumber = x.RequestNumber,
                    CustomerId = x.CustomerId,
                    CustomerName = x.Customer.FullName,
                    CustomerContactNumber = x.Customer.ContactNumber,
                    CustomerEmail = x.Customer.Email,
                    DeviceId = x.DeviceId,
                    DeviceType = x.Device.DeviceType,
                    DeviceBrand = x.Device.Brand,
                    DeviceModel = x.Device.Model,
                    SerialNumber = x.Device.SerialNumber,
                    BranchId = x.BranchId,
                    BranchName = x.Branch != null ? x.Branch.BranchName : string.Empty,
                    CreatedByUserName = x.CreatedByUser != null ? x.CreatedByUser.FullName : string.Empty,
                    ProblemDescription = x.ProblemDescription,
                    Status = x.RepairStatus.StatusName,
                    RequestDate = x.RequestDate,
                    ExpectedCompletionDate = x.ExpectedCompletionDate,
                    ActualCompletionDate = x.ActualCompletionDate,
                    EstimatedCost = x.EstimatedCost,
                    FinalCost = x.FinalCost,
                    Remarks = x.Remarks,
                    Services = x.Services
                        .Select(s => new RequestServiceLineDto
                        {
                            RepairRequestServiceId = s.RepairRequestServiceId,
                            ServiceTypeId = s.ServiceTypeId,
                            ServiceName = s.ServiceType.ServiceName,
                            ServiceFee = s.ServiceFee
                        }).ToList(),
                    Assignments = x.Assignments
                        .OrderByDescending(a => a.AssignedDate)
                        .Select(a => new RequestAssignmentDto
                        {
                            TechnicianAssignmentId = a.TechnicianAssignmentId,
                            TechnicianId = a.TechnicianId,
                            TechnicianName = a.Technician.FullName,
                            AssignedDate = a.AssignedDate,
                            Remarks = a.Remarks
                        }).ToList(),
                    StatusHistories = x.StatusHistories
                        .OrderByDescending(h => h.ChangedAt)
                        .Select(h => new RequestStatusHistoryDto
                        {
                            RepairStatusHistoryId = h.RepairStatusHistoryId,
                            StatusName = h.RepairStatus.StatusName,
                            ChangedByUserName = h.ChangedByUser.FullName,
                            ChangedAt = h.ChangedAt,
                            Remarks = h.Remarks
                        }).ToList(),
                    ServiceHistories = x.ServiceHistories
                        .OrderByDescending(w => w.ServiceDate)
                        .Select(w => new RequestWorkHistoryDto
                        {
                            ServiceHistoryId = w.ServiceHistoryId,
                            TechnicianId = w.TechnicianId,
                            TechnicianName = w.Technician.FullName,
                            Description = w.Description,
                            ServiceDate = w.ServiceDate,
                            ServiceCost = w.ServiceCost,
                            Remarks = w.Remarks
                        }).ToList(),
                    PartsUsed = x.InventoryTransactions
                        .OrderByDescending(p => p.TransactionDate)
                        .Select(p => new RequestPartUsedDto
                        {
                            InventoryTransactionId = p.InventoryTransactionId,
                            InventoryItemId = p.InventoryItemId,
                            ItemName = p.InventoryItem.ItemName,
                            TransactionType = p.TransactionType,
                            Quantity = p.Quantity,
                            UnitPrice = p.InventoryItem.UnitPrice,
                            LineTotal = p.Quantity * p.InventoryItem.UnitPrice,
                            TransactionDate = p.TransactionDate,
                            PerformedBy = p.PerformedByUser.FullName,
                            Remarks = p.Remarks
                        }).ToList(),
                    Payments = x.Payments
                        .OrderByDescending(p => p.CreatedAt)
                        .Select(p => new RequestPaymentDto
                        {
                            PaymentId = p.PaymentId,
                            Amount = p.Amount,
                            PaymentMethod = p.PaymentMethod,
                            PaymentStatus = p.PaymentStatus,
                            PaymentDate = p.PaymentDate,
                            ReferenceNumber = p.ReferenceNumber
                        }).ToList()
                })
                .FirstOrDefaultAsync();

            if (detail == null)
                return NotFound("Service request not found.");

            detail.TotalPaid = detail.Payments
                .Where(p => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                .Sum(p => p.Amount);
            var billableTotal = detail.FinalCost ?? detail.EstimatedCost;
            detail.BalanceDue = Math.Max(0m, billableTotal - detail.TotalPaid);

            return Ok(detail);
        }

        [HttpGet("operators")]
        public async Task<IActionResult> GetOperators(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            var operators = await db.Users
                .AsNoTracking()
                .Where(x => x.IsActive && x.UserId == currentUserId)
                .OrderBy(x => x.FullName)
                .Select(x => new OperatorLookupResponse
                {
                    UserId = x.UserId,
                    FullName = x.FullName
                })
                .ToListAsync();

            return Ok(operators);
        }

        [HttpPost]
        public async Task<IActionResult> Create(int companyId, [FromBody] CreateServiceRequest request)
        {
            if (request.CustomerId < 0 || request.DeviceId.GetValueOrDefault() < 0 ||
                request.BranchId.GetValueOrDefault() < 0 || request.CreatedByUserId.GetValueOrDefault() < 0)
                return BadRequest("CustomerId, DeviceId, BranchId, and CreatedByUserId cannot be negative.");

            if (request.DeviceId.GetValueOrDefault() > 0 && request.CustomerId <= 0)
                return BadRequest("Select an existing customer when reusing a device.");

            if (request.CustomerId == 0)
            {
                if (string.IsNullOrWhiteSpace(request.CustomerFullName))
                    return BadRequest("Customer name is required.");
                if (string.IsNullOrWhiteSpace(request.CustomerContactNumber) &&
                    string.IsNullOrWhiteSpace(request.CustomerEmail))
                    return BadRequest("Provide a customer phone number or email address.");
            }

            if (request.CustomerFullName?.Length > 150 || request.CustomerContactNumber?.Length > 50 ||
                request.CustomerEmail?.Length > 150)
                return BadRequest("Customer name, phone, or email exceeds the allowed length.");

            if (!string.IsNullOrWhiteSpace(request.CustomerEmail) &&
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.CustomerEmail.Trim()))
                return BadRequest("Enter a valid customer email address.");

            if (request.DeviceId.GetValueOrDefault() == 0 &&
                (string.IsNullOrWhiteSpace(request.DeviceType) ||
                 string.IsNullOrWhiteSpace(request.DeviceBrand) ||
                 string.IsNullOrWhiteSpace(request.DeviceModel)))
                return BadRequest("Device type, brand, and model are required.");

            if (string.IsNullOrWhiteSpace(request.ProblemDescription))
                return BadRequest("Problem description is required.");

            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.CreatedByUserId.HasValue && request.CreatedByUserId.Value != currentUserId)
                return Forbid();

            await using var db = await _factory.CreateAsync(companyId);
            request.CreatedByUserId = currentUserId;
            if (!await db.Users.AnyAsync(x => x.UserId == currentUserId && x.IsActive))
                return Forbid();

            int? branchId = request.BranchId.GetValueOrDefault() > 0 ? request.BranchId : null;
            if (branchId.HasValue && !await db.Branches.AnyAsync(x => x.BranchId == branchId.Value && x.IsActive))
                return BadRequest("The selected branch does not exist or is inactive.");

            var requestedServiceTypeIds = (request.ServiceTypeIds ?? new List<int>())
                .Where(id => id > 0)
                .Distinct()
                .ToList();
            if (requestedServiceTypeIds.Count == 0)
                return BadRequest("Select at least one service type.");

            var selectedServices = await db.ServiceTypes
                .Where(x => requestedServiceTypeIds.Contains(x.ServiceTypeId) && x.IsActive)
                .ToListAsync();
            if (selectedServices.Count != requestedServiceTypeIds.Count)
                return BadRequest("One or more selected service types are invalid or inactive.");

            var pendingStatus = await db.RepairStatuses
                .FirstOrDefaultAsync(x => x.StatusName == "Pending");
            if (pendingStatus == null)
            {
                pendingStatus = new RepairStatus { StatusName = "Pending" };
                db.RepairStatuses.Add(pendingStatus);
                await db.SaveChangesAsync();
            }

            await using var transaction = await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);
            try
            {
                Customer customer;
                if (request.CustomerId > 0)
                {
                    var existingCustomer = await db.Customers.FirstOrDefaultAsync(x => x.CustomerId == request.CustomerId);
                    if (existingCustomer == null)
                        return BadRequest("The selected customer does not exist.");
                    customer = existingCustomer;
                }
                else
                {
                    var phone = request.CustomerContactNumber?.Trim() ?? string.Empty;
                    var email = request.CustomerEmail?.Trim() ?? string.Empty;
                    var matches = await db.Customers
                        .Where(x => (phone != string.Empty && x.ContactNumber == phone) ||
                                    (email != string.Empty && x.Email.ToLower() == email.ToLower()))
                        .ToListAsync();

                    if (matches.Count > 1)
                        return Conflict("The phone number and email match different customers. Verify the customer details.");

                    if (matches.Count == 1)
                    {
                        customer = matches[0];
                        if (!string.IsNullOrWhiteSpace(phone) && !string.IsNullOrWhiteSpace(customer.ContactNumber) &&
                            !string.Equals(customer.ContactNumber.Trim(), phone, StringComparison.OrdinalIgnoreCase))
                            return Conflict("The phone number matches a customer whose saved contact details differ. Verify the customer details.");
                        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(customer.Email) &&
                            !string.Equals(customer.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
                            return Conflict("The email matches a customer whose saved contact details differ. Verify the customer details.");

                        if (string.IsNullOrWhiteSpace(customer.ContactNumber) && !string.IsNullOrWhiteSpace(phone))
                            customer.ContactNumber = phone;
                        if (string.IsNullOrWhiteSpace(customer.Email) && !string.IsNullOrWhiteSpace(email))
                            customer.Email = email;
                    }
                    else
                    {
                        customer = new Customer
                        {
                            FullName = request.CustomerFullName!.Trim(),
                            ContactNumber = phone,
                            Email = email
                        };
                        db.Customers.Add(customer);
                    }

                    await db.SaveChangesAsync();
                }

                Computer device;
                if (request.DeviceId.GetValueOrDefault() > 0)
                {
                    var existingDevice = await db.Devices.FirstOrDefaultAsync(x =>
                        x.DeviceId == request.DeviceId!.Value && x.CustomerId == customer.CustomerId);
                    if (existingDevice == null)
                        return BadRequest("The selected device does not belong to the chosen customer.");
                    device = existingDevice;
                }
                else
                {
                    var serial = request.SerialNumber?.Trim() ?? string.Empty;
                    Computer? existingBySerial = null;
                    if (!string.IsNullOrWhiteSpace(serial))
                    {
                        existingBySerial = await db.Devices.FirstOrDefaultAsync(x =>
                            x.CustomerId == customer.CustomerId &&
                            x.SerialNumber.ToLower() == serial.ToLower());
                    }

                    if (existingBySerial != null)
                    {
                        device = existingBySerial;
                    }
                    else
                    {
                        device = new Computer
                        {
                            CustomerId = customer.CustomerId,
                            DeviceType = request.DeviceType.Trim(),
                            Brand = request.DeviceBrand.Trim(),
                            Model = request.DeviceModel.Trim(),
                            SerialNumber = serial
                        };
                        db.Devices.Add(device);
                        await db.SaveChangesAsync();
                    }
                }

                var estimatedCost = selectedServices.Sum(x => x.ServiceFee);

                string requestNumber;
                do
                {
                    requestNumber = $"SR-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant()}";
                }
                while (await db.ServiceRequests.AnyAsync(x => x.RequestNumber == requestNumber));

                var serviceRequest = new ServiceRequest
                {
                    CustomerId = customer.CustomerId,
                    DeviceId = device.DeviceId,
                    BranchId = branchId,
                    RepairStatusId = pendingStatus.RepairStatusId,
                    CreatedByUserId = currentUserId,
                    RequestNumber = requestNumber,
                    ProblemDescription = request.ProblemDescription.Trim(),
                    RequestDate = DateTime.UtcNow,
                    ExpectedCompletionDate = request.ExpectedCompletionDate?.ToUniversalTime(),
                    EstimatedCost = estimatedCost,
                    Remarks = request.Remarks?.Trim()
                };
                db.ServiceRequests.Add(serviceRequest);
                await db.SaveChangesAsync();

                foreach (var serviceType in selectedServices)
                {
                    db.RepairRequestServices.Add(new RepairRequestService
                    {
                        ServiceRequestId = serviceRequest.ServiceRequestId,
                        ServiceTypeId = serviceType.ServiceTypeId,
                        ServiceFee = serviceType.ServiceFee
                    });
                }

                db.RepairStatusHistories.Add(new RepairStatusHistory
                {
                    ServiceRequestId = serviceRequest.ServiceRequestId,
                    RepairStatusId = pendingStatus.RepairStatusId,
                    ChangedByUserId = currentUserId,
                    Remarks = "Service request created.",
                    ChangedAt = DateTime.UtcNow
                });

                await db.SaveChangesAsync();
                await transaction.CommitAsync();

                return CreatedAtAction(nameof(GetById), new { companyId, id = serviceRequest.ServiceRequestId }, new
                {
                    serviceRequest.ServiceRequestId,
                    serviceRequest.RequestNumber,
                    serviceRequest.CustomerId,
                    serviceRequest.DeviceId,
                    serviceRequest.BranchId,
                    serviceRequest.ProblemDescription,
                    Status = pendingStatus.StatusName,
                    serviceRequest.RequestDate,
                    serviceRequest.ExpectedCompletionDate,
                    serviceRequest.EstimatedCost
                });
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int companyId, int id, UpdateRepairStatusRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.ChangedByUserId != currentUserId)
                return Forbid();
            if (string.IsNullOrWhiteSpace(request.Status))
                return BadRequest("A status is required.");

            var allowedStatuses = new[] { "Pending", "Approved", "In Progress", "On Hold", "Ready for Pickup", "Completed", "Cancelled" };
            var statusName = allowedStatuses.FirstOrDefault(x => string.Equals(x, request.Status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (statusName == null) return BadRequest("Choose a supported repair status.");

            if (User.IsInRole("Manager"))
                return StatusCode(StatusCodes.Status403Forbidden, "Managers have read-only access to service requests and cannot change repair status.");

            if (User.IsInRole("Technician") && !TechnicianOwnedStatuses.Contains(statusName))
                return StatusCode(StatusCodes.Status403Forbidden, "Technicians can only update status to In Progress, On Hold, Ready for Pickup, or Completed.");

            if (User.IsInRole("Staff") && !StaffOwnedStatuses.Contains(statusName))
                return StatusCode(StatusCodes.Status403Forbidden, "Repair progress is owned by the assigned Technician. Staff can only Cancel or Release (Complete) a Ready for Pickup device.");

            await using var db = await _factory.CreateAsync(companyId);
            var serviceRequest = await db.ServiceRequests
                .Include(x => x.RepairStatus)
                .Include(x => x.Customer)
                .Include(x => x.Device)
                .FirstOrDefaultAsync(x => x.ServiceRequestId == id);
            if (serviceRequest == null) return NotFound("Service request not found.");
            if (User.IsInRole("Technician") && !await db.TechnicianAssignments.AnyAsync(
                x => x.ServiceRequestId == id && x.TechnicianId == currentUserId))
                return Forbid();
            if (!await db.Users.AnyAsync(x => x.UserId == currentUserId && x.IsActive))
                return BadRequest("The user recording the status change is not active or does not exist.");

            var status = await db.RepairStatuses.FirstOrDefaultAsync(x => x.StatusName == statusName);
            if (status == null)
            {
                status = new RepairStatus { StatusName = statusName };
                db.RepairStatuses.Add(status);
                await db.SaveChangesAsync();
            }

            if (serviceRequest.RepairStatusId != status.RepairStatusId)
            {
                var currentStatusName = serviceRequest.RepairStatus.StatusName;
                if (AllowedTransitions.TryGetValue(currentStatusName, out var nextAllowed) &&
                    !nextAllowed.Any(x => string.Equals(x, statusName, StringComparison.OrdinalIgnoreCase)))
                {
                    return Conflict($"Cannot transition status from '{currentStatusName}' to '{statusName}'.");
                }

                serviceRequest.RepairStatusId = status.RepairStatusId;
                if (statusName == "Completed")
                {
                    serviceRequest.ActualCompletionDate = DateTime.UtcNow;
                    if (!serviceRequest.FinalCost.HasValue)
                        serviceRequest.FinalCost = serviceRequest.EstimatedCost;
                }
                else if (string.Equals(currentStatusName, "Completed", StringComparison.OrdinalIgnoreCase))
                    serviceRequest.ActualCompletionDate = null;

                db.RepairStatusHistories.Add(new RepairStatusHistory
                {
                    ServiceRequestId = id,
                    RepairStatusId = status.RepairStatusId,
                    ChangedByUserId = request.ChangedByUserId,
                    Remarks = request.Remarks?.Trim(),
                    ChangedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();
            }

            return Ok(new
            {
                serviceRequest.ServiceRequestId,
                Status = statusName
            });
        }

        [HttpPost("{id:int}/history")]
        public async Task<IActionResult> AddWorkHistory(int companyId, int id, AddServiceHistoryRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.TechnicianId != currentUserId)
                return Forbid();
            if (string.IsNullOrWhiteSpace(request.Description))
                return BadRequest("A work description is required.");
            if (request.ServiceCost < 0) return BadRequest("Service cost cannot be negative.");

            await using var db = await _factory.CreateAsync(companyId);
            var serviceRequest = await db.ServiceRequests
                .Include(x => x.RepairStatus)
                .FirstOrDefaultAsync(x => x.ServiceRequestId == id);
            if (serviceRequest == null) return NotFound("Service request not found.");
            if (string.Equals(serviceRequest.RepairStatus.StatusName, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(serviceRequest.RepairStatus.StatusName, "Completed", StringComparison.OrdinalIgnoreCase))
                return Conflict("Cannot log work on a completed or cancelled service request.");
            var technician = await db.Users.Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.UserId == request.TechnicianId && x.IsActive);
            if (technician == null || !string.Equals(technician.Role.RoleName, "Technician", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Select an active technician account.");
            if (!await db.TechnicianAssignments.AnyAsync(x => x.ServiceRequestId == id && x.TechnicianId == request.TechnicianId))
                return BadRequest("Only a technician assigned to this request can record work history.");

            db.ServiceHistories.Add(new ServiceHistory
            {
                ServiceRequestId = id,
                TechnicianId = request.TechnicianId,
                Description = request.Description.Trim(),
                ServiceDate = DateTime.UtcNow,
                ServiceCost = request.ServiceCost,
                Remarks = request.Remarks?.Trim()
            });
            if (request.ServiceCost > 0)
            {
                if (!serviceRequest.FinalCost.HasValue)
                {
                    var servicesTotal = await db.RepairRequestServices
                        .Where(x => x.ServiceRequestId == id)
                        .SumAsync(x => (decimal?)x.ServiceFee) ?? 0m;
                    var baseCost = servicesTotal > 0 ? servicesTotal : serviceRequest.EstimatedCost;
                    serviceRequest.FinalCost = baseCost + request.ServiceCost;
                }
                else
                {
                    serviceRequest.FinalCost += request.ServiceCost;
                }
            }

            await db.SaveChangesAsync();
            return Ok(new { serviceRequest.ServiceRequestId, serviceRequest.FinalCost });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, UpdateServiceRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.ProblemDescription))
                return BadRequest("Problem description is required.");

            await using var db = await _factory.CreateAsync(companyId);
            var serviceRequest = await db.ServiceRequests
                .Include(x => x.RepairStatus)
                .Include(x => x.Device)
                .Include(x => x.Payments)
                .Include(x => x.Services)
                .FirstOrDefaultAsync(x => x.ServiceRequestId == id);
            if (serviceRequest == null)
                return NotFound("Service request not found.");

            var statusName = serviceRequest.RepairStatus?.StatusName ?? "";
            if (string.Equals(statusName, "Completed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(statusName, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return Conflict("Completed or cancelled service requests cannot be edited.");
            }

            if (request.ServiceTypeId.HasValue && request.ServiceTypeId.Value > 0)
            {
                bool hasPaid = serviceRequest.Payments.Any(p => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase));
                if (hasPaid)
                    return Conflict("Service type cannot be changed after a payment has been recorded.");

                var svc = await db.ServiceTypes.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.ServiceTypeId == request.ServiceTypeId.Value && x.IsActive);
                if (svc == null)
                    return BadRequest("Selected service type was not found or is inactive.");

                if (serviceRequest.Services.Count == 1)
                {
                    var existingSvc = serviceRequest.Services.First();
                    existingSvc.ServiceTypeId = svc.ServiceTypeId;
                    existingSvc.ServiceFee = svc.ServiceFee;
                }
                else
                {
                    if (serviceRequest.Services.Count > 0)
                        db.RepairRequestServices.RemoveRange(serviceRequest.Services);
                    db.RepairRequestServices.Add(new RepairRequestService
                    {
                        ServiceRequestId = serviceRequest.ServiceRequestId,
                        ServiceTypeId = svc.ServiceTypeId,
                        ServiceFee = svc.ServiceFee
                    });
                }
                serviceRequest.EstimatedCost = svc.ServiceFee;
                if (serviceRequest.FinalCost.HasValue)
                    serviceRequest.FinalCost = svc.ServiceFee;
            }

            if (serviceRequest.Device != null)
            {
                if (!string.IsNullOrWhiteSpace(request.DeviceType))
                    serviceRequest.Device.DeviceType = request.DeviceType.Trim();
                if (!string.IsNullOrWhiteSpace(request.DeviceBrand))
                    serviceRequest.Device.Brand = request.DeviceBrand.Trim();
                if (!string.IsNullOrWhiteSpace(request.DeviceModel))
                    serviceRequest.Device.Model = request.DeviceModel.Trim();
                serviceRequest.Device.SerialNumber = string.IsNullOrWhiteSpace(request.SerialNumber)
                    ? string.Empty
                    : request.SerialNumber.Trim();
            }

            serviceRequest.ProblemDescription = request.ProblemDescription.Trim();
            serviceRequest.ExpectedCompletionDate = request.ExpectedCompletionDate;
            serviceRequest.Remarks = request.Remarks?.Trim();

            await db.SaveChangesAsync();
            return Ok(new
            {
                serviceRequest.ServiceRequestId,
                serviceRequest.ProblemDescription,
                serviceRequest.ExpectedCompletionDate,
                serviceRequest.EstimatedCost,
                serviceRequest.Remarks
            });
        }
    }

    public sealed class UpdateServiceRequestDto
    {
        public int? ServiceTypeId { get; set; }
        public string? DeviceType { get; set; }
        public string? DeviceBrand { get; set; }
        public string? DeviceModel { get; set; }
        public string? SerialNumber { get; set; }
        public string ProblemDescription { get; set; } = string.Empty;
        public DateTime? ExpectedCompletionDate { get; set; }
        public string? Remarks { get; set; }
    }

    public sealed class UpdateRepairStatusRequest
    {
        public string Status { get; set; } = string.Empty;
        public int ChangedByUserId { get; set; }
        public string? Remarks { get; set; }
    }

    public sealed class AddServiceHistoryRequest
    {
        public int TechnicianId { get; set; }
        public string Description { get; set; } = string.Empty;
        public decimal ServiceCost { get; set; }
        public string? Remarks { get; set; }
    }

    public class CreateServiceRequest
    {
        public int CustomerId { get; set; }
        public int? DeviceId { get; set; }
        public int? BranchId { get; set; }
        public string CustomerFullName { get; set; } = string.Empty;
        public string? CustomerContactNumber { get; set; }
        public string? CustomerEmail { get; set; }
        public int? CreatedByUserId { get; set; }
        public string DeviceType { get; set; } = string.Empty;
        public string DeviceBrand { get; set; } = string.Empty;
        public string DeviceModel { get; set; } = string.Empty;
        public string? SerialNumber { get; set; }
        public string ProblemDescription { get; set; } = string.Empty;
        public DateTime? ExpectedCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public string? Remarks { get; set; }
        public List<int>? ServiceTypeIds { get; set; }
    }

    public class ServiceRequestResponse
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string DeviceBrand { get; set; } = string.Empty;
        public string DeviceModel { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string ProblemDescription { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime RequestDate { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal? FinalCost { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public decimal BalanceDue { get; set; }
        public string AssignedTechnicians { get; set; } = string.Empty;
    }

    public class ServiceRequestDetailResponse
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerContactNumber { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public int DeviceId { get; set; }
        public string DeviceType { get; set; } = string.Empty;
        public string DeviceBrand { get; set; } = string.Empty;
        public string DeviceModel { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string CreatedByUserName { get; set; } = string.Empty;
        public string ProblemDescription { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime RequestDate { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal? FinalCost { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal BalanceDue { get; set; }
        public string? Remarks { get; set; }
        public List<RequestServiceLineDto> Services { get; set; } = new();
        public List<RequestAssignmentDto> Assignments { get; set; } = new();
        public List<RequestStatusHistoryDto> StatusHistories { get; set; } = new();
        public List<RequestWorkHistoryDto> ServiceHistories { get; set; } = new();
        public List<RequestPartUsedDto> PartsUsed { get; set; } = new();
        public List<RequestPaymentDto> Payments { get; set; } = new();
    }

    public class RequestServiceLineDto
    {
        public int RepairRequestServiceId { get; set; }
        public int ServiceTypeId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public decimal ServiceFee { get; set; }
    }

    public class RequestAssignmentDto
    {
        public int TechnicianAssignmentId { get; set; }
        public int TechnicianId { get; set; }
        public string TechnicianName { get; set; } = string.Empty;
        public DateTime AssignedDate { get; set; }
        public string? Remarks { get; set; }
    }

    public class RequestStatusHistoryDto
    {
        public int RepairStatusHistoryId { get; set; }
        public string StatusName { get; set; } = string.Empty;
        public string ChangedByUserName { get; set; } = string.Empty;
        public DateTime ChangedAt { get; set; }
        public string? Remarks { get; set; }
    }

    public class RequestWorkHistoryDto
    {
        public int ServiceHistoryId { get; set; }
        public int TechnicianId { get; set; }
        public string TechnicianName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime ServiceDate { get; set; }
        public decimal ServiceCost { get; set; }
        public string? Remarks { get; set; }
    }

    public class RequestPartUsedDto
    {
        public int InventoryTransactionId { get; set; }
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string TransactionType { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public DateTime TransactionDate { get; set; }
        public string PerformedBy { get; set; } = string.Empty;
        public string? Remarks { get; set; }
    }

    public class RequestPaymentDto
    {
        public int PaymentId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public DateTime? PaymentDate { get; set; }
        public string? ReferenceNumber { get; set; }
    }

    public class OperatorLookupResponse
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
    }
}
