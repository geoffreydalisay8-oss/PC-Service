using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.infrastracture.data;
using PCService.infrastracture.Tenancy;
using PCService.API.Security;

namespace PCService.API.Controllers
{
    [ApiController]
    [Route("api/companies/{companyId:int}/users")]
    public class UsersController : ControllerBase
    {
        private readonly ITenantDbContextFactory _factory;
        private readonly MasterCrmDbContext _masterDb;
        private readonly IDataProtector _tokenProtector;
        public UsersController(ITenantDbContextFactory factory, MasterCrmDbContext masterDb, IDataProtectionProvider protectionProvider)
        {
            _factory = factory;
            _masterDb = masterDb;
            _tokenProtector = protectionProvider.CreateProtector("PCService.Api.AccessToken.v1");
        }

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(int companyId, UserLoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
                return BadRequest("Username and password are required.");

            var username = request.Username.Trim().ToLower();
            var hasher = new PasswordHasher<User>();
            User? user = null;
            int resolvedCompanyId = companyId;

            try
            {
                await using var db = await _factory.CreateAsync(companyId);
                var candidate = await db.Users.Include(x => x.Role)
                    .FirstOrDefaultAsync(x => x.Username.ToLower() == username && x.IsActive);
                if (candidate != null && hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, request.Password) != PasswordVerificationResult.Failed)
                    user = candidate;
            }
            catch { }

            if (user == null)
            {
                var otherCompanies = await _masterDb.Companies.AsNoTracking()
                    .Where(c => c.IsActive && c.CompanyId != companyId)
                    .OrderBy(c => c.CompanyId)
                    .Select(c => c.CompanyId)
                    .ToListAsync();

                foreach (var cid in otherCompanies)
                {
                    try
                    {
                        await using var otherDb = await _factory.CreateAsync(cid);
                        var candidate = await otherDb.Users.Include(x => x.Role)
                            .FirstOrDefaultAsync(x => x.Username.ToLower() == username && x.IsActive);
                        if (candidate != null && hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, request.Password) != PasswordVerificationResult.Failed)
                        {
                            user = candidate;
                            resolvedCompanyId = cid;
                            break;
                        }
                    }
                    catch { }
                }
            }

            if (user == null)
                return Unauthorized("Invalid username or password.");

            companyId = resolvedCompanyId;

            string planName = "Master";
            string planTier = "Master";
            if (!string.Equals(user.Role.RoleName, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                var company = await _masterDb.Companies.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.CompanyId == companyId);
                if (company == null || !company.IsActive)
                    return StatusCode(403, "This business account is inactive. Please contact Super Admin.");

                var companySub = await _masterDb.Subscriptions.AsNoTracking()
                    .Where(s => s.CompanyId == companyId && s.Status == "Active" && s.EndDate >= DateTime.Today)
                    .OrderByDescending(s => s.EndDate)
                    .FirstOrDefaultAsync();
                bool hasCompanySub = companySub != null || await _masterDb.Subscriptions.AsNoTracking().AnyAsync(s => s.CompanyId == companyId);
                var activeSub = companySub ?? (!hasCompanySub
                    ? await _masterDb.Subscriptions.AsNoTracking()
                        .Where(s => s.CompanyId == null && s.Status == "Active" && s.EndDate >= DateTime.Today)
                        .OrderByDescending(s => s.EndDate)
                        .FirstOrDefaultAsync()
                    : null);
                if (activeSub == null)
                    return StatusCode(403, "Company subscription has expired or is inactive. Please contact Super Admin.");

                planName = activeSub.PlanName ?? "Basic";
                var lower = planName.ToLowerInvariant();
                planTier = (lower.Contains("enterprise") || lower.Contains("tenant c")) ? "Enterprise"
                    : ((lower.Contains("pro") || lower.Contains("tenant b")) ? "Pro" : "Basic");
            }

            var token = _tokenProtector.Protect(System.Text.Json.JsonSerializer.Serialize(new AccessTokenPayload
            {
                UserId = user.UserId,
                CompanyId = companyId,
                ExpiresAtUnixSeconds = DateTimeOffset.UtcNow.AddHours(8).ToUnixTimeSeconds()
            }));
            return Ok(new UserLoginResponse
            {
                UserId = user.UserId,
                CompanyId = companyId,
                Username = user.Username,
                RoleName = user.Role.RoleName,
                AccessToken = token,
                PlanName = planName,
                PlanTier = planTier
            });
        }

        [AllowAnonymous]
        [HttpPost("forgot-password")]
        public IActionResult ForgotPassword(int companyId, ForgotPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Identifier))
                return BadRequest("Enter your username or email address.");

            return Ok(new
            {
                Message = "Password reset request recorded. Please contact your Manager (for Staff/Technician), Admin (for Manager), or Super admin (for Admin) to reset your password."
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var managedRoleNames = GetManagedRoleNames(User.FindFirstValue(ClaimTypes.Role));
            if (managedRoleNames.Count == 0) return Forbid();
            var users = await db.Users.AsNoTracking().Include(x => x.Role).Include(x => x.Branch)
                .Where(x => managedRoleNames.Contains(x.Role.RoleName))
                .OrderBy(x => x.FullName)
                .Select(x => new
                {
                    x.UserId,
                    x.FullName,
                    x.Username,
                    x.Email,
                    x.RoleId,
                    x.BranchId,
                    RoleName = x.Role.RoleName,
                    BranchName = x.Branch != null ? x.Branch.BranchName : "",
                    x.IsActive
                }).ToListAsync();
            return Ok(users);
        }

        [HttpGet("roles")]
        public async Task<IActionResult> GetRoles(int companyId)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var managedRoleNames = GetManagedRoleNames(User.FindFirstValue(ClaimTypes.Role));
            if (managedRoleNames.Count == 0) return Forbid();
            return Ok(await db.Roles.AsNoTracking().OrderBy(x => x.RoleName)
                .Where(x => managedRoleNames.Contains(x.RoleName))
                .Select(x => new { x.RoleId, x.RoleName }).ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Create(int companyId, CreateUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Username))
                return BadRequest("Full name and username are required.");
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
                return BadRequest("Password must be at least 8 characters.");
            if (!string.IsNullOrWhiteSpace(request.Email) &&
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email.Trim()))
                return BadRequest("Enter a valid email address.");
            await using var db = await _factory.CreateAsync(companyId);
            var username = request.Username.Trim();
            if (await db.Users.AnyAsync(x => x.Username.ToLower() == username.ToLower()))
                return Conflict("That username is already in use.");
            var requestedRole = await db.Roles.FirstOrDefaultAsync(x => x.RoleId == request.RoleId);
            if (requestedRole == null) return BadRequest("Role not found.");
            if (!CanManageRole(User.FindFirstValue(ClaimTypes.Role), requestedRole.RoleName)) return Forbid();
            if (request.BranchId.HasValue && !await db.Branches.AnyAsync(x => x.BranchId == request.BranchId.Value))
                return BadRequest("Branch not found.");

            var user = new User
            {
                FullName = request.FullName.Trim(),
                Username = username,
                Email = request.Email?.Trim() ?? "",
                RoleId = request.RoleId,
                BranchId = request.BranchId,
                IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return Ok(new { user.UserId });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int companyId, int id, UpdateUserRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.FullName)) return BadRequest("Full name is required.");
            if (!string.IsNullOrWhiteSpace(request.Email) &&
                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(request.Email.Trim()))
                return BadRequest("Enter a valid email address.");

            await using var db = await _factory.CreateAsync(companyId);
            var user = await db.Users.Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == id);
            if (user == null) return NotFound("User not found.");
            if (!CanManageRole(User.FindFirstValue(ClaimTypes.Role), user.Role.RoleName)) return Forbid();

            var targetRole = await db.Roles.FirstOrDefaultAsync(x => x.RoleId == request.RoleId);
            if (targetRole == null) return BadRequest("Role not found.");
            if (!CanManageRole(User.FindFirstValue(ClaimTypes.Role), targetRole.RoleName)) return Forbid();
            if (request.BranchId.HasValue && !await db.Branches.AnyAsync(x => x.BranchId == request.BranchId.Value))
                return BadRequest("Branch not found.");

            user.FullName = request.FullName.Trim();
            if (!string.IsNullOrWhiteSpace(request.Username))
            {
                var nextUsername = request.Username.Trim();
                if (await db.Users.AnyAsync(x => x.UserId != id && x.Username.ToLower() == nextUsername.ToLower()))
                    return Conflict("That username is already in use.");
                user.Username = nextUsername;
            }
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                if (request.Password.Length < 8)
                    return BadRequest("Password must be at least 8 characters.");
                user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            }
            user.Email = request.Email?.Trim() ?? string.Empty;
            user.RoleId = request.RoleId;
            user.BranchId = request.BranchId;
            await db.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("{id:int}/password")]
        public async Task<IActionResult> ResetPassword(int companyId, int id, ResetUserPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
                return BadRequest("Password must be at least 8 characters.");

            await using var db = await _factory.CreateAsync(companyId);
            var user = await db.Users.Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == id);
            if (user == null) return NotFound("User not found.");
            if (!CanManageRole(User.FindFirstValue(ClaimTypes.Role), user.Role.RoleName)) return Forbid();

            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            await db.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("{id:int}/active")]
        public async Task<IActionResult> SetActive(int companyId, int id, SetUserActiveRequest request)
        {
            await using var db = await _factory.CreateAsync(companyId);
            var user = await db.Users.Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == id);
            if (user == null) return NotFound("User not found.");
            if (!CanManageRole(User.FindFirstValue(ClaimTypes.Role), user.Role.RoleName)) return Forbid();
            user.IsActive = request.IsActive;
            await db.SaveChangesAsync();
            return NoContent();
        }

        private static List<string> GetManagedRoleNames(string? currentRole)
        {
            return NormalizeRole(currentRole) switch
            {
                "SuperAdmin" => new List<string> { "Admin", "ADMIN" },
                "Admin" => new List<string> { "Manager", "MANAGER" },
                "Manager" => new List<string> { "Staff", "STAFF", "Technician", "TECHNICIAN" },
                _ => new List<string>()
            };
        }

        private static bool CanManageRole(string? currentRole, string targetRole)
        {
            var normalizedTarget = NormalizeRole(targetRole);
            return normalizedTarget != null && GetManagedRoleNames(currentRole)
                .Any(name => NormalizeRole(name) == normalizedTarget);
        }

        private static string? NormalizeRole(string? roleName)
        {
            return AccessTokenAuthenticationHandler.NormalizeRole(roleName ?? string.Empty);
        }
    }

    public sealed class ForgotPasswordRequest
    {
        public string Identifier { get; set; } = string.Empty;
    }

    public sealed class UserLoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public sealed class UserLoginResponse
    {
        public int UserId { get; set; }
        public int CompanyId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public string PlanTier { get; set; } = "Enterprise";
    }

    public class SetUserActiveRequest
    {
        public bool IsActive { get; set; }
        public string? Reason { get; set; }
    }

    public sealed class UpdateUserRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? Email { get; set; }
        public int RoleId { get; set; }
        public int? BranchId { get; set; }
    }

    public sealed class ResetUserPasswordRequest
    {
        public string Password { get; set; } = string.Empty;
    }

    public class CreateUserRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Email { get; set; }
        public int RoleId { get; set; }
        public int? BranchId { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
