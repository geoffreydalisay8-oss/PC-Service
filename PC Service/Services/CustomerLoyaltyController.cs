using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Controllers
{
    public sealed class LoyaltyTransactionDto
    {
        public int LoyaltyTransactionId { get; set; }
        public int CustomerLoyaltyId { get; set; }
        public string CustomerName { get; set; }
        public int Points { get; set; }
        public string TransactionType { get; set; }
        public string Description { get; set; }
        public DateTime TransactionDate { get; set; }
    }

    public sealed class CustomerDirectoryRow
    {
        public int CustomerId { get; set; }
        public int CustomerLoyaltyId { get; set; }
        public CustomerLoyaltyItem LoyaltyAccount { get; set; }
        public CustomerItem Customer { get; set; }
        public string FullName { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public int Visits { get; set; }
        public decimal TotalSpent { get; set; }
        public int Points { get; set; }
        public string Tier { get; set; }
        public string Status { get; set; }
        public DateTime? LastVisit { get; set; }
        public int DaysInactive { get; set; }
    }

    public sealed class LoyaltyCrmSettings
    {
        public decimal AmountPerPoint { get; set; } = 100m;
        public int SilverThreshold { get; set; } = 100;
        public int GoldThreshold { get; set; } = 500;
        public int PlatinumThreshold { get; set; } = 1500;
        public int InactivityDays { get; set; } = 90;
        public int MilestoneVisits { get; set; } = 5;
        public int MilestoneBonusPoints { get; set; } = 50;
        public string ReadyTemplate { get; set; } = "Hi {Customer}, your device for {RequestNo} is Ready for Pickup!";
        public string WinBackTemplate { get; set; } = "Hi {Customer}, we miss you! Bring in your PC for a check-up and enjoy bonus loyalty points.";
        public string FollowUpTemplate { get; set; } = "Hi {Customer}, just checking in\u2014is your device working smoothly after your recent repair?";
    }

    public static class LoyaltySettingsStore
    {
        private static string FilePath
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PCServicesSystem");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return Path.Combine(dir, "loyalty-settings.cfg");
            }
        }

        public static LoyaltyCrmSettings Load()
        {
            var s = new LoyaltyCrmSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    var key = line.Substring(0, idx).Trim();
                    var val = line.Substring(idx + 1).Trim();
                    decimal d; int n;
                    if (key == "AmountPerPoint" && decimal.TryParse(val, out d) && d > 0) s.AmountPerPoint = d;
                    else if (key == "SilverThreshold" && int.TryParse(val, out n)) s.SilverThreshold = n;
                    else if (key == "GoldThreshold" && int.TryParse(val, out n)) s.GoldThreshold = n;
                    else if (key == "PlatinumThreshold" && int.TryParse(val, out n)) s.PlatinumThreshold = n;
                    else if (key == "InactivityDays" && int.TryParse(val, out n) && n > 0) s.InactivityDays = n;
                    else if (key == "MilestoneVisits" && int.TryParse(val, out n) && n > 0) s.MilestoneVisits = n;
                    else if (key == "MilestoneBonusPoints" && int.TryParse(val, out n)) s.MilestoneBonusPoints = n;
                    else if (key == "ReadyTemplate") s.ReadyTemplate = val;
                    else if (key == "WinBackTemplate") s.WinBackTemplate = val;
                    else if (key == "FollowUpTemplate") s.FollowUpTemplate = val;
                }
            }
            catch { }
            return s;
        }

        public static void Save(LoyaltyCrmSettings s)
        {
            try
            {
                File.WriteAllLines(FilePath, new[]
                {
                    "AmountPerPoint=" + s.AmountPerPoint,
                    "SilverThreshold=" + s.SilverThreshold,
                    "GoldThreshold=" + s.GoldThreshold,
                    "PlatinumThreshold=" + s.PlatinumThreshold,
                    "InactivityDays=" + s.InactivityDays,
                    "MilestoneVisits=" + s.MilestoneVisits,
                    "MilestoneBonusPoints=" + s.MilestoneBonusPoints,
                    "ReadyTemplate=" + (s.ReadyTemplate ?? "").Replace("\r", " ").Replace("\n", " "),
                    "WinBackTemplate=" + (s.WinBackTemplate ?? "").Replace("\r", " ").Replace("\n", " "),
                    "FollowUpTemplate=" + (s.FollowUpTemplate ?? "").Replace("\r", " ").Replace("\n", " ")
                });
            }
            catch { }
        }
    }

    public sealed class CustomerLoyaltyController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<CustomerLoyaltyItem> Accounts { get; private set; } = new List<CustomerLoyaltyItem>();
        public List<PromotionItem> Promotions { get; private set; } = new List<PromotionItem>();
        public List<KpiChartPointDto> PromotionBranchSales { get; private set; } = new List<KpiChartPointDto>();

        public async Task<List<CustomerLoyaltyItem>> LoadAsync()
        {
            Accounts = await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty")
                ?? new List<CustomerLoyaltyItem>();
            return Accounts;
        }

        public Task<List<CustomerItem>> LoadCustomersAsync() { return _client.GetAsync<List<CustomerItem>>(_client.CompanyPath + "customers"); }

        public Task UpdateCustomerAsync(int customerId, string fullName, string phone, string email, string address)
        {
            return _client.PutAsync(_client.CompanyPath + "customers/" + customerId, new
            {
                FullName = fullName,
                ContactNumber = phone,
                Email = email,
                Address = string.IsNullOrWhiteSpace(address) ? "Online / Home Service" : address
            });
        }

        public Task EnrollAsync(int customerId) { return _client.PostAsync(_client.CompanyPath + "customer-loyalty", new { CustomerId = customerId }); }
        public Task ApplyPointsAsync(LoyaltyTransactionData data) { return _client.PostAsync(_client.CompanyPath + "customer-loyalty/transactions", data); }

        public async Task<LoyaltyCrmSettings> LoadPolicyAsync()
        {
            try
            {
                var live = await _client.GetAsync<LoyaltyCrmSettings>(_client.CompanyPath + "customer-loyalty/policy");
                if (live != null)
                {
                    LoyaltySettingsStore.Save(live);
                    return live;
                }
            }
            catch { }
            return LoyaltySettingsStore.Load();
        }

        public async Task SavePolicyAsync(LoyaltyCrmSettings settings)
        {
            await _client.PutAsync(_client.CompanyPath + "customer-loyalty/policy", settings);
            LoyaltySettingsStore.Save(settings);
        }

        public Task SendWinBackAsync(List<int> customerIds, string template)
        {
            return _client.PostAsync(_client.CompanyPath + "customer-loyalty/win-back", new
            {
                CustomerIds = customerIds,
                MessageTemplate = template
            });
        }

        public async Task<List<LoyaltyTransactionDto>> LoadTransactionsAsync(int loyaltyId)
        {
            var all = await _client.GetAsync<List<LoyaltyTransactionDto>>(_client.CompanyPath + "customer-loyalty/transactions")
                ?? new List<LoyaltyTransactionDto>();
            return all.Where(x => x.CustomerLoyaltyId == loyaltyId).ToList();
        }

        public async Task<List<CustomerDirectoryRow>> LoadDirectoryAsync()
        {
            var settings = await LoadPolicyAsync();
            var customers = await LoadCustomersAsync() ?? new List<CustomerItem>();
            Accounts = await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty")
                ?? new List<CustomerLoyaltyItem>();
            var requests = await _client.GetAsync<List<ServiceRequestItem>>(_client.CompanyPath + "service-requests")
                ?? new List<ServiceRequestItem>();
            List<PaymentItem> payments = new List<PaymentItem>();
            try { payments = await _client.GetAsync<List<PaymentItem>>(_client.CompanyPath + "payments") ?? new List<PaymentItem>(); } catch { }

            var paidByReq = payments
                .Where(p => string.Equals(p.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => p.ServiceRequestId)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

            var result = new List<CustomerDirectoryRow>();
            foreach (var c in customers)
            {
                var acc = Accounts.FirstOrDefault(a => a.CustomerId == c.CustomerId);
                var reqs = requests.Where(r => r.CustomerId == c.CustomerId).ToList();
                int visits = reqs.Count;
                DateTime? lastVisit = visits > 0 ? (DateTime?)reqs.Max(r => r.RequestDate).ToLocalTime() : null;
                int daysInactive = lastVisit.HasValue ? Math.Max(0, (int)(DateTime.Today - lastVisit.Value.Date).TotalDays) : 0;
                decimal totalSpent = reqs.Sum(r => paidByReq.ContainsKey(r.ServiceRequestId) ? paidByReq[r.ServiceRequestId] : 0m);

                string status = (lastVisit.HasValue && daysInactive >= settings.InactivityDays)
                    ? "Inactive"
                    : (visits >= 2 ? "Returning" : "New");

                result.Add(new CustomerDirectoryRow
                {
                    CustomerId = c.CustomerId,
                    CustomerLoyaltyId = acc != null ? acc.CustomerLoyaltyId : 0,
                    LoyaltyAccount = acc,
                    Customer = c,
                    FullName = c.FullName ?? string.Empty,
                    Phone = c.ContactNumber ?? string.Empty,
                    Email = c.Email ?? string.Empty,
                    Address = c.Address ?? string.Empty,
                    Visits = visits,
                    TotalSpent = totalSpent,
                    Points = acc != null ? acc.PointsBalance : 0,
                    Tier = acc != null && !string.IsNullOrWhiteSpace(acc.MembershipLevel) ? acc.MembershipLevel : "Standard",
                    Status = status,
                    LastVisit = lastVisit,
                    DaysInactive = daysInactive
                });
            }
            return result.OrderByDescending(x => x.TotalSpent).ThenBy(x => x.FullName).ToList();
        }

        public async Task<CustomerPopup> BuildCustomerPopupAsync(CustomerDirectoryRow row)
        {
            var events = new List<TimelineEvent>();
            if (row.CustomerLoyaltyId > 0)
            {
                try
                {
                    var tx = await LoadTransactionsAsync(row.CustomerLoyaltyId);
                    foreach (var t in tx)
                    {
                        events.Add(new TimelineEvent
                        {
                            Timestamp = t.TransactionDate.ToLocalTime(),
                            Title = "Loyalty " + t.TransactionType + " (" + (t.Points >= 0 ? "+" : "") + t.Points + " pts)",
                            Detail = t.Description ?? "Points adjustment",
                            Category = "Loyalty"
                        });
                    }
                }
                catch { }
            }

            try
            {
                var notifs = await _client.GetAsync<List<CustomerNotificationDto>>(_client.CompanyPath + "customer-loyalty/" + row.CustomerId + "/notifications")
                    ?? new List<CustomerNotificationDto>();
                foreach (var n in notifs)
                {
                    string label = string.Equals(n.TemplateKey, "PromoNotify", StringComparison.OrdinalIgnoreCase) ? "Promotion Emailed"
                        : (string.Equals(n.TemplateKey, "WinBack", StringComparison.OrdinalIgnoreCase) ? "Win-Back Emailed" : n.TemplateKey);
                    events.Add(new TimelineEvent
                    {
                        Timestamp = n.SentAtUtc.ToLocalTime(),
                        Title = (n.Channel ?? "Email") + ": " + label,
                        Detail = n.Message ?? string.Empty,
                        Category = "Email"
                    });
                }
            }
            catch { }

            return new CustomerPopup(
                row.FullName,
                row.Phone,
                row.Email,
                row.Status,
                row.Tier,
                row.Points,
                events.OrderByDescending(e => e.Timestamp).ToList());
        }

        public async Task<List<PromotionItem>> LoadPromotionsAsync()
        {
            try
            {
                Promotions = await _client.GetAsync<List<PromotionItem>>(_client.CompanyPath + "customer-loyalty/promotions")
                    ?? new List<PromotionItem>();
            }
            catch { Promotions = new List<PromotionItem>(); }
            return Promotions;
        }

        public async Task<List<KpiChartPointDto>> LoadPromotionAnalyticsAsync()
        {
            try
            {
                PromotionBranchSales = await _client.GetAsync<List<KpiChartPointDto>>(_client.CompanyPath + "customer-loyalty/promotions/analytics")
                    ?? new List<KpiChartPointDto>();
            }
            catch { PromotionBranchSales = new List<KpiChartPointDto>(); }
            return PromotionBranchSales;
        }

        public Task CreatePromotionAsync(PromotionItem promo)
        {
            return _client.PostAsync(_client.CompanyPath + "customer-loyalty/promotions", new
            {
                promo.PromoName,
                promo.DiscountType,
                promo.DiscountValue,
                promo.TargetGroup,
                promo.StartDate,
                promo.EndDate,
                promo.IsActive,
                promo.Notes,
                promo.ReasonCategory
            });
        }

        public Task DecidePromotionAsync(int promotionId, bool approve, string rejectionReason = null)
        {
            return _client.PutAsync(_client.CompanyPath + "customer-loyalty/promotions/" + promotionId + "/decision", new
            {
                Approve = approve,
                RejectionReason = rejectionReason
            });
        }

        public Task DeletePromotionAsync(int promotionId)
        {
            return _client.DeleteAsync(_client.CompanyPath + "customer-loyalty/promotions/" + promotionId);
        }

        public Task UpdatePromotionAsync(int promotionId, PromotionItem promo)
        {
            return _client.PutAsync(_client.CompanyPath + "customer-loyalty/promotions/" + promotionId, new
            {
                promo.PromoName,
                promo.DiscountType,
                promo.DiscountValue,
                promo.TargetGroup,
                promo.StartDate,
                promo.EndDate,
                promo.IsActive,
                promo.Notes,
                promo.ReasonCategory
            });
        }

        public Task<PromoNotifyResult> NotifyPromotionAsync(int promotionId, List<int> customerIds = null)
        {
            return _client.PostForAsync<object, PromoNotifyResult>(
                _client.CompanyPath + "customer-loyalty/promotions/" + promotionId + "/notify",
                new { CustomerIds = customerIds });
        }

        public async Task<List<CustomerNotificationDto>> LoadAllNotificationsAsync()
        {
            return await _client.GetAsync<List<CustomerNotificationDto>>(_client.CompanyPath + "customer-loyalty/notifications")
                ?? new List<CustomerNotificationDto>();
        }

        public void Dispose() { _client.Dispose(); }
    }

    public sealed class PromoNotifyResult
    {
        public int EligibleCount { get; set; }
        public int SentCount { get; set; }
        public int LoggedCount { get; set; }
        public bool SmtpConfigured { get; set; }
        public string Message { get; set; }
    }

    public sealed class CustomerNotificationDto
    {
        public int NotificationId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string CustomerEmail { get; set; }
        public string Channel { get; set; }
        public string TemplateKey { get; set; }
        public string Message { get; set; }
        public bool Success { get; set; }
        public DateTime SentAtUtc { get; set; }
    }
}
