using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class CustomerLoyalty
    {
        public int CustomerLoyaltyId { get; set; }

        public int CustomerId { get; set; }

        public int PointsBalance { get; set; } = 0;

        public string MembershipLevel { get; set; } = "Regular";

        public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;

        public Customer Customer { get; set; } = null!;

        public ICollection<LoyaltyTransaction> Transactions { get; set; }
            = new List<LoyaltyTransaction>();
    }
}