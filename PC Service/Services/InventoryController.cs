using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PCServicesSystem.Controllers
{
    public sealed class InventoryTransactionDto
    {
        public int InventoryTransactionId { get; set; }
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; }
        public string TransactionType { get; set; }
        public int Quantity { get; set; }
        public DateTime TransactionDate { get; set; }
        public string PerformedBy { get; set; }
        public int? ServiceRequestId { get; set; }
        public string Remarks { get; set; }
    }

    public sealed class EquipmentLoanDto
    {
        public int EquipmentLoanId { get; set; }
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; }
        public int BorrowerUserId { get; set; }
        public string BorrowerName { get; set; }
        public string PerformedByName { get; set; }
        public int? ServiceRequestId { get; set; }
        public int Quantity { get; set; }
        public string Status { get; set; }
        public DateTime CheckedOutAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string Remarks { get; set; }
    }

    public sealed class InventoryController : IDisposable
    {
        private readonly ApiClient _client = new ApiClient();
        public List<InventoryItem> Items { get; private set; } = new List<InventoryItem>();
        public List<EquipmentLoanDto> Loans { get; private set; } = new List<EquipmentLoanDto>();
        public List<UserItem> Employees { get; private set; } = new List<UserItem>();

        public async Task<List<InventoryItem>> LoadAsync()
        {
            Items = await _client.GetAsync<List<InventoryItem>>(_client.CompanyPath + "inventory-items")
                ?? new List<InventoryItem>();
            try
            {
                Loans = await _client.GetAsync<List<EquipmentLoanDto>>(_client.CompanyPath + "equipment-loans")
                    ?? new List<EquipmentLoanDto>();
            }
            catch { Loans = new List<EquipmentLoanDto>(); }
            if (CurrentSession.Role != UserRole.Technician)
            {
                try
                {
                    var users = await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users")
                        ?? new List<UserItem>();
                    Employees = users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToList();
                }
                catch { Employees = new List<UserItem>(); }
            }
            return Items;
        }

        public List<InventoryItem> Filter(string query, string filter)
        {
            IEnumerable<InventoryItem> q = Items;
            if (string.Equals(filter, "Inactive", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => !x.IsActive);
            else
                q = q.Where(x => x.IsActive);

            if (string.Equals(filter, "Consumable", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => !string.Equals(x.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase));
            else if (string.Equals(filter, "Equipment", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => string.Equals(x.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase));
            else if (string.Equals(filter, "Low stock", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => x.QuantityInStock > 0 && x.QuantityInStock <= x.ReorderLevel);
            else if (string.Equals(filter, "Out of stock", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => x.QuantityInStock <= 0);
            else if (string.Equals(filter, "In stock", StringComparison.OrdinalIgnoreCase))
                q = q.Where(x => x.QuantityInStock > x.ReorderLevel);

            if (!string.IsNullOrWhiteSpace(query))
            {
                var t = query.Trim();
                q = q.Where(x =>
                    (!string.IsNullOrEmpty(x.ItemName) && x.ItemName.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.Category) && x.Category.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.ItemType) && x.ItemType.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(x.SKU) && x.SKU.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            return q.ToList();
        }

        public Task AddItemAsync(CreateInventoryItemData data) { return _client.PostAsync(_client.CompanyPath + "inventory-items", data); }
        public Task UpdateItemAsync(int id, CreateInventoryItemData data) { return _client.PutAsync(_client.CompanyPath + "inventory-items/" + id, data); }
        public Task RecordMovementAsync(CreateInventoryTransactionData data) { return _client.PostAsync(_client.CompanyPath + "inventory-transactions", data); }

        public Task CheckOutEquipmentAsync(int inventoryItemId, int borrowerUserId, int quantity, string remarks)
        {
            return _client.PostAsync(_client.CompanyPath + "equipment-loans", new
            {
                InventoryItemId = inventoryItemId,
                BorrowerUserId = borrowerUserId,
                Quantity = quantity,
                Remarks = remarks
            });
        }

        public Task CloseLoanAsync(int loanId, string status, string remarks)
        {
            return _client.PutAsync(_client.CompanyPath + "equipment-loans/" + loanId + "/close", new
            {
                Status = status,
                Remarks = remarks
            });
        }

        public async Task<List<InventoryTransactionDto>> LoadTransactionsAsync(int itemId)
        {
            var all = await _client.GetAsync<List<InventoryTransactionDto>>(_client.CompanyPath + "inventory-transactions")
                ?? new List<InventoryTransactionDto>();
            return all.Where(x => x.InventoryItemId == itemId).ToList();
        }

        public async Task<List<TechnicianAssignmentItem>> LoadMyActiveAssignmentsAsync()
        {
            try
            {
                var list = await _client.GetAsync<List<TechnicianAssignmentItem>>(_client.CompanyPath + "technician-assignments")
                    ?? new List<TechnicianAssignmentItem>();
                return list
                    .Where(x => !string.Equals(x.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                             && !string.Equals(x.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch
            {
                return new List<TechnicianAssignmentItem>();
            }
        }

        public void Dispose() { _client.Dispose(); }
    }
}
