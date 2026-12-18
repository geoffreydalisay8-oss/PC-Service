
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CompaniesController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly ITenantDbContextFactory _tenantFactory;

        public CompaniesController(MasterCrmDbContext context, ITenantDbContextFactory tenantFactory)
        {
            _context = context;
            _tenantFactory = tenantFactory;
        }

        // GET: api/companies/public-list (for login tenant selector)
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [HttpGet("public-list")]
        public async Task<IActionResult> GetPublicList()
        {
            var list = await _context.Companies.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.CompanyName)
                .Select(c => new { c.CompanyId, c.CompanyName, c.CompanyCode })
                .ToListAsync();
            return Ok(list);
        }

        // GET: api/companies
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Company>>> GetCompanies()
        {
            var companies = await _context.Companies
                .AsNoTracking()
                .ToListAsync();

            return Ok(companies);
        }

        // GET: api/companies/1
        [HttpGet("{id}")]
        public async Task<ActionResult<Company>> GetCompany(int id)
        {
            var company = await _context.Companies
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.CompanyId == id);

            if (company == null)
            {
                return NotFound();
            }

            return Ok(company);
        }

        // POST: api/companies
        [HttpPost]
        public async Task<ActionResult<Company>> CreateCompany(Company company)
        {
            company.CompanyId = 0;

            _context.Companies.Add(company);

            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetCompany),
                new { id = company.CompanyId },
                company
            );
        }

        // POST: api/companies/onboard
        [HttpPost("onboard")]
        public async Task<IActionResult> OnboardBusiness(OnboardBusinessRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.CompanyName) ||
                string.IsNullOrWhiteSpace(request.AdminFullName) ||
                string.IsNullOrWhiteSpace(request.AdminUsername) ||
                string.IsNullOrWhiteSpace(request.AdminPassword))
            {
                return BadRequest("Business name, admin full name, username, and password are required.");
            }
            if (request.AdminPassword.Length < 6)
                return BadRequest("Admin password must be at least 6 characters.");

            var rawCode = string.IsNullOrWhiteSpace(request.CompanyCode)
                ? request.CompanyName
                : request.CompanyCode;
            var cleanCode = new string(rawCode.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(cleanCode)) cleanCode = "TENANT" + DateTime.UtcNow.ToString("HHmmss");
            if (cleanCode.Length > 20) cleanCode = cleanCode.Substring(0, 20);

            if (await _context.Companies.AnyAsync(c => c.CompanyCode == cleanCode))
                cleanCode = cleanCode + DateTime.UtcNow.ToString("mmss");

            var baseServer = await _context.CompanyDatabases.AsNoTracking()
                .Where(d => d.IsActive)
                .OrderBy(d => d.CompanyId)
                .Select(d => new { d.ServerName, d.CredentialKey })
                .FirstOrDefaultAsync();

            string serverName = baseServer?.ServerName ?? "WIN-38I5B31HIBI";
            string credKey = baseServer?.CredentialKey ?? "LocalIntegratedSecurity";
            string dbName = "TenantCRM_" + cleanCode;

            var company = new Company
            {
                CompanyCode = cleanCode,
                CompanyName = request.CompanyName.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _context.Companies.Add(company);
            await _context.SaveChangesAsync();

            _context.CompanyDatabases.Add(new CompanyDatabase
            {
                CompanyId = company.CompanyId,
                ServerName = serverName,
                DatabaseName = dbName,
                CredentialKey = credKey,
                IsActive = true
            });

            _context.Subscriptions.Add(new Subscription
            {
                CompanyId = company.CompanyId,
                PlanName = string.IsNullOrWhiteSpace(request.PlanName) ? "Pro Multi-Branch" : request.PlanName.Trim(),
                Price = Math.Max(0m, request.PlanPrice),
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddMonths(request.Months > 0 ? request.Months : 12),
                Status = "Active"
            });
            await _context.SaveChangesAsync();

            // Provision isolated tenant database, apply EF Core migrations, and seed roles + Admin account
            await using var tenantDb = await _tenantFactory.CreateAsync(company.CompanyId);
            await tenantDb.Database.MigrateAsync();

            string[] roles = { "SuperAdmin", "Admin", "Manager", "Technician", "Staff" };
            foreach (var r in roles)
            {
                if (!await tenantDb.Roles.AnyAsync(x => x.RoleName == r))
                    tenantDb.Roles.Add(new Role { RoleName = r });
            }
            string[] statuses = { "Pending", "In Progress", "Waiting for Parts", "Ready for Pickup", "Completed", "Cancelled" };
            foreach (var s in statuses)
            {
                if (!await tenantDb.RepairStatuses.AnyAsync(x => x.StatusName == s))
                    tenantDb.RepairStatuses.Add(new RepairStatus { StatusName = s });
            }
            if (!await tenantDb.Branches.AnyAsync())
            {
                tenantDb.Branches.Add(new Branch
                {
                    BranchName = company.CompanyName + " — Main Branch",
                    Address = "Main Location",
                    ContactNumber = "0900-000-0000",
                    IsActive = true
                });
            }
            await tenantDb.SaveChangesAsync();

            var adminRole = await tenantDb.Roles.SingleAsync(r => r.RoleName == "Admin");
            var adminUser = new User
            {
                FullName = request.AdminFullName.Trim(),
                Username = request.AdminUsername.Trim(),
                Email = string.IsNullOrWhiteSpace(request.AdminEmail) ? request.AdminUsername.Trim() + "@business.local" : request.AdminEmail.Trim(),
                RoleId = adminRole.RoleId,
                BranchId = null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            adminUser.PasswordHash = new PasswordHasher<User>().HashPassword(adminUser, request.AdminPassword);
            tenantDb.Users.Add(adminUser);
            await tenantDb.SaveChangesAsync();

            await LogTenantAuditAsync(
                company.CompanyId,
                "Onboarded",
                $"Created business '{company.CompanyName}' with plan '{(string.IsNullOrWhiteSpace(request.PlanName) ? "Pro Multi-Branch" : request.PlanName.Trim())}' and admin '{adminUser.Username}'.");

            return Ok(new
            {
                company.CompanyId,
                company.CompanyCode,
                company.CompanyName,
                DatabaseName = dbName,
                AdminUsername = adminUser.Username
            });
        }

        // GET: api/companies/admin-overview
        [HttpGet("admin-overview")]
        public async Task<IActionResult> GetAdminOverview()
        {
            var companies = await _context.Companies.AsNoTracking()
                .OrderBy(c => c.CompanyId)
                .ToListAsync();
            var subs = await _context.Subscriptions.AsNoTracking()
                .OrderByDescending(s => s.EndDate)
                .ToListAsync();

            var result = new List<TenantAdminOverviewDto>();
            foreach (var c in companies)
            {
                var sub = subs.FirstOrDefault(s => s.CompanyId == c.CompanyId)
                    ?? (c.CompanyId == 1 ? subs.FirstOrDefault(s => s.CompanyId == null) : null);

                try
                {
                    await using var tenantDb = await _tenantFactory.CreateAsync(c.CompanyId);
                    var admins = await tenantDb.Users.AsNoTracking()
                        .Include(u => u.Role)
                        .Where(u => u.Role.RoleName == "Admin")
                        .OrderBy(u => u.FullName)
                        .ToListAsync();

                    if (admins.Count == 0)
                    {
                        result.Add(BuildOverviewRow(c, sub, null));
                    }
                    else
                    {
                        foreach (var a in admins)
                            result.Add(BuildOverviewRow(c, sub, a));
                    }
                }
                catch
                {
                    result.Add(BuildOverviewRow(c, sub, null));
                }
            }

            return Ok(result);
        }

        // GET: api/companies/master-bi
        [HttpGet("master-bi")]
        public async Task<IActionResult> GetMasterBi()
        {
            var companies = await _context.Companies.AsNoTracking().ToListAsync();
            var subs = await _context.Subscriptions.AsNoTracking()
                .OrderByDescending(s => s.EndDate)
                .ToListAsync();

            int total = companies.Count;
            int active = 0;
            int suspendedOrExpired = 0;
            int expiringSoon = 0;
            decimal activeRevenue = 0m;
            int basicCount = 0;
            int proCount = 0;
            int enterpriseCount = 0;

            foreach (var c in companies)
            {
                var sub = subs.FirstOrDefault(s => s.CompanyId == c.CompanyId)
                    ?? (c.CompanyId == 1 ? subs.FirstOrDefault(s => s.CompanyId == null) : null);

                bool isSubActive = c.IsActive && sub != null
                    && string.Equals(sub.Status, "Active", StringComparison.OrdinalIgnoreCase)
                    && sub.EndDate.Date >= DateTime.Today;

                if (isSubActive)
                {
                    active++;
                    activeRevenue += sub!.Price;
                    if (sub.EndDate.Date <= DateTime.Today.AddDays(30))
                        expiringSoon++;
                }
                else
                {
                    suspendedOrExpired++;
                }

                var lower = (sub?.PlanName ?? "Basic").ToLowerInvariant();
                if (lower.Contains("enterprise") || lower.Contains("tenant c")) enterpriseCount++;
                else if (lower.Contains("pro") || lower.Contains("tenant b")) proCount++;
                else basicCount++;
            }

            return Ok(new
            {
                TotalBusinesses = total,
                ActiveBusinesses = active,
                SuspendedOrExpired = suspendedOrExpired,
                ExpiringSoonCount = expiringSoon,
                ActiveSubscriptionRevenue = activeRevenue,
                BasicCount = basicCount,
                ProCount = proCount,
                EnterpriseCount = enterpriseCount
            });
        }

        // POST: api/companies/{id}/subscription/renew
        [HttpPost("{id:int}/subscription/renew")]
        public async Task<IActionResult> RenewSubscription(int id, [FromBody] RenewSubscriptionRequest? request)
        {
            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound("Business not found.");

            int months = request != null && request.Months > 0 ? request.Months : 12;
            var sub = await _context.Subscriptions
                .Where(s => s.CompanyId == id)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync();

            if (sub == null)
            {
                var fallback = id == 1
                    ? await _context.Subscriptions.AsNoTracking().Where(s => s.CompanyId == null).OrderByDescending(s => s.EndDate).FirstOrDefaultAsync()
                    : null;
                sub = new Subscription
                {
                    CompanyId = id,
                    PlanName = fallback?.PlanName ?? "Pro Multi-Branch",
                    Price = fallback?.Price ?? 129m,
                    StartDate = DateTime.Today,
                    EndDate = DateTime.Today.AddMonths(months),
                    Status = "Active"
                };
                _context.Subscriptions.Add(sub);
            }
            else
            {
                var baseDate = sub.EndDate.Date > DateTime.Today ? sub.EndDate.Date : DateTime.Today;
                sub.EndDate = baseDate.AddMonths(months);
                sub.Status = "Active";
            }

            company.IsActive = true;
            await _context.SaveChangesAsync();
            await LogTenantAuditAsync(id, "Renewed", $"Extended '{sub.PlanName}' by {months} month(s); new expiry {sub.EndDate:MMM d, yyyy}.");
            return Ok(sub);
        }

        // PUT: api/companies/{id}/subscription/plan
        [HttpPut("{id:int}/subscription/plan")]
        public async Task<IActionResult> ChangePlan(int id, [FromBody] ChangeSubscriptionPlanRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.PlanName))
                return BadRequest("Plan name is required.");

            var company = await _context.Companies.FindAsync(id);
            if (company == null) return NotFound("Business not found.");

            int months = request.Months > 0 ? request.Months : 12;
            var sub = await _context.Subscriptions
                .Where(s => s.CompanyId == id)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync();

            if (sub == null)
            {
                sub = new Subscription
                {
                    CompanyId = id,
                    PlanName = request.PlanName.Trim(),
                    Price = Math.Max(0m, request.Price),
                    StartDate = DateTime.Today,
                    EndDate = DateTime.Today.AddMonths(months),
                    Status = "Active"
                };
                _context.Subscriptions.Add(sub);
            }
            else
            {
                sub.PlanName = request.PlanName.Trim();
                sub.Price = Math.Max(0m, request.Price);
                if (sub.EndDate.Date < DateTime.Today)
                    sub.EndDate = DateTime.Today.AddMonths(months);
                sub.Status = "Active";
            }

            company.IsActive = true;
            await _context.SaveChangesAsync();
            await LogTenantAuditAsync(id, "Changed Plan", $"Updated plan to '{sub.PlanName}' (Price: {sub.Price:0.00}), expires {sub.EndDate:MMM d, yyyy}.");
            return Ok(sub);
        }

        // PUT: api/companies/{id}/admin-users/{userId}/active
        [HttpPut("{id:int}/admin-users/{userId:int}/active")]
        public async Task<IActionResult> SetTenantAdminActive(int id, int userId, [FromBody] TenantAdminActiveRequest request)
        {
            await using var tenantDb = await _tenantFactory.CreateAsync(id);
            var user = await tenantDb.Users.FindAsync(userId);
            if (user == null) return NotFound("Admin user not found.");

            user.IsActive = request.IsActive;
            await tenantDb.SaveChangesAsync();

            var company = await _context.Companies.FindAsync(id);
            if (company != null)
            {
                company.IsActive = request.IsActive;
                await _context.SaveChangesAsync();
            }
            string act = request.IsActive ? "Reinstated" : "Suspended";
            string rsn = string.IsNullOrWhiteSpace(request.Reason) ? "No reason provided" : request.Reason.Trim();
            await LogTenantAuditAsync(id, act, $"Business & admin '{user.Username}' {act.ToLowerInvariant()}. Reason: {rsn}");
            return NoContent();
        }

        // PUT: api/companies/{id}/admin-users/{userId}/password
        [HttpPut("{id:int}/admin-users/{userId:int}/password")]
        public async Task<IActionResult> ResetTenantAdminPassword(int id, int userId, [FromBody] TenantAdminPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
                return BadRequest("Password must be at least 6 characters.");

            await using var tenantDb = await _tenantFactory.CreateAsync(id);
            var user = await tenantDb.Users.FindAsync(userId);
            if (user == null) return NotFound("Admin user not found.");

            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            await tenantDb.SaveChangesAsync();
            await LogTenantAuditAsync(id, "Password Reset", $"Reset password for admin '{user.Username}'.");
            return NoContent();
        }

        // PUT: api/companies/{id}/admin-users/{userId}
        [HttpPut("{id:int}/admin-users/{userId:int}")]
        public async Task<IActionResult> UpdateTenantAdmin(int id, int userId, [FromBody] TenantAdminUpdateRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Username))
                return BadRequest("Full name and username are required.");

            await using var tenantDb = await _tenantFactory.CreateAsync(id);
            var user = await tenantDb.Users.FindAsync(userId);
            if (user == null) return NotFound("Admin user not found.");

            user.FullName = request.FullName.Trim();
            user.Username = request.Username.Trim();
            user.Email = request.Email?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                if (request.Password.Length < 6)
                    return BadRequest("Password must be at least 6 characters.");
                user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            }
            await tenantDb.SaveChangesAsync();

            bool renamed = false;
            string? oldName = null;
            if (!string.IsNullOrWhiteSpace(request.CompanyName))
            {
                var company = await _context.Companies.FindAsync(id);
                var nextName = request.CompanyName.Trim();
                if (company != null && !string.Equals(company.CompanyName, nextName, StringComparison.Ordinal))
                {
                    oldName = company.CompanyName;
                    company.CompanyName = nextName;
                    await _context.SaveChangesAsync();
                    renamed = true;
                }
            }

            string detail = renamed
                ? $"Renamed business '{oldName}' to '{request.CompanyName!.Trim()}' and updated admin '{user.Username}'."
                : $"Updated admin account '{user.Username}' ({user.FullName}).";
            await LogTenantAuditAsync(id, renamed ? "Renamed & Edited" : "Edited Admin", detail);
            return NoContent();
        }

        private async Task LogTenantAuditAsync(int companyId, string action, string details)
        {
            try
            {
                string actor = User?.Identity?.Name ?? "SuperAdmin";
                await _context.Database.ExecuteSqlRawAsync(
                    "INSERT INTO TenantAuditLogs (CompanyId, Action, Details, PerformedBy, CreatedAt) VALUES ({0}, {1}, {2}, {3}, {4})",
                    companyId, action, details, actor, DateTime.UtcNow);
            }
            catch { }
        }

        private static TenantAdminOverviewDto BuildOverviewRow(Company c, Subscription? sub, User? admin)
        {
            string subStatus = sub == null
                ? "None"
                : (string.Equals(sub.Status, "Active", StringComparison.OrdinalIgnoreCase) && sub.EndDate.Date < DateTime.Today
                    ? "Expired"
                    : sub.Status);

            return new TenantAdminOverviewDto
            {
                CompanyId = c.CompanyId,
                CompanyCode = c.CompanyCode,
                CompanyName = c.CompanyName,
                CompanyIsActive = c.IsActive,
                UserId = admin?.UserId ?? 0,
                FullName = admin?.FullName ?? "(No admin)",
                Username = admin?.Username ?? "—",
                Email = admin?.Email ?? "—",
                RoleName = "Admin",
                IsActive = c.IsActive && (admin?.IsActive ?? true),
                SubscriptionId = sub?.SubscriptionId,
                PlanName = sub?.PlanName ?? "—",
                PlanPrice = sub?.Price ?? 0m,
                StartDate = sub?.StartDate,
                EndDate = sub?.EndDate,
                SubscriptionStatus = subStatus
            };
        }
    }

    public sealed class TenantAdminOverviewDto
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public bool CompanyIsActive { get; set; }
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string RoleName { get; set; } = "Admin";
        public bool IsActive { get; set; }
        public int? SubscriptionId { get; set; }
        public string PlanName { get; set; } = "—";
        public decimal PlanPrice { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string SubscriptionStatus { get; set; } = "None";
    }

    public sealed class RenewSubscriptionRequest { public int Months { get; set; } = 12; }
    public sealed class ChangeSubscriptionPlanRequest { public string PlanName { get; set; } = string.Empty; public decimal Price { get; set; } public int Months { get; set; } = 12; }
    public sealed class TenantAdminActiveRequest { public bool IsActive { get; set; } public string? Reason { get; set; } }
    public sealed class TenantAdminPasswordRequest { public string Password { get; set; } = string.Empty; }
    public sealed class TenantAdminUpdateRequest { public string? CompanyName { get; set; } public string FullName { get; set; } = string.Empty; public string Username { get; set; } = string.Empty; public string? Email { get; set; } public string? Password { get; set; } }

    public sealed class OnboardBusinessRequest
    {
        public string CompanyName { get; set; } = string.Empty;
        public string? CompanyCode { get; set; }
        public string? PlanName { get; set; }
        public decimal PlanPrice { get; set; } = 129m;
        public int Months { get; set; } = 12;
        public string AdminFullName { get; set; } = string.Empty;
        public string AdminUsername { get; set; } = string.Empty;
        public string? AdminEmail { get; set; }
        public string AdminPassword { get; set; } = string.Empty;
    }
}
