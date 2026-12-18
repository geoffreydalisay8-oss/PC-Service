using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class ServiceHistory
    {
        public int ServiceHistoryId { get; set; }

        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }

        public string Description { get; set; } = string.Empty;
        public DateTime ServiceDate { get; set; } = DateTime.UtcNow;

        public decimal ServiceCost { get; set; }
        public string? Remarks { get; set; }

        public ServiceRequest ServiceRequest { get; set; } = null!;
        public User Technician { get; set; } = null!;
    }
}