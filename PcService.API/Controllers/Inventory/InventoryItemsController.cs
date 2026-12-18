using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/inventory-items")]
    public class InventoryItemsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;

        public InventoryItemsController(ITenantDbContextFactory factory)
        {
            _factory = factory;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<InventoryItemResponse>>> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var items = await db.InventoryItems.AsNoTracking().OrderBy(x => x.ItemName).ToListAsync();
            var loanTotals = await db.EquipmentLoans.AsNoTracking()
                .GroupBy(loan => loan.InventoryItemId)
                .Select(group => new
                {
                    InventoryItemId = group.Key,
                    Borrowed = group.Where(loan => loan.Status == "Borrowed").Sum(loan => (int?)loan.Quantity) ?? 0,
                    DamagedOrMissing = group.Where(loan => loan.Status == "Damaged" || loan.Status == "Missing")
                        .Sum(loan => (int?)loan.Quantity) ?? 0
                }).ToDictionaryAsync(totals => totals.InventoryItemId);
            var responses = new List<InventoryItemResponse>();
            foreach (var item in items)
            {
                loanTotals.TryGetValue(item.InventoryItemId, out var totals);
                var borrowed = totals == null ? 0 : totals.Borrowed;
                var damagedOrMissing = totals == null ? 0 : totals.DamagedOrMissing;
                var response = ToResponse(item);
                response.BorrowedQuantity = borrowed;
                response.DamagedOrMissingQuantity = damagedOrMissing;
                response.AvailableQuantity = string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase)
                    ? Math.Max(0, item.QuantityInStock - borrowed - damagedOrMissing)
                    : item.QuantityInStock;
                responses.Add(response);
            }
            return Ok(responses);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<InventoryItemResponse>> GetById(int companyId, int id)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(x => x.InventoryItemId == id);
            if (item == null) return NotFound("Inventory item not found.");
            var response = ToResponse(item);
            response.BorrowedQuantity = await db.EquipmentLoans.AsNoTracking()
                .Where(loan => loan.InventoryItemId == id && loan.Status == "Borrowed")
                .SumAsync(loan => (int?)loan.Quantity) ?? 0;
            response.DamagedOrMissingQuantity = await db.EquipmentLoans.AsNoTracking()
                .Where(loan => loan.InventoryItemId == id && (loan.Status == "Damaged" || loan.Status == "Missing"))
                .SumAsync(loan => (int?)loan.Quantity) ?? 0;
            response.AvailableQuantity = string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase)
                ? Math.Max(0, item.QuantityInStock - response.BorrowedQuantity - response.DamagedOrMissingQuantity)
                : item.QuantityInStock;
            return Ok(response);
        }

        [HttpPost]
        public async Task<ActionResult<InventoryItemResponse>> Create(
            int companyId,
            [FromBody] CreateInventoryItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ItemName) ||
                string.IsNullOrWhiteSpace(request.Category))
            {
                return BadRequest("Item name and category are required.");
            }

            if (request.QuantityInStock != 0)
                return BadRequest("Create items with zero stock, then use an inventory transaction to record received stock.");
            if (request.ItemType != "Consumable" && request.ItemType != "Equipment")
                return BadRequest("Item type must be Consumable or Equipment.");

            if (request.ReorderLevel < 0 || request.UnitPrice < 0)
            {
                return BadRequest("Reorder level and unit price cannot be negative.");
            }

            await using var db = await _factory.CreateAsync(companyId);
            var item = new InventoryItem
            {
                ItemName = request.ItemName.Trim(),
                Description = request.Description?.Trim(),
                Category = request.Category.Trim(),
                SKU = string.IsNullOrWhiteSpace(request.SKU) ? null : request.SKU.Trim(),
                ItemType = request.ItemType,
                QuantityInStock = request.QuantityInStock,
                ReorderLevel = request.ReorderLevel,
                UnitPrice = request.UnitPrice,
                IsActive = request.IsActive
            };

            db.InventoryItems.Add(item);
            await db.SaveChangesAsync();

            var response = ToResponse(item);
            return CreatedAtAction(
                nameof(GetById),
                new { companyId, id = item.InventoryItemId },
                response);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<InventoryItemResponse>> Update(
            int companyId,
            int id,
            [FromBody] CreateInventoryItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ItemName) ||
                string.IsNullOrWhiteSpace(request.Category))
            {
                return BadRequest("Item name and category are required.");
            }
            if (request.ReorderLevel < 0 || request.UnitPrice < 0)
                return BadRequest("Reorder level and unit price cannot be negative.");

            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.InventoryItems.FirstOrDefaultAsync(x => x.InventoryItemId == id);
            if (item == null) return NotFound("Inventory item not found.");

            item.ItemName = request.ItemName.Trim();
            item.Category = request.Category.Trim();
            item.Description = request.Description?.Trim();
            if (!string.IsNullOrWhiteSpace(request.SKU)) item.SKU = request.SKU.Trim();
            item.ItemType = string.Equals(request.ItemType?.Trim(), "Equipment", StringComparison.OrdinalIgnoreCase)
                ? "Equipment"
                : "Consumable";
            item.ReorderLevel = request.ReorderLevel;
            item.UnitPrice = request.UnitPrice;
            item.IsActive = request.IsActive;
            await db.SaveChangesAsync();

            return Ok(ToResponse(item));
        }

        [HttpGet("~/api/companies/{companyId:int}/inventory-transactions")]
        public async Task<IActionResult> GetTransactions(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var rows = await db.InventoryTransactions.AsNoTracking()
                .OrderByDescending(x => x.TransactionDate)
                .Select(x => new
                {
                    x.InventoryTransactionId,
                    x.InventoryItemId,
                    ItemName = x.InventoryItem.ItemName,
                    x.TransactionType,
                    x.Quantity,
                    x.TransactionDate,
                    PerformedBy = x.PerformedByUser.FullName,
                    x.ServiceRequestId,
                    x.Remarks
                }).ToListAsync();
            return Ok(rows);
        }

        [HttpPost("~/api/companies/{companyId:int}/inventory-transactions")]
        public async Task<IActionResult> CreateTransaction(int companyId, CreateInventoryTransactionRequest request)
        {
            if (request.InventoryItemId <= 0 || request.Quantity <= 0)
                return BadRequest("Item and positive quantity are required.");
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.PerformedByUserId != currentUserId) return Forbid();
            var type = request.TransactionType?.Trim().ToLowerInvariant();
            if (type != "received" && type != "used" && type != "adjustment")
                return BadRequest("Transaction type must be Received, Used, or Adjustment.");
            if (User.IsInRole("Technician") && type != "used")
                return Forbid();

            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.InventoryItems.FirstOrDefaultAsync(x => x.InventoryItemId == request.InventoryItemId && x.IsActive);
            if (item == null) return BadRequest("Inventory item not found or inactive.");
            if (string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase) && type == "used")
                return BadRequest("Reusable equipment must be checked out and returned through equipment tracking.");
            if (!await db.Users.AnyAsync(x => x.UserId == currentUserId && x.IsActive))
                return Forbid();
            if (request.ServiceRequestId.HasValue && !await db.ServiceRequests.AnyAsync(x => x.ServiceRequestId == request.ServiceRequestId))
                return BadRequest("Service request not found.");

            int signedQuantity = type == "received" ? request.Quantity : -request.Quantity;
            if (type == "adjustment") signedQuantity = request.AdjustmentDirection == "Add" ? request.Quantity : -request.Quantity;
            if (item.QuantityInStock + signedQuantity < 0) return Conflict("This transaction would reduce stock below zero.");

            item.QuantityInStock += signedQuantity;
            var transaction = new InventoryTransaction
            {
                InventoryItemId = item.InventoryItemId,
                PerformedByUserId = request.PerformedByUserId,
                ServiceRequestId = request.ServiceRequestId,
                TransactionType = type == "adjustment" ? "Adjustment " + request.AdjustmentDirection : char.ToUpperInvariant(type[0]) + type.Substring(1),
                Quantity = request.Quantity,
                TransactionDate = DateTime.UtcNow,
                Remarks = request.Remarks?.Trim()
            };
            db.InventoryTransactions.Add(transaction);

            decimal addedCost = 0m;
            if (type == "used" && request.ServiceRequestId.HasValue && item.UnitPrice > 0m)
            {
                var sr = await db.ServiceRequests.FirstOrDefaultAsync(x => x.ServiceRequestId == request.ServiceRequestId.Value);
                if (sr != null)
                {
                    addedCost = item.UnitPrice * request.Quantity;
                    if (sr.FinalCost.HasValue)
                    {
                        sr.FinalCost += addedCost;
                    }
                    else
                    {
                        var servicesTotal = await db.RepairRequestServices
                            .Where(x => x.ServiceRequestId == sr.ServiceRequestId)
                            .SumAsync(x => (decimal?)x.ServiceFee) ?? 0m;
                        var baseCost = servicesTotal > 0m ? servicesTotal : sr.EstimatedCost;
                        sr.FinalCost = baseCost + addedCost;
                    }
                }
            }

            await db.SaveChangesAsync();
            return Ok(new { transaction.InventoryTransactionId, item.QuantityInStock, addedCost });
        }

        [HttpGet("~/api/companies/{companyId:int}/equipment-loans")]
        public async Task<IActionResult> GetEquipmentLoans(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            IQueryable<EquipmentLoan> query = db.EquipmentLoans.AsNoTracking();
            if (User.IsInRole("Technician") && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentTechId))
                query = query.Where(x => x.BorrowerUserId == currentTechId);

            var loans = await query
                .OrderByDescending(x => x.Status == "Borrowed")
                .ThenByDescending(x => x.CheckedOutAt)
                .Select(x => new
                {
                    x.EquipmentLoanId,
                    x.InventoryItemId,
                    ItemName = x.InventoryItem.ItemName,
                    x.BorrowerUserId,
                    BorrowerName = x.Borrower.FullName,
                    PerformedByName = x.PerformedByUser.FullName,
                    x.ServiceRequestId,
                    x.Quantity,
                    x.Status,
                    x.CheckedOutAt,
                    x.ClosedAt,
                    x.Remarks
                }).ToListAsync();
            return Ok(loans);
        }

        [HttpPost("~/api/companies/{companyId:int}/equipment-loans")]
        public async Task<IActionResult> CheckOutEquipment(int companyId, CreateEquipmentLoanRequest request)
        {
            if (request.InventoryItemId <= 0 || request.BorrowerUserId <= 0 || request.Quantity <= 0)
                return BadRequest("Equipment item, employee, and positive quantity are required.");
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();

            await using var db = await _factory.CreateAsync(companyId);
            var item = await db.InventoryItems.FirstOrDefaultAsync(x => x.InventoryItemId == request.InventoryItemId && x.IsActive);
            if (item == null) return BadRequest("Inventory item not found or inactive.");
            if (!string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Only Equipment items can be checked out. Use Stock Out / Issue for Consumables.");

            var borrower = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == request.BorrowerUserId && x.IsActive);
            if (borrower == null) return BadRequest("Selected employee was not found or is inactive.");

            int outCount = await db.EquipmentLoans.AsNoTracking()
                .Where(x => x.InventoryItemId == item.InventoryItemId &&
                            (x.Status == "Borrowed" || x.Status == "Damaged" || x.Status == "Missing"))
                .SumAsync(x => (int?)x.Quantity) ?? 0;
            int available = Math.Max(0, item.QuantityInStock - outCount);
            if (request.Quantity > available)
                return Conflict($"Only {available} unit(s) of {item.ItemName} are currently available to check out.");

            var loan = new EquipmentLoan
            {
                InventoryItemId = item.InventoryItemId,
                BorrowerUserId = borrower.UserId,
                PerformedByUserId = currentUserId,
                ServiceRequestId = request.ServiceRequestId,
                Quantity = request.Quantity,
                Status = "Borrowed",
                CheckedOutAt = DateTime.UtcNow,
                Remarks = request.Remarks?.Trim()
            };
            db.EquipmentLoans.Add(loan);
            await db.SaveChangesAsync();
            return Ok(new { loan.EquipmentLoanId, loan.Status, AvailableQuantity = available - request.Quantity });
        }

        [HttpPut("~/api/companies/{companyId:int}/equipment-loans/{loanId:int}/close")]
        public async Task<IActionResult> CloseEquipmentLoan(int companyId, int loanId, CloseEquipmentLoanRequest request)
        {
            var status = request.Status?.Trim();
            if (status != "Returned" && status != "Damaged" && status != "Missing")
                return BadRequest("Status must be Returned, Damaged, or Missing.");

            await using var db = await _factory.CreateAsync(companyId);
            var loan = await db.EquipmentLoans.FirstOrDefaultAsync(x => x.EquipmentLoanId == loanId);
            if (loan == null) return NotFound("Equipment check-out record not found.");
            if (!string.Equals(loan.Status, "Borrowed", StringComparison.OrdinalIgnoreCase))
                return Conflict("This equipment check-out is already closed.");

            loan.Status = status;
            loan.ClosedAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(request.Remarks))
            {
                loan.Remarks = string.IsNullOrWhiteSpace(loan.Remarks)
                    ? request.Remarks.Trim()
                    : loan.Remarks + " | " + request.Remarks.Trim();
            }
            await db.SaveChangesAsync();
            return Ok(new { loan.EquipmentLoanId, loan.Status, loan.ClosedAt });
        }

        private static InventoryItemResponse ToResponse(InventoryItem item)
        {
            return new InventoryItemResponse
            {
                InventoryItemId = item.InventoryItemId,
                ItemName = item.ItemName,
                Description = item.Description,
                Category = item.Category,
                SKU = item.SKU,
                ItemType = item.ItemType,
                QuantityInStock = item.QuantityInStock,
                ReorderLevel = item.ReorderLevel,
                UnitPrice = item.UnitPrice,
                IsActive = item.IsActive
            };
        }
    }

    public sealed class CreateInventoryItemRequest
    {
        public string ItemName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Category { get; set; } = string.Empty;
        public string? SKU { get; set; }
        public string ItemType { get; set; } = "Consumable";
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class CreateInventoryTransactionRequest
    {
        public int InventoryItemId { get; set; }
        public int PerformedByUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public string TransactionType { get; set; } = string.Empty;
        public string AdjustmentDirection { get; set; } = "Add";
        public int Quantity { get; set; }
        public string? Remarks { get; set; }
    }

    public sealed class InventoryItemResponse
    {
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Category { get; set; } = string.Empty;
        public string? SKU { get; set; }
        public string ItemType { get; set; } = "Consumable";
        public int QuantityInStock { get; set; }
        public int AvailableQuantity { get; set; }
        public int BorrowedQuantity { get; set; }
        public int DamagedOrMissingQuantity { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class CreateEquipmentLoanRequest
    {
        public int InventoryItemId { get; set; }
        public int BorrowerUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public int Quantity { get; set; } = 1;
        public string? Remarks { get; set; }
    }

    public sealed class CloseEquipmentLoanRequest
    {
        public string Status { get; set; } = "Returned";
        public string? Remarks { get; set; }
    }
}
