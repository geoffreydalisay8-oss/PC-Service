
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;
using PCService.domain.Entities;

namespace PCService.infrastracture.data
{
    public class MasterCrmDbContext : IdentityDbContext
    {
        // MULTI-COMPANY MANAGEMENT

        public DbSet<Company> Companies => Set<Company>();

        public DbSet<CompanyDatabase> CompanyDatabases
            => Set<CompanyDatabase>();

        // DEVICE MANAGEMENT

        public DbSet<Device> Devices => Set<Device>();

        // SUBSCRIPTION MANAGEMENT

        public DbSet<Subscription> Subscriptions
            => Set<Subscription>();

        // TERMS AND CONDITIONS

        public DbSet<TermsAndCondition> TermsAndConditions
            => Set<TermsAndCondition>();

        // CONSTRUCTOR

        public MasterCrmDbContext(
            DbContextOptions<MasterCrmDbContext> options)
            : base(options)
        {
        }

        // MODEL CONFIGURATION

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // COMPANY

            builder.Entity<Company>(entity =>
            {
                entity.HasKey(x => x.CompanyId);

                entity.Property(x => x.CompanyCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.CompanyName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasIndex(x => x.CompanyCode)
                    .IsUnique();
            });

            // COMPANY DATABASE

            builder.Entity<CompanyDatabase>(entity =>
            {
                entity.HasKey(x => x.CompanyDatabaseId);

                entity.Property(x => x.ServerName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.DatabaseName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // DEVICE

            builder.Entity<Device>(entity =>
            {
                entity.HasKey(x => x.DeviceId);

                entity.Property(x => x.DeviceCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.DeviceName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasOne(x => x.Company)
                    .WithMany(x => x.Devices)
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new
                {
                    x.CompanyId,
                    x.DeviceCode
                })
                .IsUnique();
            });

            // SUBSCRIPTION

            builder.Entity<Subscription>()
                .Property(x => x.Price)
                .HasPrecision(10, 2);
        }
    }
}
