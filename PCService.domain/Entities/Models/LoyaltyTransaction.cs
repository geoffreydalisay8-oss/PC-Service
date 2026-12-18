using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class LoyaltyTransaction
    {
        public int LoyaltyTransactionId { get; set; }

        public int CustomerLoyaltyId { get; set; }

        public int Points { get; set; }

        public string TransactionType { get; set; } = string.Empty;

        public string? Description { get; set; }

        public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

        public CustomerLoyalty CustomerLoyalty { get; set; } = null!;
    }
}