using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class RepairStatusHistory
    {
        public int RepairStatusHistoryId { get; set; }

        public int ServiceRequestId { get; set; }
        public int RepairStatusId { get; set; }
        public int ChangedByUserId { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

        public string? Remarks { get; set; }

        // Navigation Properties
        public ServiceRequest ServiceRequest { get; set; } = null!;
        public RepairStatus RepairStatus { get; set; } = null!;
        public User ChangedByUser { get; set; } = null!;
    }
}
