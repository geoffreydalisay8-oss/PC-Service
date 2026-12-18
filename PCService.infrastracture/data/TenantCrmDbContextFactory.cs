using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace PCService.infrastracture.data
{
    public class TenantCrmDbContextFactory
        : IDesignTimeDbContextFactory<TenantCrmDbContext>
    {
        public TenantCrmDbContext CreateDbContext(string[] args)
        {
            var basePath = Directory.GetCurrentDirectory();
            var apiPath = Path.Combine(basePath, "PcService.API");
            if (!Directory.Exists(apiPath))
            {
                apiPath = Path.Combine(basePath, "..", "PcService.API");
            }

            if (Directory.Exists(apiPath))
            {
                basePath = Path.GetFullPath(apiPath);
            }

            var configuration = new ConfigurationBuilder()
                .SetBasePath(basePath)
                .AddJsonFile("appsettings.json", optional: false)
                .Build();

            var connectionString = configuration.GetConnectionString("TenantCrm") ??
                Environment.GetEnvironmentVariable("ConnectionStrings__TenantCrm");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "TenantCrm connection string was not found.");
            }

            var optionsBuilder =
                new DbContextOptionsBuilder<TenantCrmDbContext>();

            optionsBuilder.UseSqlServer(
                connectionString,
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(
                        "PCService.infrastracture");
                });

            return new TenantCrmDbContext(optionsBuilder.Options);
        }
    }
}
