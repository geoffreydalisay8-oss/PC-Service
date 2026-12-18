using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PCService.domain.entities;
using PCService.infrastracture.Tenancy;
using PCService.API.Services;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/customer-loyalty")]
    public class CustomerLoyaltyController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        private readonly EmailService _emailService;
        public CustomerLoyaltyController(ITenantDbContextFactory factory, EmailService emailService)
        {
            _factory = factory;
            _emailService = emailService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var loyalty = await db.CustomerLoyalties.AsNoTracking()
                .Include(x => x.Customer)
                .OrderBy(x => x.Customer.FullName)
                .Select(x => new
                {
                    x.CustomerLoyaltyId,
                    x.CustomerId,
                    CustomerName = x.Customer.FullName,
                    x.PointsBalance,
                    x.MembershipLevel,
                    x.EnrollmentDate
                }).ToListAsync();
            return Ok(loyalty);
        }

        [HttpPost]
        public async Task<IActionResult> Enroll(int companyId, EnrollCustomerLoyaltyRequest request)
        {
            if (request.CustomerId <= 0) return BadRequest("Customer is required.");
            await using var db = await _factory.CreateAsync(companyId);
            if (!await db.Customers.AnyAsync(x => x.CustomerId == request.CustomerId)) return NotFound("Customer not found.");
            if (await db.CustomerLoyalties.AnyAsync(x => x.CustomerId == request.CustomerId)) return Conflict("Customer is already enrolled.");
            var account = new PCService.domain.entities.CustomerLoyalty
            {
                CustomerId = request.CustomerId,
                PointsBalance = 0,
                MembershipLevel = "Bronze",
                EnrollmentDate = DateTime.UtcNow
            };
            db.CustomerLoyalties.Add(account);
            await db.SaveChangesAsync();
            return Ok(new { account.CustomerLoyaltyId, account.CustomerId, account.PointsBalance, account.MembershipLevel, account.EnrollmentDate });
        }

        [HttpGet("transactions")]
        public async Task<IActionResult> GetTransactions(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var rows = await db.LoyaltyTransactions.AsNoTracking()
                .OrderByDescending(x => x.TransactionDate)
                .Select(x => new
                {
                    x.LoyaltyTransactionId,
                    x.CustomerLoyaltyId,
                    CustomerName = x.CustomerLoyalty.Customer.FullName,
                    x.Points,
                    x.TransactionType,
                    x.Description,
                    x.TransactionDate
                }).ToListAsync();
            return Ok(rows);
        }

        [HttpPost("transactions")]
        public async Task<IActionResult> CreateTransaction(int companyId, LoyaltyTransactionRequest request)
        {
            if (request.CustomerLoyaltyId <= 0 || request.Points <= 0)
                return BadRequest("Customer and positive points are required.");
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId))
                return Forbid();
            if (request.PerformedByUserId > 0 && request.PerformedByUserId != currentUserId) return Forbid();
            request.PerformedByUserId = currentUserId;
            var type = request.TransactionType?.Trim();
            if (type != "Earn" && type != "Redeem" && type != "Adjustment")
                return BadRequest("Transaction type must be Earn, Redeem, or Adjustment.");

            await using var db = await _factory.CreateAsync(companyId);
            var loyalty = await db.CustomerLoyalties.FirstOrDefaultAsync(x => x.CustomerLoyaltyId == request.CustomerLoyaltyId);
            if (loyalty == null) return NotFound("Loyalty account not found.");
            if (!await db.Users.AnyAsync(x => x.UserId == currentUserId && x.IsActive))
                return Forbid();

            int delta = type == "Earn" ? request.Points : -request.Points;
            if (type == "Adjustment") delta = request.AdjustmentDirection == "Add" ? request.Points : -request.Points;
            if (loyalty.PointsBalance + delta < 0) return Conflict("There are not enough points for this transaction.");

            loyalty.PointsBalance += delta;
            var policy = await LoadPolicyFromDbAsync(db);
            loyalty.MembershipLevel = ComputeTier(loyalty.PointsBalance, policy);

            db.LoyaltyTransactions.Add(new LoyaltyTransaction
            {
                CustomerLoyaltyId = loyalty.CustomerLoyaltyId,
                Points = delta,
                TransactionType = type == "Adjustment" ? "Adjustment " + request.AdjustmentDirection : type,
                Description = request.Description?.Trim(),
                TransactionDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            return Ok(new { loyalty.CustomerLoyaltyId, loyalty.PointsBalance, loyalty.MembershipLevel });
        }

        [HttpGet("policy")]
        public async Task<ActionResult<LoyaltyPolicyDto>> GetPolicy(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            return Ok(await LoadPolicyFromDbAsync(db));
        }

        [HttpPut("policy")]
        public async Task<ActionResult<LoyaltyPolicyDto>> SavePolicy(int companyId, LoyaltyPolicyDto request)
        {
            if (request.AmountPerPoint < 1m) return BadRequest("Spend per 1 point must be at least 1.");
            if (request.SilverThreshold < 1 || request.GoldThreshold <= request.SilverThreshold || request.PlatinumThreshold <= request.GoldThreshold)
                return BadRequest("Tier thresholds must increase: Silver < Gold < Platinum.");
            if (request.InactivityDays < 7) return BadRequest("Inactivity window must be at least 7 days.");

            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            await using var db = await _factory.CreateAsync(companyId);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
IF EXISTS (SELECT 1 FROM dbo.LoyaltySettings)
    UPDATE TOP (1) dbo.LoyaltySettings
    SET PointsPerAmount = @amt, SilverThreshold = @sil, GoldThreshold = @gold, PlatinumThreshold = @plat,
        InactivityDays = @inact, VisitMilestoneN = @mVisits, VisitMilestoneBonus = @mBonus,
        ReadyTemplate = @ready, WinBackTemplate = @winback, FollowUpTemplate = @followup,
        UpdatedBy = @uid, UpdatedAtUtc = SYSUTCDATETIME();
ELSE
    INSERT INTO dbo.LoyaltySettings (PointsPerAmount, PointsAwarded, SilverThreshold, GoldThreshold, PlatinumThreshold,
        InactivityDays, VisitMilestoneN, VisitMilestoneBonus, ReadyTemplate, WinBackTemplate, FollowUpTemplate, UpdatedBy)
    VALUES (@amt, 1, @sil, @gold, @plat, @inact, @mVisits, @mBonus, @ready, @winback, @followup, @uid);";
            AddParam(cmd, "@amt", request.AmountPerPoint);
            AddParam(cmd, "@sil", request.SilverThreshold);
            AddParam(cmd, "@gold", request.GoldThreshold);
            AddParam(cmd, "@plat", request.PlatinumThreshold);
            AddParam(cmd, "@inact", request.InactivityDays);
            AddParam(cmd, "@mVisits", Math.Max(2, request.MilestoneVisits));
            AddParam(cmd, "@mBonus", Math.Max(0, request.MilestoneBonusPoints));
            AddParam(cmd, "@ready", request.ReadyTemplate ?? "");
            AddParam(cmd, "@winback", request.WinBackTemplate ?? "");
            AddParam(cmd, "@followup", request.FollowUpTemplate ?? "");
            AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
            return Ok(await LoadPolicyFromDbAsync(db));
        }

        [HttpPost("win-back")]
        public async Task<IActionResult> SendWinBack(int companyId, WinBackRequest request)
        {
            if (request.CustomerIds == null || request.CustomerIds.Count == 0)
                return BadRequest("At least one customer is required.");

            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            await using var db = await _factory.CreateAsync(companyId);
            var policy = await LoadPolicyFromDbAsync(db);
            var tpl = string.IsNullOrWhiteSpace(request.MessageTemplate) ? policy.WinBackTemplate : request.MessageTemplate.Trim();
            var customers = await db.Customers.AsNoTracking()
                .Where(c => request.CustomerIds.Contains(c.CustomerId))
                .Select(c => new { c.CustomerId, c.FullName, c.Email })
                .ToListAsync();

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            int logged = 0;
            int sent = 0;
            foreach (var c in customers)
            {
                string msg = tpl.Replace("{Customer}", c.FullName).Replace("{name}", c.FullName);
                if (_emailService.IsConfigured && !string.IsNullOrWhiteSpace(c.Email))
                {
                    var res = await _emailService.SendEmailAsync(c.Email, "We miss you at PC Services!", msg);
                    if (res.Sent) sent++;
                }
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
INSERT INTO dbo.CustomerNotifications (CustomerId, Channel, TemplateKey, Message, Success, SentByUserId, SentAtUtc)
VALUES (@cid, 'Email', 'WinBack', @msg, 1, @uid, SYSUTCDATETIME());";
                AddParam(cmd, "@cid", c.CustomerId);
                AddParam(cmd, "@msg", msg);
                AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
                await cmd.ExecuteNonQueryAsync();
                logged++;
            }
            return Ok(new { LoggedCount = logged, SentCount = sent, SmtpConfigured = _emailService.IsConfigured });
        }

        [HttpPost("promotions/{id:int}/notify")]
        public async Task<IActionResult> NotifyPromotion(int companyId, int id, [FromBody] NotifyPromotionRequest? request = null)
        {
            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            await using var db = await _factory.CreateAsync(companyId);
            var promo = await LoadPromotionByIdAsync(db, id);
            if (promo == null) return NotFound("Promotion not found.");
            if (!string.Equals(promo.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Only Admin-approved promotions can be sent to customers.");
            if (!promo.IsActive || promo.EndDate.Date < DateTime.Today)
                return BadRequest("Only active, non-expired promotions can be sent to customers.");
            if (promo.StartDate.Date > DateTime.Today)
                return BadRequest("This approved promotion is scheduled to start on " + promo.StartDate.ToString("MMM d, yyyy") + ".");

            var customers = await db.Customers.AsNoTracking()
                .Select(c => new
                {
                    c.CustomerId,
                    c.FullName,
                    c.Email,
                    c.Address,
                    Tier = db.CustomerLoyalties.Where(l => l.CustomerId == c.CustomerId).Select(l => l.MembershipLevel).FirstOrDefault(),
                    VisitCount = db.ServiceRequests.Count(r => r.CustomerId == c.CustomerId),
                    LastVisit = db.ServiceRequests.Where(r => r.CustomerId == c.CustomerId).Max(r => (DateTime?)r.RequestDate)
                })
                .ToListAsync();

            var specificIds = request?.CustomerIds != null && request.CustomerIds.Count > 0
                ? new HashSet<int>(request.CustomerIds)
                : null;
            var target = (promo.TargetGroup ?? "All Customers").Trim();
            var cutoff = DateTime.UtcNow.AddDays(-30);
            var matched = customers.Where(c =>
            {
                if (string.IsNullOrWhiteSpace(c.Email) || !c.Email.Contains("@")) return false;
                if (specificIds != null) return specificIds.Contains(c.CustomerId);
                if (string.Equals(target, "All Customers", StringComparison.OrdinalIgnoreCase)) return true;
                if (target.IndexOf("New Customer", StringComparison.OrdinalIgnoreCase) >= 0)
                    return c.VisitCount <= 1;
                if (target.IndexOf("Returning", StringComparison.OrdinalIgnoreCase) >= 0)
                    return c.VisitCount >= 2;
                if (target.IndexOf("Win-Back", StringComparison.OrdinalIgnoreCase) >= 0)
                    return !c.LastVisit.HasValue || c.LastVisit.Value < cutoff;
                if (target.IndexOf("Home Service", StringComparison.OrdinalIgnoreCase) >= 0 || target.IndexOf("On-Site", StringComparison.OrdinalIgnoreCase) >= 0)
                    return !string.IsNullOrWhiteSpace(c.Address) && !string.Equals(c.Address.Trim(), "Online", StringComparison.OrdinalIgnoreCase);
                if (target.IndexOf("Corporate", StringComparison.OrdinalIgnoreCase) >= 0 || target.IndexOf("Business", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var combined = $"{c.FullName} {c.Email} {c.Address}";
                    return combined.IndexOf("corp", StringComparison.OrdinalIgnoreCase) >= 0
                        || combined.IndexOf("inc", StringComparison.OrdinalIgnoreCase) >= 0
                        || combined.IndexOf("ltd", StringComparison.OrdinalIgnoreCase) >= 0
                        || combined.IndexOf("company", StringComparison.OrdinalIgnoreCase) >= 0
                        || combined.IndexOf("office", StringComparison.OrdinalIgnoreCase) >= 0
                        || combined.IndexOf("business", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                return string.Equals(c.Tier, target, StringComparison.OrdinalIgnoreCase);
            }).ToList();

            string discountText = string.Equals(promo.DiscountType, "Fixed", StringComparison.OrdinalIgnoreCase)
                ? $"₱{promo.DiscountValue:0.00} off"
                : $"{promo.DiscountValue:0}% off";
            string subject = $"Special Offer: {promo.PromoName} ({discountText})";

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();

            int sentCount = 0;
            int loggedCount = 0;
            foreach (var c in matched)
            {
                string body = $"Hi {c.FullName},\r\n\r\n" +
                    $"We have a new promotion for you: {promo.PromoName} ({discountText})!\r\n" +
                    $"Valid from {promo.StartDate:MMM d, yyyy} to {promo.EndDate:MMM d, yyyy}.\r\n" +
                    (string.IsNullOrWhiteSpace(promo.Notes) ? "" : ($"\r\nDetails: {promo.Notes}\r\n")) +
                    "\r\nBook your next PC repair or home service to enjoy this offer!\r\n\r\nPC Services System";

                bool sent = false;
                if (_emailService.IsConfigured)
                {
                    var res = await _emailService.SendEmailAsync(c.Email, subject, body);
                    sent = res.Sent;
                    if (sent) sentCount++;
                }

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
INSERT INTO dbo.CustomerNotifications (CustomerId, Channel, TemplateKey, Message, Success, SentByUserId, SentAtUtc)
VALUES (@cid, 'Email', 'PromoNotify', @msg, @ok, @uid, SYSUTCDATETIME());";
                AddParam(cmd, "@cid", c.CustomerId);
                AddParam(cmd, "@msg", $"[{promo.PromoName}] Sent to {c.Email}: {discountText}");
                AddParam(cmd, "@ok", (sent || !_emailService.IsConfigured) ? 1 : 0);
                AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
                await cmd.ExecuteNonQueryAsync();
                loggedCount++;
            }

            string msgOut = _emailService.IsConfigured
                ? $"Emailed {sentCount} of {matched.Count} eligible customer(s)."
                : $"Logged promotion email for {loggedCount} eligible customer(s). Configure Smtp:Host/Username/Password in appsettings.json to deliver real emails.";

            return Ok(new
            {
                EligibleCount = matched.Count,
                SentCount = sentCount,
                LoggedCount = loggedCount,
                SmtpConfigured = _emailService.IsConfigured,
                Message = msgOut
            });
        }

        [HttpPost("notify")]
        public async Task<IActionResult> LogNotification(int companyId, LogCustomerNotificationRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest("Message is required.");

            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            await using var db = await _factory.CreateAsync(companyId);

            int customerId = request.CustomerId;
            if (customerId <= 0 && !string.IsNullOrWhiteSpace(request.RequestNumber))
            {
                var req = await db.ServiceRequests.AsNoTracking()
                    .Where(x => x.RequestNumber == request.RequestNumber)
                    .Select(x => new { x.CustomerId, x.ServiceRequestId })
                    .FirstOrDefaultAsync();
                if (req != null)
                {
                    customerId = req.CustomerId;
                    if (!request.ServiceRequestId.HasValue) request.ServiceRequestId = req.ServiceRequestId;
                }
            }

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
INSERT INTO dbo.CustomerNotifications (CustomerId, ServiceRequestId, Channel, TemplateKey, Message, Success, SentByUserId, SentAtUtc)
VALUES (@cid, @srid, @ch, @tpl, @msg, 1, @uid, SYSUTCDATETIME());";
            AddParam(cmd, "@cid", customerId);
            AddParam(cmd, "@srid", (object?)request.ServiceRequestId ?? DBNull.Value);
            AddParam(cmd, "@ch", string.IsNullOrWhiteSpace(request.Channel) ? "SMS/Email" : request.Channel.Trim());
            AddParam(cmd, "@tpl", string.IsNullOrWhiteSpace(request.TemplateKey) ? "FollowUp" : request.TemplateKey.Trim());
            AddParam(cmd, "@msg", request.Message.Trim());
            AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
            return Ok(new { Logged = true });
        }

        [HttpGet("{customerId:int}/notifications")]
        public async Task<IActionResult> GetCustomerNotifications(int companyId, int customerId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            var list = new List<object>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT NotificationId, Channel, TemplateKey, Message, Success, SentAtUtc
FROM dbo.CustomerNotifications
WHERE CustomerId = @cid
ORDER BY SentAtUtc DESC, NotificationId DESC;";
            AddParam(cmd, "@cid", customerId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new
                {
                    NotificationId = r.GetInt32(0),
                    Channel = r.IsDBNull(1) ? "Email" : r.GetString(1),
                    TemplateKey = r.IsDBNull(2) ? "Promo" : r.GetString(2),
                    Message = r.IsDBNull(3) ? string.Empty : r.GetString(3),
                    Success = !r.IsDBNull(4) && r.GetBoolean(4),
                    SentAtUtc = r.GetDateTime(5)
                });
            }
            return Ok(list);
        }

        [HttpGet("notifications")]
        public async Task<IActionResult> GetAllNotifications(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            var list = new List<object>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT n.NotificationId, n.CustomerId, c.FullName, c.Email, n.Channel, n.TemplateKey, n.Message, n.Success, n.SentAtUtc
FROM dbo.CustomerNotifications n
LEFT JOIN dbo.Customers c ON n.CustomerId = c.CustomerId
ORDER BY n.SentAtUtc DESC, n.NotificationId DESC;";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new
                {
                    NotificationId = r.GetInt32(0),
                    CustomerId = r.GetInt32(1),
                    CustomerName = r.IsDBNull(2) ? "Customer" : r.GetString(2),
                    CustomerEmail = r.IsDBNull(3) ? string.Empty : r.GetString(3),
                    Channel = r.IsDBNull(4) ? "Email" : r.GetString(4),
                    TemplateKey = r.IsDBNull(5) ? "Promo" : r.GetString(5),
                    Message = r.IsDBNull(6) ? string.Empty : r.GetString(6),
                    Success = !r.IsDBNull(7) && r.GetBoolean(7),
                    SentAtUtc = r.GetDateTime(8)
                });
            }
            return Ok(list);
        }

        public static string ComputeTier(int points, LoyaltyPolicyDto policy)
        {
            if (points >= policy.PlatinumThreshold) return "Platinum";
            if (points >= policy.GoldThreshold) return "Gold";
            if (points >= policy.SilverThreshold) return "Silver";
            return "Bronze";
        }

        public static async Task<LoyaltyPolicyDto> LoadPolicyFromDbAsync(PCService.infrastracture.data.TenantCrmDbContext db)
        {
            var policy = new LoyaltyPolicyDto();
            try
            {
                var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
SELECT TOP 1 PointsPerAmount, SilverThreshold, GoldThreshold, PlatinumThreshold,
       InactivityDays, VisitMilestoneN, VisitMilestoneBonus,
       ReadyTemplate, WinBackTemplate, FollowUpTemplate
FROM dbo.LoyaltySettings ORDER BY LoyaltySettingsId;";
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    policy.AmountPerPoint = r.IsDBNull(0) ? 100m : Math.Max(1m, r.GetDecimal(0));
                    policy.SilverThreshold = r.IsDBNull(1) ? 100 : r.GetInt32(1);
                    policy.GoldThreshold = r.IsDBNull(2) ? 500 : r.GetInt32(2);
                    policy.PlatinumThreshold = r.IsDBNull(3) ? 1500 : r.GetInt32(3);
                    policy.InactivityDays = r.IsDBNull(4) ? 90 : r.GetInt32(4);
                    policy.MilestoneVisits = r.IsDBNull(5) ? 5 : r.GetInt32(5);
                    policy.MilestoneBonusPoints = r.IsDBNull(6) ? 50 : r.GetInt32(6);
                    if (!r.IsDBNull(7)) policy.ReadyTemplate = r.GetString(7);
                    if (!r.IsDBNull(8)) policy.WinBackTemplate = r.GetString(8);
                    if (!r.IsDBNull(9)) policy.FollowUpTemplate = r.GetString(9);
                }
            }
            catch { }
            return policy;
        }

        [HttpGet("promotions")]
        public async Task<ActionResult<List<PromotionDto>>> GetPromotions(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var list = await LoadPromotionsFromDbAsync(db);
            return Ok(list);
        }

        [HttpGet("promotions/analytics")]
        public async Task<ActionResult<List<KpiChartPoint>>> GetPromotionAnalytics(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);

            if (User.IsInRole("Manager") && !User.IsInRole("Admin") &&
                int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid))
            {
                var managerBranchId = await db.Users.AsNoTracking()
                    .Where(u => u.UserId == uid)
                    .Select(u => u.BranchId)
                    .FirstOrDefaultAsync();

                var svcQ = db.RepairRequestServices.AsNoTracking().AsQueryable();
                if (managerBranchId.HasValue && managerBranchId.Value > 0)
                    svcQ = svcQ.Where(s => s.ServiceRequest.BranchId == managerBranchId.Value);

                var byService = await svcQ
                    .GroupBy(s => s.ServiceType.ServiceName)
                    .Select(g => new KpiChartPoint
                    {
                        Key = g.Key,
                        Label = g.Key,
                        Value = g.Sum(x => x.ServiceFee)
                    })
                    .OrderByDescending(x => x.Value)
                    .ToListAsync();

                return Ok(byService);
            }

            var branches = await db.Branches.AsNoTracking()
                .Where(b => b.IsActive)
                .Select(b => new { b.BranchId, b.BranchName })
                .ToListAsync();

            var salesByBranch = await db.Payments.AsNoTracking()
                .Where(p => p.PaymentStatus == "Paid" && p.ServiceRequest.BranchId.HasValue)
                .GroupBy(p => p.ServiceRequest.BranchId!.Value)
                .Select(g => new { BranchId = g.Key, Sales = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.BranchId, x => x.Sales);

            var points = branches
                .Select(b => new KpiChartPoint
                {
                    Key = b.BranchName,
                    Label = b.BranchName,
                    Value = salesByBranch.TryGetValue(b.BranchId, out var s) ? s : 0m
                })
                .OrderByDescending(x => x.Value)
                .ToList();

            return Ok(points);
        }

        [HttpPost("promotions")]
        public async Task<ActionResult<PromotionDto>> CreatePromotion(int companyId, SavePromotionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.PromoName))
                return BadRequest("Promotion name is required.");
            const string dtype = "Percent";
            if (request.DiscountValue <= 0m)
                return BadRequest("Discount value must be greater than 0.");
            if (request.DiscountValue > 90m)
                return BadRequest("Percentage discount cannot exceed 90%.");
            if (request.EndDate.Date < request.StartDate.Date)
                return BadRequest("End date cannot be earlier than start date.");

            bool isManagerRequest = User.IsInRole("Manager") && !User.IsInRole("Admin");
            if (isManagerRequest && string.IsNullOrWhiteSpace(request.Notes))
                return BadRequest("A business reason / justification is required when requesting a promotion.");

            string approvalStatus = isManagerRequest ? "Pending Approval" : "Approved";
            bool isActive = !isManagerRequest && request.IsActive && request.StartDate.Date <= DateTime.Today && request.EndDate.Date >= DateTime.Today;
            string reasonCategory = string.IsNullOrWhiteSpace(request.ReasonCategory)
                ? "Low Branch Sales"
                : request.ReasonCategory.Trim();

            int? userId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            await using var db = await _factory.CreateAsync(companyId);
            string proposedBy = User?.Identity?.Name ?? (isManagerRequest ? "Manager" : "Admin");
            if (userId.HasValue)
            {
                var fn = await db.Users.AsNoTracking().Where(u => u.UserId == userId.Value).Select(u => u.FullName).FirstOrDefaultAsync();
                if (!string.IsNullOrWhiteSpace(fn)) proposedBy = fn;
            }
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsurePromotionsTableAsync(conn, null);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
INSERT INTO dbo.Promotions (PromoName, DiscountType, DiscountValue, TargetGroup, StartDate, EndDate, IsActive, Notes, ApprovalStatus, ReasonCategory, CreatedByUserId, ProposedByName, CreatedAtUtc)
OUTPUT INSERTED.PromotionId
VALUES (@name, @dtype, @dval, @target, @start, @end, @active, @notes, @approval, @rcat, @uid, @pname, SYSUTCDATETIME());";
            AddParam(cmd, "@name", request.PromoName.Trim());
            AddParam(cmd, "@dtype", dtype);
            AddParam(cmd, "@dval", request.DiscountValue);
            AddParam(cmd, "@target", string.IsNullOrWhiteSpace(request.TargetGroup) ? "All Customers" : request.TargetGroup.Trim());
            AddParam(cmd, "@start", request.StartDate.Date);
            AddParam(cmd, "@end", request.EndDate.Date);
            AddParam(cmd, "@active", isActive);
            AddParam(cmd, "@notes", (object?)request.Notes?.Trim() ?? DBNull.Value);
            AddParam(cmd, "@approval", approvalStatus);
            AddParam(cmd, "@rcat", reasonCategory);
            AddParam(cmd, "@uid", (object?)userId ?? DBNull.Value);
            AddParam(cmd, "@pname", proposedBy);
            var newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());

            var all = await LoadPromotionsFromDbAsync(db);
            var created = all.FirstOrDefault(x => x.PromotionId == newId);
            return Ok(created ?? new PromotionDto { PromotionId = newId, PromoName = request.PromoName.Trim(), ApprovalStatus = approvalStatus, ReasonCategory = reasonCategory, ProposedByName = proposedBy });
        }

        [HttpPut("promotions/{promotionId:int}/decision")]
        public async Task<ActionResult<PromotionDto>> DecidePromotion(int companyId, int promotionId, PromotionDecisionRequest request)
        {
            if (promotionId <= 0) return BadRequest("Invalid promotion id.");
            if (!request.Approve && string.IsNullOrWhiteSpace(request.RejectionReason))
                return BadRequest("A rejection reason is required when rejecting a promotion proposal.");

            await using var db = await _factory.CreateAsync(companyId);
            var existing = await LoadPromotionByIdAsync(db, promotionId);
            if (existing == null) return NotFound("Promotion not found.");
            if (request.Approve && existing.EndDate.Date < DateTime.Today)
                return BadRequest("Cannot approve an already expired promotion.");

            int? reviewerId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null;
            string reviewerName = User?.Identity?.Name ?? "Admin";
            if (reviewerId.HasValue)
            {
                var fn = await db.Users.AsNoTracking().Where(u => u.UserId == reviewerId.Value).Select(u => u.FullName).FirstOrDefaultAsync();
                if (!string.IsNullOrWhiteSpace(fn)) reviewerName = fn;
            }

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsurePromotionsTableAsync(conn, null);

            string newStatus = request.Approve ? "Approved" : "Rejected";
            bool activateNow = request.Approve && existing.StartDate.Date <= DateTime.Today && existing.EndDate.Date >= DateTime.Today;
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE dbo.Promotions
SET ApprovalStatus = @status,
    IsActive = @active,
    ManuallyDeactivated = 0,
    RejectionReason = @rej,
    ReviewedByUserId = @ruid,
    ReviewedByName = @rname,
    ReviewedAtUtc = SYSUTCDATETIME()
WHERE PromotionId = @id;";
            AddParam(cmd, "@id", promotionId);
            AddParam(cmd, "@status", newStatus);
            AddParam(cmd, "@active", activateNow);
            AddParam(cmd, "@rej", request.Approve ? DBNull.Value : request.RejectionReason!.Trim());
            AddParam(cmd, "@ruid", (object?)reviewerId ?? DBNull.Value);
            AddParam(cmd, "@rname", reviewerName);
            await cmd.ExecuteNonQueryAsync();

            var all = await LoadPromotionsFromDbAsync(db);
            return Ok(all.FirstOrDefault(x => x.PromotionId == promotionId));
        }

        [HttpPut("promotions/{promotionId:int}")]
        public async Task<ActionResult<PromotionDto>> UpdatePromotion(int companyId, int promotionId, SavePromotionRequest request)
        {
            if (promotionId <= 0) return BadRequest("Invalid promotion id.");
            if (string.IsNullOrWhiteSpace(request.PromoName))
                return BadRequest("Promotion name is required.");
            const string dtype = "Percent";
            if (request.DiscountValue <= 0m)
                return BadRequest("Discount value must be greater than 0.");
            if (request.DiscountValue > 90m)
                return BadRequest("Percentage discount cannot exceed 90%.");
            if (request.EndDate.Date < request.StartDate.Date)
                return BadRequest("End date cannot be earlier than start date.");

            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");
            if (isManager && string.IsNullOrWhiteSpace(request.Notes))
                return BadRequest("A business reason / justification is required.");

            await using var db = await _factory.CreateAsync(companyId);
            var existing = await LoadPromotionByIdAsync(db, promotionId);
            if (existing == null) return NotFound("Promotion not found.");

            if (isManager && string.Equals(existing.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase))
                return Forbid();

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsurePromotionsTableAsync(conn, null);

            await using var cmd = conn.CreateCommand();
            if (isManager)
            {
                cmd.CommandText = @"
UPDATE dbo.Promotions
SET PromoName = @name, DiscountType = @dtype, DiscountValue = @dval,
    TargetGroup = @target, StartDate = @start, EndDate = @end,
    IsActive = 0, Notes = @notes,
    ReasonCategory = @rcat,
    ApprovalStatus = 'Pending Approval',
    RejectionReason = NULL,
    ReviewedByUserId = NULL,
    ReviewedByName = NULL,
    ReviewedAtUtc = NULL
WHERE PromotionId = @id;";
                AddParam(cmd, "@rcat", string.IsNullOrWhiteSpace(request.ReasonCategory) ? existing.ReasonCategory : request.ReasonCategory.Trim());
            }
            else
            {
                bool canBeActive = string.Equals(existing.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase)
                    && request.IsActive
                    && request.EndDate.Date >= DateTime.Today
                    && request.StartDate.Date <= DateTime.Today;
                bool manuallyOff = string.Equals(existing.ApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase) && !request.IsActive;
                cmd.CommandText = @"
UPDATE dbo.Promotions
SET PromoName = @name, DiscountType = @dtype, DiscountValue = @dval,
    TargetGroup = @target, StartDate = @start, EndDate = @end,
    IsActive = @active, ManuallyDeactivated = @manOff, Notes = @notes
WHERE PromotionId = @id;";
                AddParam(cmd, "@active", canBeActive);
                AddParam(cmd, "@manOff", manuallyOff);
            }
            AddParam(cmd, "@id", promotionId);
            AddParam(cmd, "@name", request.PromoName.Trim());
            AddParam(cmd, "@dtype", dtype);
            AddParam(cmd, "@dval", request.DiscountValue);
            AddParam(cmd, "@target", string.IsNullOrWhiteSpace(request.TargetGroup) ? "All Customers" : request.TargetGroup.Trim());
            AddParam(cmd, "@start", request.StartDate.Date);
            AddParam(cmd, "@end", request.EndDate.Date);
            AddParam(cmd, "@notes", (object?)request.Notes?.Trim() ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();

            var all = await LoadPromotionsFromDbAsync(db);
            return Ok(all.FirstOrDefault(x => x.PromotionId == promotionId));
        }

        [HttpDelete("promotions/{promotionId:int}")]
        public async Task<IActionResult> DeletePromotion(int companyId, int promotionId)
        {
            if (promotionId <= 0) return BadRequest("Invalid promotion id.");
            bool isManager = User.IsInRole("Manager") && !User.IsInRole("Admin");

            await using var db = await _factory.CreateAsync(companyId);
            var existing = await LoadPromotionByIdAsync(db, promotionId);
            if (existing == null) return NotFound("Promotion not found.");

            if (isManager && !string.Equals(existing.ApprovalStatus, "Pending Approval", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, "Managers can only withdraw proposals that are still Pending Approval.");

            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await EnsurePromotionsTableAsync(conn, null);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM dbo.Promotions WHERE PromotionId = @id;";
            AddParam(cmd, "@id", promotionId);
            await cmd.ExecuteNonQueryAsync();
            return NoContent();
        }

        public static async Task EnsurePromotionsTableAsync(System.Data.Common.DbConnection conn, System.Data.Common.DbTransaction? tx)
        {
            await using (var schemaCmd = conn.CreateCommand())
            {
                schemaCmd.Transaction = tx;
                schemaCmd.CommandText = @"
IF OBJECT_ID('dbo.Promotions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Promotions (
        PromotionId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        PromoName NVARCHAR(120) NOT NULL,
        DiscountType NVARCHAR(20) NOT NULL DEFAULT('Percent'),
        DiscountValue DECIMAL(18,2) NOT NULL,
        TargetGroup NVARCHAR(60) NOT NULL DEFAULT('All Customers'),
        StartDate DATE NOT NULL,
        EndDate DATE NOT NULL,
        IsActive BIT NOT NULL DEFAULT(1),
        Notes NVARCHAR(300) NULL,
        ApprovalStatus NVARCHAR(30) NOT NULL DEFAULT('Approved'),
        ReasonCategory NVARCHAR(80) NULL,
        RejectionReason NVARCHAR(400) NULL,
        ProposedByName NVARCHAR(120) NULL,
        ReviewedByUserId INT NULL,
        ReviewedByName NVARCHAR(120) NULL,
        ReviewedAtUtc DATETIME2 NULL,
        ManuallyDeactivated BIT NOT NULL DEFAULT(0),
        CreatedByUserId INT NULL,
        CreatedAtUtc DATETIME2 NOT NULL DEFAULT(SYSUTCDATETIME())
    );
    INSERT INTO dbo.Promotions (PromoName, DiscountType, DiscountValue, TargetGroup, StartDate, EndDate, IsActive, Notes)
    VALUES
        ('Win-Back 10% Off', 'Percent', 10, 'Win-Back (Inactive)', CAST(GETDATE() AS DATE), DATEADD(MONTH, 6, CAST(GETDATE() AS DATE)), 1, 'For inactive customers returning for a check-up or repair.'),
        ('New Customer Welcome 10% Off', 'Percent', 10, 'New Customers', CAST(GETDATE() AS DATE), DATEADD(YEAR, 1, CAST(GETDATE() AS DATE)), 1, 'Welcome discount for first-time customers booking a PC repair or tune-up.'),
        ('Returning Customer Loyalty 10% Off', 'Percent', 10, 'Returning Customers', CAST(GETDATE() AS DATE), DATEADD(YEAR, 1, CAST(GETDATE() AS DATE)), 1, 'Thank-you discount for repeat customers booking another service.'),
        ('Seasonal PC Tune-Up 15% Off', 'Percent', 15, 'All Customers', CAST(GETDATE() AS DATE), DATEADD(MONTH, 3, CAST(GETDATE() AS DATE)), 1, 'Seasonal percentage discount on eligible PC tune-up and repair services.');
END;
IF COL_LENGTH('dbo.Promotions', 'ApprovalStatus') IS NULL
    ALTER TABLE dbo.Promotions ADD ApprovalStatus NVARCHAR(30) NOT NULL DEFAULT('Approved');
IF COL_LENGTH('dbo.Promotions', 'ReasonCategory') IS NULL
    ALTER TABLE dbo.Promotions ADD ReasonCategory NVARCHAR(80) NULL;
IF COL_LENGTH('dbo.Promotions', 'RejectionReason') IS NULL
    ALTER TABLE dbo.Promotions ADD RejectionReason NVARCHAR(400) NULL;
IF COL_LENGTH('dbo.Promotions', 'ProposedByName') IS NULL
    ALTER TABLE dbo.Promotions ADD ProposedByName NVARCHAR(120) NULL;
IF COL_LENGTH('dbo.Promotions', 'ReviewedByUserId') IS NULL
    ALTER TABLE dbo.Promotions ADD ReviewedByUserId INT NULL;
IF COL_LENGTH('dbo.Promotions', 'ReviewedByName') IS NULL
    ALTER TABLE dbo.Promotions ADD ReviewedByName NVARCHAR(120) NULL;
IF COL_LENGTH('dbo.Promotions', 'ReviewedAtUtc') IS NULL
    ALTER TABLE dbo.Promotions ADD ReviewedAtUtc DATETIME2 NULL;
IF COL_LENGTH('dbo.Promotions', 'ManuallyDeactivated') IS NULL
    ALTER TABLE dbo.Promotions ADD ManuallyDeactivated BIT NOT NULL DEFAULT(0);
IF COL_LENGTH('dbo.Promotions', 'CreatedByUserId') IS NULL
    ALTER TABLE dbo.Promotions ADD CreatedByUserId INT NULL;
IF COL_LENGTH('dbo.Promotions', 'CreatedAtUtc') IS NULL
    ALTER TABLE dbo.Promotions ADD CreatedAtUtc DATETIME2 NOT NULL DEFAULT(SYSUTCDATETIME());";
                await schemaCmd.ExecuteNonQueryAsync();
            }

            // Separate SQL batch so SQL Server compiles UPDATE statements after ALTER TABLE columns exist.
            await using (var syncCmd = conn.CreateCommand())
            {
                syncCmd.Transaction = tx;
                syncCmd.CommandText = @"
UPDATE dbo.Promotions
SET IsActive = 0
WHERE IsActive = 1 AND EndDate < CAST(GETDATE() AS DATE);

UPDATE dbo.Promotions
SET IsActive = 0
WHERE IsActive = 1 AND ApprovalStatus <> 'Approved';

UPDATE dbo.Promotions
SET IsActive = 1
WHERE ApprovalStatus = 'Approved'
  AND IsActive = 0
  AND ManuallyDeactivated = 0
  AND StartDate <= CAST(GETDATE() AS DATE)
  AND EndDate >= CAST(GETDATE() AS DATE);";
                    await syncCmd.ExecuteNonQueryAsync();
            }
        }

        public static async Task<List<PromotionDto>> LoadPromotionsFromDbAsync(PCService.infrastracture.data.TenantCrmDbContext db)
        {
            var list = new List<PromotionDto>();
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            var tx = db.Database.CurrentTransaction?.GetDbTransaction();
            await EnsurePromotionsTableAsync(conn, tx);

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
SELECT PromotionId, PromoName, DiscountType, DiscountValue, TargetGroup, StartDate, EndDate, IsActive, Notes,
       ApprovalStatus, ReasonCategory, RejectionReason, ProposedByName, ReviewedByName, ReviewedAtUtc, CreatedAtUtc
FROM dbo.Promotions
ORDER BY CASE WHEN ApprovalStatus = 'Pending Approval' THEN 0 ELSE 1 END, IsActive DESC, EndDate DESC, PromotionId DESC;";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new PromotionDto
                {
                    PromotionId = r.GetInt32(0),
                    PromoName = r.GetString(1),
                    DiscountType = r.GetString(2),
                    DiscountValue = r.GetDecimal(3),
                    TargetGroup = r.GetString(4),
                    StartDate = r.GetDateTime(5),
                    EndDate = r.GetDateTime(6),
                    IsActive = r.GetBoolean(7),
                    Notes = r.IsDBNull(8) ? string.Empty : r.GetString(8),
                    ApprovalStatus = r.IsDBNull(9) ? "Approved" : r.GetString(9),
                    ReasonCategory = r.IsDBNull(10) ? string.Empty : r.GetString(10),
                    RejectionReason = r.IsDBNull(11) ? string.Empty : r.GetString(11),
                    ProposedByName = r.IsDBNull(12) ? string.Empty : r.GetString(12),
                    ReviewedByName = r.IsDBNull(13) ? string.Empty : r.GetString(13),
                    ReviewedAtUtc = r.IsDBNull(14) ? (DateTime?)null : r.GetDateTime(14),
                    CreatedAtUtc = r.IsDBNull(15) ? (DateTime?)null : r.GetDateTime(15)
                });
            }
            return list;
        }

        public static async Task<PromotionDto?> LoadPromotionByIdAsync(PCService.infrastracture.data.TenantCrmDbContext db, int promotionId)
        {
            var all = await LoadPromotionsFromDbAsync(db);
            return all.FirstOrDefault(x => x.PromotionId == promotionId);
        }

        private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
    }

    public sealed class LoyaltyPolicyDto
    {
        public decimal AmountPerPoint { get; set; } = 100m;
        public int SilverThreshold { get; set; } = 100;
        public int GoldThreshold { get; set; } = 500;
        public int PlatinumThreshold { get; set; } = 1500;
        public int InactivityDays { get; set; } = 90;
        public int MilestoneVisits { get; set; } = 5;
        public int MilestoneBonusPoints { get; set; } = 50;
        public string ReadyTemplate { get; set; } = "Hi {Customer}, your device for {RequestNo} is Ready for Pickup!";
        public string WinBackTemplate { get; set; } = "Hi {Customer}, we miss you! Bring in your PC for a check-up and enjoy bonus loyalty points.";
        public string FollowUpTemplate { get; set; } = "Hi {Customer}, just checking in — is your device working smoothly after your recent repair?";
    }

    public sealed class NotifyPromotionRequest
    {
        public List<int>? CustomerIds { get; set; }
    }

    public sealed class WinBackRequest
    {
        public List<int> CustomerIds { get; set; } = new();
        public string? MessageTemplate { get; set; }
    }

    public sealed class LogCustomerNotificationRequest
    {
        public int CustomerId { get; set; }
        public int? ServiceRequestId { get; set; }
        public string? RequestNumber { get; set; }
        public string? Channel { get; set; }
        public string? TemplateKey { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public sealed class EnrollCustomerLoyaltyRequest
    {
        public int CustomerId { get; set; }
    }

    public sealed class LoyaltyTransactionRequest
    {
        public int CustomerLoyaltyId { get; set; }
        public int PerformedByUserId { get; set; }
        public int Points { get; set; }
        public string TransactionType { get; set; } = string.Empty;
        public string AdjustmentDirection { get; set; } = "Add";
        public string? Description { get; set; }
    }

    public sealed class PromotionDto
    {
        public int PromotionId { get; set; }
        public string PromoName { get; set; } = string.Empty;
        public string DiscountType { get; set; } = "Percent";
        public decimal DiscountValue { get; set; }
        public string TargetGroup { get; set; } = "All Customers";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = string.Empty;
        public string ApprovalStatus { get; set; } = "Approved";
        public string ReasonCategory { get; set; } = string.Empty;
        public string RejectionReason { get; set; } = string.Empty;
        public string ProposedByName { get; set; } = string.Empty;
        public string ReviewedByName { get; set; } = string.Empty;
        public DateTime? ReviewedAtUtc { get; set; }
        public DateTime? CreatedAtUtc { get; set; }
    }

    public sealed class SavePromotionRequest
    {
        public string PromoName { get; set; } = string.Empty;
        public string DiscountType { get; set; } = "Percent";
        public decimal DiscountValue { get; set; }
        public string TargetGroup { get; set; } = "All Customers";
        public DateTime StartDate { get; set; } = DateTime.Today;
        public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(1);
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }
        public string? ReasonCategory { get; set; }
    }

    public sealed class PromotionDecisionRequest
    {
        public bool Approve { get; set; }
        public string? RejectionReason { get; set; }
    }
}
