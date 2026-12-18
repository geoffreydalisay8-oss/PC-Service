using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class FeedbackComplaint
    {
        public int FeedbackComplaintId { get; set; }
        public int? CustomerId { get; set; }
        public int? InquiryId { get; set; }
        public int? HandledByUserId { get; set; }

        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? Resolution { get; set; }
        public string Status { get; set; } = "Pending";

        public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    }
}
