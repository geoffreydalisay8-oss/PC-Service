using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class FeedbackComplaintDto
    {
        public int FeedbackComplaintId { get; set; }
        public string Type { get; set; }
        public string Message { get; set; }
        public string Resolution { get; set; }
        public string Status { get; set; }
        public DateTime SubmittedAt { get; set; }
    }

    public sealed class FeedbackComplaintsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<FeedbackComplaintDto> Items { get; private set; } = new List<FeedbackComplaintDto>();

        public async Task<List<FeedbackComplaintDto>> LoadAsync()
        {
            Items = await _client.GetAsync<List<FeedbackComplaintDto>>(_client.CompanyPath + "feedback-complaints")
                ?? new List<FeedbackComplaintDto>();
            return Items;
        }

        public List<FeedbackComplaintDto> Filter(string query, string status)
        {
            IEnumerable<FeedbackComplaintDto> q = Items;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(x.Type, status, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(query))
            {
                var term = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.Type) && x.Type.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Message) && x.Message.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task CreateAsync(string type, string message)
        {
            return _client.PostAsync(_client.CompanyPath + "feedback-complaints", new { Type = type, Message = message });
        }

        public Task UpdateAsync(int id, string type, string message, string status, string resolution = null)
        {
            return _client.PutAsync(_client.CompanyPath + "feedback-complaints/" + id, new { Type = type, Message = message, Status = status, Resolution = resolution });
        }

        public void Dispose() { _client.Dispose(); }
    }
}
