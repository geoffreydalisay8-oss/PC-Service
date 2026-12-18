using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class Subscription
    {
        public int SubscriptionId { get; set; }
        public int? CompanyId { get; set; }

        public string PlanName { get; set; } = string.Empty;
        public decimal Price { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public string Status { get; set; } = "Active";
    }
}