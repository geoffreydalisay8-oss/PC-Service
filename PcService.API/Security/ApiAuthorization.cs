using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PCService.infrastracture.Tenancy;

namespace PCService.API.Security;

public sealed class AccessTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Bearer";
    private readonly ITenantDbContextFactory _factory;
    private readonly IDataProtector _protector;

    public AccessTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ITenantDbContextFactory factory,
        IDataProtectionProvider protectionProvider)
        : base(options, logger, encoder)
    {
        _factory = factory;
        _protector = protectionProvider.CreateProtector("PCService.Api.AccessToken.v1");
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? authorization = Request.Headers.Authorization;
        if (string.IsNullOrWhiteSpace(authorization))
            return AuthenticateResult.NoResult();

        const string prefix = "Bearer ";
        if (!authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.Fail("A bearer access token is required.");

        AccessTokenPayload? payload;
        try
        {
            var protectedPayload = authorization.Substring(prefix.Length).Trim();
            payload = JsonSerializer.Deserialize<AccessTokenPayload>(_protector.Unprotect(protectedPayload));
        }
        catch (CryptographicException)
        {
            return AuthenticateResult.Fail("The access token is invalid.");
        }
        catch (JsonException)
        {
            return AuthenticateResult.Fail("The access token is invalid.");
        }

        if (payload == null || payload.UserId <= 0 || payload.CompanyId <= 0 ||
            payload.ExpiresAtUnixSeconds <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            return AuthenticateResult.Fail("The access token has expired or is invalid.");

        await using var db = await _factory.CreateAsync(payload.CompanyId);
        var user = await db.Users.AsNoTracking().Include(x => x.Role)
            .FirstOrDefaultAsync(x => x.UserId == payload.UserId && x.IsActive);
        if (user == null)
            return AuthenticateResult.Fail("The account is inactive or no longer exists.");

        var role = NormalizeRole(user.Role.RoleName);
        if (role == null)
            return AuthenticateResult.Fail("The account role is not supported.");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, role),
            new Claim("company_id", payload.CompanyId.ToString())
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }


    internal static string? NormalizeRole(string roleName)
    {
        var normalized = new string((roleName ?? string.Empty)
            .Where(char.IsLetterOrDigit).ToArray());
        if (normalized.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase)) return "SuperAdmin";
        if (normalized.Equals("Admin", StringComparison.OrdinalIgnoreCase)) return "Admin";
        if (normalized.Equals("Manager", StringComparison.OrdinalIgnoreCase)) return "Manager";
        if (normalized.Equals("Technician", StringComparison.OrdinalIgnoreCase)) return "Technician";
        if (normalized.Equals("Staff", StringComparison.OrdinalIgnoreCase)) return "Staff";
        return null;
    }
}

public sealed class AccessTokenPayload
{
    public int UserId { get; set; }
    public int CompanyId { get; set; }
    public long ExpiresAtUnixSeconds { get; set; }
}

public sealed class ModuleAccessRequirement : IAuthorizationRequirement
{
}

public sealed class ModuleAccessHandler : AuthorizationHandler<ModuleAccessRequirement>
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ModuleAccessHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ModuleAccessRequirement requirement)
    {
        var httpContext = context.Resource as HttpContext ?? _httpContextAccessor.HttpContext;
        var descriptor = httpContext?.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (httpContext == null || descriptor == null)
            return Task.CompletedTask;

        var companyValue = httpContext.Request.RouteValues["companyId"]?.ToString();
        if (companyValue != null &&
            (!int.TryParse(companyValue, out var routeCompanyId) ||
             !int.TryParse(context.User.FindFirstValue("company_id"), out var tokenCompanyId) ||
             routeCompanyId != tokenCompanyId))
            return Task.CompletedTask;

        var role = context.User.FindFirstValue(ClaimTypes.Role);
        if (role != null && IsAllowed(descriptor.ControllerName, descriptor.ActionName, role, httpContext))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }

    private static bool IsAllowed(string controller, string action, string role, HttpContext httpContext)
    {
        bool Is(string expected) => role.Equals(expected, StringComparison.OrdinalIgnoreCase);
        bool IsAny(params string[] roles) => roles.Any(Is);

        switch (controller)
        {
            case "Subscriptions":
                return Is("SuperAdmin") || (Is("Admin") && action == "GetAll");
            case "TermsAndConditions":
                return Is("SuperAdmin") || action == "GetAll";
            case "Companies":
            case "CompanyDatabases":
            case "Devices":
            case "TenantStatus":
            case "AuditLogs":
                return Is("SuperAdmin");
            case "RetentionActions":
                return IsAny("Admin", "Manager");
            case "Users":
                return IsAny("SuperAdmin", "Admin", "Manager") &&
                    action is "GetAll" or "GetRoles" or "Create" or "Update" or "SetActive" or "ResetPassword";
            case "ManageAdminAccounts":
                return Is("SuperAdmin");
            case "ManageManagerAccounts":
                return Is("Admin");
            case "ManageAccountStaffTechnician":
                return Is("Manager");
            case "ViewDashboard":
                return IsAny("Admin", "Manager", "Technician");
            case "ViewServiceHistory":
                return IsAny("Admin", "Manager", "Technician");
            case "ViewTools":
                return IsAny("Manager", "Technician");
            case "Branches":
                return Is("Admin") || (IsAny("Manager", "Staff") && action == "GetAll");
            case "ServiceTypes":
                return Is("Manager") || (Is("Staff") && action == "GetAll");
            case "CustomerLoyalty":
                if (action is "SavePolicy" or "DecidePromotion") return Is("Admin");
                if (action is "CreatePromotion" or "UpdatePromotion" or "DeletePromotion" or "NotifyPromotion") return IsAny("Admin", "Manager");
                if (action is "GetPolicy" or "GetPromotions" or "GetPromotionAnalytics" or "GetCustomerNotifications" or "GetAllNotifications") return IsAny("Admin", "Manager", "Staff");
                if (action == "SendWinBack") return Is("Manager");
                if (action == "LogNotification") return IsAny("Staff", "Manager");
                return Is("Manager")
                    || (Is("Admin") && action is "GetAll" or "GetTransactions")
                    || (Is("Staff") && action == "GetAll");
            case "InventoryItems":
                return Is("Manager")
                    || (Is("Admin") && action == "GetAll")
                    || (Is("Technician") && action is "GetAll" or "GetEquipmentLoans" or "GetTransactions" or "CreateTransaction");
            case "Inquiries":
            case "FeedbackComplaints":
                return Is("Staff");
            case "Payments":
                return Is("Staff")
                    || (Is("Manager") && action is "GetAll" or "GetRequests")
                    || (Is("Admin") && action == "GetAll");
            case "ServiceRequests":
                if (action is "GetAll" or "GetById" or "GetOperators")
                    return IsAny("Admin", "Staff", "Manager", "Technician");
                if (action == "Create")
                    return IsAny("Staff", "Manager");
                if (action == "Update")
                    return Is("Staff");
                if (action == "UpdateStatus")
                    return IsAny("Staff", "Manager", "Technician");
                if (action == "AddWorkHistory")
                    return Is("Technician");
                return false;
            case "TechnicianAssignments":
                if (action == "GetAll")
                {
                    if (IsAny("Admin", "Manager", "Staff")) return true;
                    if (!Is("Technician")) return false;
                    var requestedId = httpContext.Request.Query["technicianId"].FirstOrDefault();
                    return string.IsNullOrEmpty(requestedId) ||
                        requestedId == contextUserId(httpContext).ToString();
                }
                if (action == "GetTechnicians") return IsAny("Staff", "Manager", "Technician");
                if (action == "Assign") return IsAny("Staff", "Manager");
                return false;
            case "Reports":
                if (action is "GetSales" or "GetKpiDrilldown" or "GetAdminRevenueCharts") return IsAny("Admin", "Manager");
                if (action == "GetServiceSummary") return IsAny("Admin", "Manager", "Technician");
                return false;
            case "Customers":
                if (action is "GetAll" or "GetDevices") return IsAny("Admin", "Staff", "Manager");
                if (action == "GetById") return IsAny("Admin", "Staff", "Manager", "Technician");
                if (action == "Create") return Is("Staff");
                if (action == "Update") return IsAny("Staff", "Manager");
                return false;
            default:
                return false;
        }
    }

    private static int contextUserId(HttpContext httpContext)
    {
        return int.TryParse(httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId
            : 0;
    }
}
