
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PCService.infrastracture.data;

namespace PCService.infrastracture.Tenancy
{
    public class TenantDbContextFactory : ITenantDbContextFactory
    {
        private readonly ITenantDatabaseResolver _resolver;
        private readonly IConfiguration _configuration;

        public TenantDbContextFactory(
            ITenantDatabaseResolver resolver,
            IConfiguration configuration)
        {
            _resolver = resolver;
            _configuration = configuration;
        }

        public async Task<TenantCrmDbContext> CreateAsync(int companyId)
        {
            var database = await _resolver.GetDatabaseAsync(companyId);

            if (database == null)
            {
                throw new InvalidOperationException(
                    $"No active database found for Company ID {companyId}.");
            }

            var credentialPath =
                $"TenantCredentials:{database.CredentialKey}";

            var userId = _configuration[$"{credentialPath}:UserId"];
            var password = _configuration[$"{credentialPath}:Password"];

            SqlConnectionStringBuilder connectionBuilder;

            if (!string.IsNullOrWhiteSpace(userId) ||
                !string.IsNullOrWhiteSpace(password))
            {
                if (string.IsNullOrWhiteSpace(userId) ||
                    string.IsNullOrWhiteSpace(password))
                {
                    throw new InvalidOperationException(
                        $"Both username and password are required for credential key '{database.CredentialKey}'.");
                }

                connectionBuilder = new SqlConnectionStringBuilder
                {
                    DataSource = database.ServerName,
                    InitialCatalog = database.DatabaseName,
                    UserID = userId,
                    Password = password,
                    Encrypt = true,
                    TrustServerCertificate = true,
                    MultipleActiveResultSets = true
                };
            }
            else
            {
                var legacyConnectionString =
                    _configuration[
                        $"TenantDatabaseCredentials:{database.CredentialKey}"];

                if (string.IsNullOrWhiteSpace(legacyConnectionString))
                {
                    throw new InvalidOperationException(
                        $"Database credentials not found for Company ID {companyId}.");
                }

                connectionBuilder =
                    new SqlConnectionStringBuilder(legacyConnectionString)
                    {
                        DataSource = database.ServerName,
                        InitialCatalog = database.DatabaseName
                    };
            }

            var optionsBuilder =
                new DbContextOptionsBuilder<TenantCrmDbContext>();

            optionsBuilder.UseSqlServer(
                connectionBuilder.ConnectionString,
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(
                        "PCService.infrastracture");
                });

            return new TenantCrmDbContext(optionsBuilder.Options);
        }
    }
}
