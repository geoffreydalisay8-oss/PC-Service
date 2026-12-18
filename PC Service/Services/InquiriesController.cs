using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class InquiryDto
    {
        public int InquiryId { get; set; }
        public string FullName { get; set; }
        public string Address { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Subject { get; set; }
        public string Message { get; set; }
        public string Status { get; set; }
        public DateTime InquiryDate { get; set; }
    }

    public sealed class InquiriesController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<InquiryDto> Items { get; private set; } = new List<InquiryDto>();

        public async Task<List<InquiryDto>> LoadAsync()
        {
            Items = await _client.GetAsync<List<InquiryDto>>(_client.CompanyPath + "inquiries")
                ?? new List<InquiryDto>();
            return Items;
        }

        public List<InquiryDto> Filter(string query, string status)
        {
            IEnumerable<InquiryDto> q = Items;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.Status, status, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(query))
            {
                var term = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.FullName) && x.FullName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Subject) && x.Subject.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Email) && x.Email.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task CreateAsync(string fullName, string phone, string email, string address, string subject, string message)
        {
            return _client.PostAsync(_client.CompanyPath + "inquiries", new
            {
                CustomerId = (int?)null,
                FullName = fullName,
                Address = address,
                Phone = phone,
                Email = email,
                Subject = subject,
                Message = message,
                Status = "Open"
            });
        }

        public Task UpdateAsync(InquiryDto item, string fullName, string phone, string email, string subject, string status, string note = null)
        {
            return _client.PutAsync(_client.CompanyPath + "inquiries/" + item.InquiryId, new
            {
                FullName = string.IsNullOrWhiteSpace(fullName) ? item.FullName : fullName.Trim(),
                Address = item.Address ?? string.Empty,
                Phone = phone ?? item.Phone ?? string.Empty,
                Email = email ?? item.Email ?? string.Empty,
                Subject = string.IsNullOrWhiteSpace(subject) ? item.Subject : subject.Trim(),
                Message = item.Message ?? string.Empty,
                Status = status,
                Note = note
            });
        }

        public Task UpdateStatusAsync(InquiryDto item, string status, string note = null)
        {
            return UpdateAsync(item, item.FullName, item.Phone, item.Email, item.Subject, status, note);
        }

        public void Dispose() { _client.Dispose(); }
    }
}
