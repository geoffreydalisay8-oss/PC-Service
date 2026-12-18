using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/payments")]
    public class PaymentsController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        public PaymentsController(ITenantDbContextFactory factory) { _factory = factory; }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var effectiveBranchId = await PCService.API.Services.BranchAccessHelper.ResolveEffectiveBranchIdAsync(User, db, null);
            var query = db.Payments.AsNoTracking();
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                query = query.Where(x => x.ServiceRequest.BranchId == effectiveBranchId.Value);

            var payments = await query
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new PaymentResponse
                {
                    PaymentId = x.PaymentId,
                    ServiceRequestId = x.ServiceRequestId,
                    RequestNumber = x.ServiceRequest.RequestNumber,
                    CustomerName = x.ServiceRequest.Customer.FullName,
                    BranchName = x.ServiceRequest.Branch != null ? x.ServiceRequest.Branch.BranchName : string.Empty,
                    AmountDue = x.ServiceRequest.FinalCost ?? x.ServiceRequest.EstimatedCost,
                    Amount = x.Amount,
                    PaymentMethod = x.PaymentMethod,
                    PaymentStatus = x.PaymentStatus,
                    PaymentDate = x.PaymentDate,
                    ReferenceNumber = x.ReferenceNumber,
                    Remarks = x.Remarks
                }).ToListAsync();
            return Ok(payments);
        }

        [HttpPost]
        public async Task<IActionResult> Create(int companyId, CreatePaymentRequest request)
        {
            if (request.ServiceRequestId <= 0) return BadRequest("Select a service request.");
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.RecordedByUserId != currentUserId) return Forbid();
            if (request.Amount <= 0) return BadRequest("Payment amount must be greater than zero.");
            var paymentStatus = string.Equals(request.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase) ? "Pending" :
                string.Equals(request.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ? "Paid" : null;
            if (paymentStatus == null) return BadRequest("Payment status must be Paid or Pending.");
            var paymentMethod = request.PaymentMethod?.Trim();
            if (string.IsNullOrWhiteSpace(paymentMethod)) return BadRequest("Payment method is required.");

            await using var db = await _factory.CreateAsync(companyId);

            // Serializable so two cashiers cannot both record "Paid" against the same balance.
            // Early returns dispose the transaction, which rolls it back.
            await using var transaction = await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

            var serviceRequest = await db.ServiceRequests
                .Include(x => x.RepairStatus)
                .FirstOrDefaultAsync(x => x.ServiceRequestId == request.ServiceRequestId);
            if (serviceRequest == null) return BadRequest("Service request not found.");
            var reqStatus = serviceRequest.RepairStatus.StatusName;
            if (string.Equals(reqStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                return Conflict("Cannot record payment for a cancelled service request.");
            if (!await db.Users.AnyAsync(x => x.UserId == currentUserId && x.IsActive)) return Forbid();

            var totalCost = serviceRequest.FinalCost ?? serviceRequest.EstimatedCost;
            var alreadyPaid = await db.Payments
                .Where(x => x.ServiceRequestId == request.ServiceRequestId && x.PaymentStatus == "Paid")
                .SumAsync(x => (decimal?)x.Amount) ?? 0;
            var balanceDue = Math.Max(0m, totalCost - alreadyPaid);
            if (paymentStatus == "Paid" && balanceDue <= 0)
                return Conflict("This service request is already fully paid.");

            string? appliedTierNote = null;
            if (paymentStatus == "Paid" && alreadyPaid <= 0m)
            {
                var customerLoyalty = await db.CustomerLoyalties.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CustomerId == serviceRequest.CustomerId);
                decimal tierPct = GetTierDiscountPercent(customerLoyalty?.MembershipLevel);
                if (tierPct > 0m)
                {
                    decimal tierDiscount = Math.Round(balanceDue * (tierPct / 100m), 2, MidpointRounding.AwayFromZero);
                    if (tierDiscount >= balanceDue)
                        tierDiscount = Math.Max(0m, balanceDue - 0.01m);
                    if (tierDiscount > 0m)
                    {
                        balanceDue = Math.Round(Math.Max(0.01m, balanceDue - tierDiscount), 2, MidpointRounding.AwayFromZero);
                        totalCost = Math.Round(Math.Max(0.01m, totalCost - tierDiscount), 2, MidpointRounding.AwayFromZero);
                        serviceRequest.FinalCost = totalCost;
                        appliedTierNote = string.Format("Tier: {0} {1:0}% (-{2:0.00})", customerLoyalty!.MembershipLevel, tierPct, tierDiscount);
                    }
                }
            }

            string? appliedPromoNote = null;
            if (paymentStatus == "Paid" && request.PromotionId.HasValue && request.PromotionId.Value > 0)
            {
                var promo = await CustomerLoyaltyController.LoadPromotionByIdAsync(db, request.PromotionId.Value);
                if (promo == null || !promo.IsActive)
                    return BadRequest("Selected promotion is not active.");
                var today = DateTime.Today;
                if (today < promo.StartDate.Date || today > promo.EndDate.Date)
                    return BadRequest("Selected promotion is outside its valid dates.");

                decimal discount = Math.Round(balanceDue * (promo.DiscountValue / 100m), 2, MidpointRounding.AwayFromZero);
                if (discount >= balanceDue)
                    discount = Math.Max(0m, balanceDue - 0.01m);

                balanceDue = Math.Round(Math.Max(0.01m, balanceDue - discount), 2, MidpointRounding.AwayFromZero);
                serviceRequest.FinalCost = Math.Round(Math.Max(0.01m, totalCost - discount), 2, MidpointRounding.AwayFromZero);
                appliedPromoNote = string.Format("Promo: {0} (-{1:0.00})", promo.PromoName, discount);
            }

            if (paymentStatus == "Paid" && Math.Abs(request.Amount - balanceDue) > 0.01m)
                return BadRequest("Full payment is required. Amount must equal the balance due of " + balanceDue.ToString("0.00") + ".");

            decimal appliedAmount = paymentStatus == "Paid" ? Math.Min(request.Amount, balanceDue) : request.Amount;
            var combinedRemarks = string.Join(" | ", new[] { request.Remarks?.Trim(), appliedTierNote, appliedPromoNote }.Where(s => !string.IsNullOrWhiteSpace(s)));

            var payment = new Payment
            {
                ServiceRequestId = request.ServiceRequestId,
                RecordedByUserId = request.RecordedByUserId,
                Amount = appliedAmount,
                PaymentMethod = paymentMethod,
                PaymentStatus = paymentStatus,
                PaymentDate = paymentStatus == "Paid" ? DateTime.UtcNow : null,
                ReferenceNumber = request.ReferenceNumber?.Trim(),
                Remarks = string.IsNullOrWhiteSpace(combinedRemarks) ? null : combinedRemarks
            };
            db.Payments.Add(payment);

            // Auto-award loyalty points on paid payments (1 point per 100 spent, minimum 1).
            if (paymentStatus == "Paid")
            {
                var loyalty = await db.CustomerLoyalties
                    .FirstOrDefaultAsync(x => x.CustomerId == serviceRequest.CustomerId);
                if (loyalty != null)
                {
                    var policy = await CustomerLoyaltyController.LoadPolicyFromDbAsync(db);
                    int pts = Math.Max(1, (int)Math.Floor(appliedAmount / Math.Max(1m, policy.AmountPerPoint)));
                    loyalty.PointsBalance += pts;
                    loyalty.MembershipLevel = CustomerLoyaltyController.ComputeTier(loyalty.PointsBalance, policy);
                    db.LoyaltyTransactions.Add(new LoyaltyTransaction
                    {
                        CustomerLoyaltyId = loyalty.CustomerLoyaltyId,
                        Points = pts,
                        TransactionType = "Earn",
                        Description = "Auto-awarded from payment on " + serviceRequest.RequestNumber,
                        TransactionDate = DateTime.UtcNow
                    });
                }
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return Ok(new { payment.PaymentId });
        }

        [HttpGet("requests")]
        public async Task<IActionResult> GetRequests(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var requests = await db.ServiceRequests.AsNoTracking()
                .Include(x => x.RepairStatus)
                .Include(x => x.Customer)
                .Include(x => x.Payments)
                .Where(x => x.RepairStatus.StatusName != "Cancelled")
                .OrderByDescending(x => x.RequestDate)
                .ToListAsync();

            var response = requests.Select(x =>
            {
                var totalCost = x.FinalCost ?? x.EstimatedCost;
                var paidAmount = x.Payments
                    .Where(p => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                    .Sum(p => p.Amount);
                var balanceDue = Math.Max(0m, totalCost - paidAmount);
                return new PaymentRequestResponse
                {
                    ServiceRequestId = x.ServiceRequestId,
                    RequestNumber = x.RequestNumber,
                    CustomerName = x.Customer.FullName,
                    TotalCost = totalCost,
                    PaidAmount = paidAmount,
                    BalanceDue = balanceDue
                };
            }).Where(x => x.BalanceDue > 0).ToList();

            return Ok(response);
        }

        [HttpPut("{id:int}/void")]
        public async Task<IActionResult> VoidPayment(int companyId, int id, VoidPaymentRequest request)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (string.IsNullOrWhiteSpace(request.Reason))
                return BadRequest("A reason is required to void a payment.");

            await using var db = await _factory.CreateAsync(companyId);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var payment = await db.Payments
                .Include(p => p.ServiceRequest)
                .FirstOrDefaultAsync(p => p.PaymentId == id);
            if (payment == null) return NotFound("Payment not found.");
            if (string.Equals(payment.PaymentStatus, "Voided", StringComparison.OrdinalIgnoreCase))
                return Conflict("This payment is already voided.");
            if (!string.Equals(payment.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                return Conflict("Only Paid payments can be voided.");

            payment.PaymentStatus = "Voided";
            var voidNote = "Voided: " + request.Reason.Trim();
            payment.Remarks = string.IsNullOrWhiteSpace(payment.Remarks) ? voidNote : (payment.Remarks + " | " + voidNote);

            if (payment.ServiceRequest != null)
            {
                var loyalty = await db.CustomerLoyalties.FirstOrDefaultAsync(x => x.CustomerId == payment.ServiceRequest.CustomerId);
                if (loyalty != null)
                {
                    var policy = await CustomerLoyaltyController.LoadPolicyFromDbAsync(db);
                    int pts = Math.Max(1, (int)Math.Floor(payment.Amount / Math.Max(1m, policy.AmountPerPoint)));
                    int deducted = Math.Min(loyalty.PointsBalance, pts);
                    if (deducted > 0)
                    {
                        loyalty.PointsBalance -= deducted;
                        loyalty.MembershipLevel = CustomerLoyaltyController.ComputeTier(loyalty.PointsBalance, policy);
                        db.LoyaltyTransactions.Add(new LoyaltyTransaction
                        {
                            CustomerLoyaltyId = loyalty.CustomerLoyaltyId,
                            Points = -deducted,
                            TransactionType = "Void",
                            Description = "Reversed points from voided payment on " + payment.ServiceRequest.RequestNumber,
                            TransactionDate = DateTime.UtcNow
                        });
                    }
                }
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return NoContent();
        }

        private static decimal GetTierDiscountPercent(string? tier)
        {
            if (string.Equals(tier, "Platinum", StringComparison.OrdinalIgnoreCase)) return 15m;
            if (string.Equals(tier, "Gold", StringComparison.OrdinalIgnoreCase)) return 10m;
            if (string.Equals(tier, "Silver", StringComparison.OrdinalIgnoreCase)) return 5m;
            return 0m;
        }
    }

    public class VoidPaymentRequest
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class PaymentRequestResponse
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public decimal TotalCost { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal BalanceDue { get; set; }
    }

    public class CreatePaymentRequest
    {
        public int ServiceRequestId { get; set; }
        public int RecordedByUserId { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public string PaymentStatus { get; set; } = "Paid";
        public string? ReferenceNumber { get; set; }
        public string? Remarks { get; set; }
        public int? PromotionId { get; set; }
    }

    public class PaymentResponse
    {
        public int PaymentId { get; set; }
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;
        public decimal AmountDue { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public DateTime? PaymentDate { get; set; }
        public string? ReferenceNumber { get; set; }
        public string? Remarks { get; set; }
    }
}
