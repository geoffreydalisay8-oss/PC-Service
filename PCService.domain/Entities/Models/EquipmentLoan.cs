using System;

namespace PCService.domain.entities
{
    public class EquipmentLoan
    {
        public int EquipmentLoanId { get; set; }
        public int InventoryItemId { get; set; }
        public int BorrowerUserId { get; set; }
        public int PerformedByUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public int Quantity { get; set; }
        public string Status { get; set; } = "Borrowed";
        public DateTime CheckedOutAt { get; set; } = DateTime.UtcNow;
        public DateTime? ClosedAt { get; set; }
        public string? Remarks { get; set; }

        public InventoryItem InventoryItem { get; set; } = null!;
        public User Borrower { get; set; } = null!;
        public User PerformedByUser { get; set; } = null!;
        public ServiceRequest? ServiceRequest { get; set; }
    }
}
