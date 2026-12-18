using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class RepairStatus
    {
        public int RepairStatusId { get; set; }
        public string StatusName { get; set; } = string.Empty;
        public string? Description { get; set; }

        public ICollection<ServiceRequest> RepairRequests { get; set; }
            = new List<ServiceRequest>();
    }
}