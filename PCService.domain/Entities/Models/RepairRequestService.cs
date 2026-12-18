using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class RepairRequestService
    {
        public int RepairRequestServiceId { get; set; }
        public int ServiceRequestId { get; set; }
        public int ServiceTypeId { get; set; }

        public decimal ServiceFee { get; set; }

        public ServiceRequest ServiceRequest { get; set; } = null!;
        public ServiceType ServiceType { get; set; } = null!;
    }
}