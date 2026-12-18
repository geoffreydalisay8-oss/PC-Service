using System;
using System.Collections.Generic;
using System.Text;
namespace PCService.domain.entities
{
    public class InventoryItem
    {
        public int InventoryItemId { get; set; }

        public string ItemName { get; set; } = string.Empty;
        public string? Description { get; set; }

        public string Category { get; set; } = string.Empty;
        public string? SKU { get; set; }
        public string ItemType { get; set; } = "Consumable";

        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }

        public decimal UnitPrice { get; set; }

        public bool IsActive { get; set; } = true;

        public ICollection<InventoryTransaction> Transactions { get; set; }
            = new List<InventoryTransaction>();

        public ICollection<EquipmentLoan> EquipmentLoans { get; set; }
            = new List<EquipmentLoan>();
    }
}