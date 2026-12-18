using System;
using System.Collections.Generic;
using System.Text;

namespace PCService.domain.entities
{
    public class TermsAndCondition
    {
        public int TermsAndConditionId { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;

        public int Version { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime EffectiveDate { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}