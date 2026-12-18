using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class ServiceType
    {
        public int ServiceTypeId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal ServiceFee { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
