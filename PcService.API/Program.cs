
using Microsoft.EntityFrameworkCore;
using PCService.infrastracture.data;
using PCService.infrastracture.Tenancy;
using PCService.API.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using PCService.domain.entities;
using PCService.API;
using PCService.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Master CRM Database Connection
builder.Services.AddDbContext<MasterCrmDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("MasterCrm"),
        sqlOptions =>
        {
            sqlOptions.MigrationsAssembly("PCService.infrastracture");
        }
    )
);

// ASP.NET Core Identity
builder.Services
    .AddIdentityCore<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<MasterCrmDbContext>();

// Register Tenant Services
builder.Services.AddScoped<ITenantDatabaseResolver, TenantDatabaseResolver>();
builder.Services.AddScoped<ITenantDbContextFactory, TenantDbContextFactory>();

// Register Controllers and role-based API authorization
builder.Services.AddSingleton<EmailService>();
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDataProtection().SetApplicationName("PCService.Api");
builder.Services.AddScoped<IAuthorizationHandler, ModuleAccessHandler>();
builder.Services.AddAuthentication(AccessTokenAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(
        AccessTokenAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder(AccessTokenAuthenticationHandler.SchemeName)
        .RequireAuthenticatedUser()
        .AddRequirements(new ModuleAccessRequirement())
        .Build();
});

// OpenAPI
builder.Services.AddOpenApi();

var app = builder.Build();

// Ensure Subscriptions.CompanyId exists for per-business subscriptions, then seed initial Admin account
using (var scope = app.Services.CreateScope())
{
    var masterDb = scope.ServiceProvider.GetRequiredService<MasterCrmDbContext>();
    await masterDb.Database.ExecuteSqlRawAsync(
        @"IF COL_LENGTH('Subscriptions', 'CompanyId') IS NULL
              ALTER TABLE Subscriptions ADD CompanyId INT NULL;
          IF OBJECT_ID('TenantAuditLogs', 'U') IS NULL
              CREATE TABLE TenantAuditLogs (
                  AuditLogId INT IDENTITY(1,1) PRIMARY KEY,
                  CompanyId INT NOT NULL,
                  Action NVARCHAR(80) NOT NULL,
                  Details NVARCHAR(500) NOT NULL,
                  PerformedBy NVARCHAR(100) NOT NULL,
                  CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
              );");
}
await AdminSeeder.CreateAdminAsync(app.Services);

// HTTP Pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

// NOTE: the old /tenant/{companyId}/... minimal endpoints and /test-tenant were removed.
// They bound EF entities directly (over-posting) and did no tenant check. Use the controllers instead.

app.MapControllers();

app.Run();
