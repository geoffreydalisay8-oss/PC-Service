using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class InventoryTransaction
    {
        public int InventoryTransactionId { get; set; }

        public int InventoryItemId { get; set; }

        public int PerformedByUserId { get; set; }

        public int? ServiceRequestId { get; set; }

        public string TransactionType { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

        public string? Remarks { get; set; }

        public InventoryItem InventoryItem { get; set; } = null!;

        public User PerformedByUser { get; set; } = null!;

        public ServiceRequest? ServiceRequest { get; set; }
    }
}