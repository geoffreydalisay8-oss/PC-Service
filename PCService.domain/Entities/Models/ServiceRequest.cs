
using System;
using System.Collections.Generic;

namespace PCService.domain.entities
{
    public class ServiceRequest
    {
        // Primary Key
        public int ServiceRequestId { get; set; }

        // Foreign Keys
        public int CustomerId { get; set; }
        public int DeviceId { get; set; }
        public int RepairStatusId { get; set; }
        public int? BranchId { get; set; }
        public int? CreatedByUserId { get; set; }

        // Request Information
        public string RequestNumber { get; set; } = string.Empty;
        public string ProblemDescription { get; set; } = string.Empty;

        public DateTime RequestDate { get; set; } = DateTime.UtcNow;
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }

        // Cost Information
        public decimal EstimatedCost { get; set; }
        public decimal? FinalCost { get; set; }

        // Additional Information
        public string? Remarks { get; set; }

        // Navigation Properties
        public Customer Customer { get; set; } = null!;
        public Computer Device { get; set; } = null!;
        public RepairStatus RepairStatus { get; set; } = null!;
        public Branch? Branch { get; set; }
        public User? CreatedByUser { get; set; }

        // Related Records

        // Services included in this repair request
        public ICollection<RepairRequestService> Services { get; set; }
            = new List<RepairRequestService>();

        // Technicians assigned to this repair request
        public ICollection<TechnicianAssignment> Assignments { get; set; }
            = new List<TechnicianAssignment>();

        // Records of repair work performed
        public ICollection<ServiceHistory> ServiceHistories { get; set; }
            = new List<ServiceHistory>();

        // Records of repair status changes
        public ICollection<RepairStatusHistory> StatusHistories { get; set; }
            = new List<RepairStatusHistory>();

        // Payment records
        public ICollection<Payment> Payments { get; set; }
            = new List<Payment>();

        // Inventory items used in this repair
        public ICollection<InventoryTransaction> InventoryTransactions { get; set; }
            = new List<InventoryTransaction>();
    }
}
