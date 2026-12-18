using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class PaymentsController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<PaymentItem> Payments { get; private set; } = new List<PaymentItem>();
        public List<PaymentRequestItem> UnpaidRequests { get; private set; } = new List<PaymentRequestItem>();
        public List<CustomerLoyaltyItem> LoyaltyAccounts { get; private set; } = new List<CustomerLoyaltyItem>();
        public List<PromotionItem> ActivePromotions { get; private set; } = new List<PromotionItem>();
        public List<ServiceTypeItem> ServiceTypes { get; private set; } = new List<ServiceTypeItem>();

        public async Task LoadAsync()
        {
            Payments = await _client.GetAsync<List<PaymentItem>>(_client.CompanyPath + "payments")
                ?? new List<PaymentItem>();
            UnpaidRequests = await _client.GetAsync<List<PaymentRequestItem>>(_client.CompanyPath + "payments/requests")
                ?? new List<PaymentRequestItem>();
            try
            {
                LoyaltyAccounts = await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty")
                    ?? new List<CustomerLoyaltyItem>();
            }
            catch { LoyaltyAccounts = new List<CustomerLoyaltyItem>(); }
            try
            {
                var allPromos = await _client.GetAsync<List<PromotionItem>>(_client.CompanyPath + "customer-loyalty/promotions")
                    ?? new List<PromotionItem>();
                var today = DateTime.Today;
                ActivePromotions = allPromos
                    .Where(p => p.IsActive && today >= p.StartDate.Date && today <= p.EndDate.Date)
                    .ToList();
            }
            catch { ActivePromotions = new List<PromotionItem>(); }
            try
            {
                ServiceTypes = await _client.GetAsync<List<ServiceTypeItem>>(_client.CompanyPath + "service-types")
                    ?? new List<ServiceTypeItem>();
            }
            catch { ServiceTypes = new List<ServiceTypeItem>(); }
        }

        public List<PaymentItem> Filter(string query, string status)
        {
            IEnumerable<PaymentItem> q = Payments;
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.PaymentStatus, status, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(query))
            {
                var term = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.RequestNumber) && x.RequestNumber.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.CustomerName) && x.CustomerName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.PaymentMethod) && x.PaymentMethod.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.ReferenceNumber) && x.ReferenceNumber.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task RecordPaymentAsync(CreatePaymentItem payload)
        {
            return _client.PostAsync(_client.CompanyPath + "payments", payload);
        }

        public Task VoidPaymentAsync(int paymentId, string reason)
        {
            return _client.PutAsync(_client.CompanyPath + "payments/" + paymentId + "/void", new { Reason = reason });
        }

        public void Dispose() { _client.Dispose(); }
    }
}
