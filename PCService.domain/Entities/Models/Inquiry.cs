using System;
using System.Collections.Generic;
using System.Text;
namespace PCService.domain.entities
{
    public class Inquiry
    {
        public int InquiryId { get; set; }
        public int? HandledByUserId { get; set; }

        public string FullName { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";

        public DateTime InquiryDate { get; set; } = DateTime.UtcNow;
    }
}