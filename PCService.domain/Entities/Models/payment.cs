using System;
using System.Collections.Generic;
using System.Text;
namespace PCService.domain.entities
{
    public class Payment
    {
        public int PaymentId { get; set; }

        public int ServiceRequestId { get; set; }
        public int RecordedByUserId { get; set; }

        public decimal Amount { get; set; }

        public string PaymentMethod { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = "Unpaid";

        public DateTime? PaymentDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string? ReferenceNumber { get; set; }
        public string? Remarks { get; set; }

        public ServiceRequest ServiceRequest { get; set; } = null!;
        public User RecordedByUser { get; set; } = null!;
    }
}