
using Microsoft.EntityFrameworkCore;
using PCService.domain.entities;

namespace PCService.infrastracture.data
{
    public class TenantCrmDbContext : DbContext
    {
        public TenantCrmDbContext(
            DbContextOptions<TenantCrmDbContext> options)
            : base(options)
        {
        }

        // Account Management
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<User> Users => Set<User>();
        public DbSet<Branch> Branches => Set<Branch>();

        // Customer Management
        public DbSet<Customer> Customers => Set<Customer>();

        // Repair Management
        public DbSet<Computer> Devices => Set<Computer>();
        public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();
        public DbSet<RepairStatus> RepairStatuses => Set<RepairStatus>();
        public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
        public DbSet<RepairRequestService> RepairRequestServices => Set<RepairRequestService>();
        public DbSet<TechnicianAssignment> TechnicianAssignments => Set<TechnicianAssignment>();
        public DbSet<ServiceHistory> ServiceHistories => Set<ServiceHistory>();
        public DbSet<RepairStatusHistory> RepairStatusHistories => Set<RepairStatusHistory>();

        // Payment Management
        public DbSet<Payment> Payments => Set<Payment>();

        // Inventory Management
        public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
        public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
        public DbSet<EquipmentLoan> EquipmentLoans => Set<EquipmentLoan>();

        // Supplier Management
        public DbSet<Supplier> Suppliers => Set<Supplier>();

        // Customer Support
        public DbSet<Inquiry> Inquiries => Set<Inquiry>();
        public DbSet<FeedbackComplaint> FeedbackComplaints => Set<FeedbackComplaint>();

        // Customer Loyalty
        public DbSet<CustomerLoyalty> CustomerLoyalties => Set<CustomerLoyalty>();
        public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // ROLE
            builder.Entity<Role>()
                .HasIndex(x => x.RoleName)
                .IsUnique();

            // USER
            builder.Entity<User>()
                .HasOne(x => x.Role)
                .WithMany(x => x.Users)
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<User>()
                .HasOne(x => x.Branch)
                .WithMany(x => x.Users)
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            // CUSTOMER AND DEVICE
            builder.Entity<Computer>()
                .HasKey(x => x.DeviceId);

            builder.Entity<Computer>()
                .HasOne(x => x.Customer)
                .WithMany(x => x.Devices)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            // SERVICE REQUEST
            builder.Entity<ServiceRequest>()
                .HasOne(x => x.Customer)
                .WithMany(x => x.ServiceRequests)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ServiceRequest>()
                .HasOne(x => x.Device)
                .WithMany(x => x.ServiceRequests)
                .HasForeignKey(x => x.DeviceId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ServiceRequest>()
                .HasOne(x => x.RepairStatus)
                .WithMany(x => x.RepairRequests)
                .HasForeignKey(x => x.RepairStatusId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ServiceRequest>()
                .HasOne(x => x.Branch)
                .WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ServiceRequest>()
                .HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // SERVICE REQUEST AND SERVICE TYPE
            builder.Entity<RepairRequestService>()
                .HasOne(x => x.ServiceRequest)
                .WithMany(x => x.Services)
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<RepairRequestService>()
                .HasOne(x => x.ServiceType)
                .WithMany()
                .HasForeignKey(x => x.ServiceTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // TECHNICIAN ASSIGNMENT
            builder.Entity<TechnicianAssignment>()
                .HasOne(x => x.ServiceRequest)
                .WithMany(x => x.Assignments)
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<TechnicianAssignment>()
                .HasOne(x => x.Technician)
                .WithMany()
                .HasForeignKey(x => x.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            // SERVICE HISTORY
            builder.Entity<ServiceHistory>()
                .HasOne(x => x.ServiceRequest)
                .WithMany(x => x.ServiceHistories)
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ServiceHistory>()
                .HasOne(x => x.Technician)
                .WithMany()
                .HasForeignKey(x => x.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            // REPAIR STATUS HISTORY
            builder.Entity<RepairStatusHistory>()
                .HasOne(x => x.ServiceRequest)
                .WithMany(x => x.StatusHistories)
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<RepairStatusHistory>()
                .HasOne(x => x.RepairStatus)
                .WithMany()
                .HasForeignKey(x => x.RepairStatusId)
                .OnDelete(DeleteBehavior.Restrict);

            // PAYMENT
            builder.Entity<Payment>()
                .HasOne(x => x.ServiceRequest)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            // INVENTORY
            builder.Entity<InventoryTransaction>()
                .HasOne(x => x.InventoryItem)
                .WithMany(x => x.Transactions)
                .HasForeignKey(x => x.InventoryItemId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<InventoryTransaction>()
                .HasOne(x => x.PerformedByUser)
                .WithMany()
                .HasForeignKey(x => x.PerformedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<EquipmentLoan>()
                .HasOne(x => x.InventoryItem)
                .WithMany(x => x.EquipmentLoans)
                .HasForeignKey(x => x.InventoryItemId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<EquipmentLoan>()
                .HasOne(x => x.Borrower)
                .WithMany()
                .HasForeignKey(x => x.BorrowerUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<EquipmentLoan>()
                .HasOne(x => x.PerformedByUser)
                .WithMany()
                .HasForeignKey(x => x.PerformedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<EquipmentLoan>()
                .HasOne(x => x.ServiceRequest)
                .WithMany()
                .HasForeignKey(x => x.ServiceRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            // FEEDBACK AND COMPLAINTS
            builder.Entity<FeedbackComplaint>()
                .HasOne<Inquiry>()
                .WithMany()
                .HasForeignKey(x => x.InquiryId)
                .OnDelete(DeleteBehavior.Restrict);

            // CUSTOMER LOYALTY
            builder.Entity<CustomerLoyalty>()
                .HasOne(x => x.Customer)
                .WithOne()
                .HasForeignKey<CustomerLoyalty>(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<LoyaltyTransaction>()
                .HasOne(x => x.CustomerLoyalty)
                .WithMany(x => x.Transactions)
                .HasForeignKey(x => x.CustomerLoyaltyId)
                .OnDelete(DeleteBehavior.Cascade);

            // DECIMAL PRECISION
            builder.Entity<ServiceType>()
                .Property(x => x.ServiceFee)
                .HasPrecision(10, 2);

            builder.Entity<ServiceRequest>()
                .Property(x => x.EstimatedCost)
                .HasPrecision(10, 2);

            builder.Entity<ServiceRequest>()
                .Property(x => x.FinalCost)
                .HasPrecision(10, 2);

            builder.Entity<Payment>()
                .Property(x => x.Amount)
                .HasPrecision(10, 2);

            builder.Entity<ServiceHistory>()
                .Property(x => x.ServiceCost)
                .HasPrecision(10, 2);

            builder.Entity<InventoryItem>()
                .Property(x => x.UnitPrice)
                .HasPrecision(10, 2);

            builder.Entity<Supplier>(entity =>
            {
                entity.Property(x => x.SupplierCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.SupplierName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.ContactPerson)
                    .HasMaxLength(200);

                entity.Property(x => x.ContactNumber)
                    .HasMaxLength(50);

                entity.Property(x => x.EmailAddress)
                    .HasMaxLength(254);

                entity.Property(x => x.Address)
                    .HasMaxLength(500);

                entity.HasIndex(x => x.SupplierCode)
                    .IsUnique();
            });

            builder.Entity<RepairRequestService>()
                .Property(x => x.ServiceFee)

                .HasPrecision(10, 2);
        }
    }
}
