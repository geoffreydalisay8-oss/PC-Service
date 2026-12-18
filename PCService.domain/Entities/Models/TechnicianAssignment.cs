using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class TechnicianAssignment
    {
        public int TechnicianAssignmentId { get; set; }
        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }

        public DateTime AssignedDate { get; set; } = DateTime.UtcNow;
        public string? Remarks { get; set; }

        public ServiceRequest ServiceRequest { get; set; } = null!;
        public User Technician { get; set; } = null!;
    }
}