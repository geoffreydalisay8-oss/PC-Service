using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class InventoryManagementForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(14, 7, 0, 0), ForeColor = UiTheme.Muted };
        private List<InventoryItem> _items = new List<InventoryItem>();
        private List<UserItem> _users = new List<UserItem>();

        public InventoryManagementForm()
        {
            _client = new ApiClient();
            Text = "Inventory";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var add = new Button { Text = "+ Add Item", Size = new Size(120, 34) };
            var movement = new Button { Text = "Receive / Use Stock", Size = new Size(155, 34) };
            var equipment = new Button { Text = "Manage Equipment", Size = new Size(145, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(95, 34) };
            UiTheme.StylePrimary(add); UiTheme.StyleSecondary(movement); UiTheme.StyleSecondary(equipment); UiTheme.StyleSecondary(refresh);
            add.Click += async (s, e) => await AddItemAsync();
            movement.Click += async (s, e) => await RecordMovementAsync();
            equipment.Click += async (s, e) => { using (var form = new EquipmentLoansForm()) form.ShowDialog(this); await LoadAsync(); };
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { add, movement, equipment, refresh });
            _grid.DataBindingComplete += (s, e) => ShapeColumns();
            _grid.SelectionChanged += (s, e) => UpdateMovementButton(movement);
            Controls.Add(_grid); Controls.Add(_status); Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Inventory", "Track consumable stock and reusable equipment, including availability and checkouts."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                _items = await _client.GetAsync<List<InventoryItem>>(_client.CompanyPath + "inventory-items");
                _users = new List<UserItem>
                {
                    new UserItem { UserId = CurrentSession.UserId, FullName = CurrentSession.Username }
                };
                _grid.DataSource = null;
                _grid.DataSource = _items;
                var lowStock = _items.FindAll(x => x.QuantityInStock <= x.ReorderLevel).Count;
                _status.Text = _items.Count + " item(s)  |  " + lowStock + " at or below reorder level";
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task AddItemAsync()
        {
            using (var form = new InventoryItemEditorForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "inventory-items", form.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void UpdateMovementButton(Button movement)
        {
            var item = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as InventoryItem;
            movement.Enabled = item != null;
            movement.Text = item != null && string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase)
                ? "Receive Equipment" : "Receive / Use Stock";
        }

        private void ShapeColumns()
        {
            if (_grid.Columns.Count == 0) return;
            foreach (var name in new[] { "InventoryItemId", "Description", "SKU", "UnitPrice", "IsActive" })
                if (_grid.Columns[name] != null) _grid.Columns[name].Visible = false;
            SetColumn("ItemName", "Item", 22);
            SetColumn("ItemType", "Type", 12);
            SetColumn("Category", "Category", 15);
            SetColumn("QuantityInStock", "Total", 9);
            SetColumn("AvailableQuantity", "Available", 10);
            SetColumn("BorrowedQuantity", "Borrowed", 10);
            SetColumn("DamagedOrMissingQuantity", "Damaged / Missing", 14);
            SetColumn("ReorderLevel", "Reorder at", 10);
        }

        private void SetColumn(string name, string header, float weight)
        {
            if (_grid.Columns[name] == null) return;
            _grid.Columns[name].HeaderText = header;
            _grid.Columns[name].FillWeight = weight;
        }

        private async Task RecordMovementAsync()
        {
            if (_grid.CurrentRow == null) { MessageBox.Show(this, "Select an item first.", "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (_users.Count == 0) { MessageBox.Show(this, "Create an active staff account before recording stock movements.", "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var item = _grid.CurrentRow.DataBoundItem as InventoryItem;
            using (var form = new InventoryMovementForm(item, _users))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "inventory-transactions", form.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

}
