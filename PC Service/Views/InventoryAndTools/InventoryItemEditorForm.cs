using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class InventoryItemEditorForm : Form
    {
        private readonly TextBox _name = new TextBox();
        private readonly ComboBox _itemType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _category = new TextBox();
        private readonly TextBox _unitPrice = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly InventoryItem _existing;
        public CreateInventoryItemData Data { get; private set; }

        public InventoryItemEditorForm(InventoryItem existing = null)
        {
            _existing = existing;
            Text = existing == null ? "Add Inventory Item" : "Edit Inventory Item";
            ClientSize = new Size(510, 390);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            UiTheme.ApplyForm(this);

            SimpleServiceForm.AddField(this, "Item name", _name, 14);
            Controls.Add(new Label { Text = "Item type", Location = new Point(30, 72), Size = new Size(430, 20) });
            _itemType.Items.AddRange(new object[] { "Consumable", "Equipment" });
            _itemType.SelectedIndex = 0;
            _itemType.Location = new Point(30, 94);
            _itemType.Size = new Size(430, 28);
            UiTheme.StyleInput(_itemType);
            Controls.Add(_itemType);

            SimpleServiceForm.AddField(this, "Category", _category, 130);
            SimpleServiceForm.AddField(this, "Unit price", _unitPrice, 188);
            _unitPrice.Text = "0.00";
            SimpleServiceForm.AddField(this, "Description", _description, 246);

            if (existing != null)
            {
                _name.Text = existing.ItemName ?? string.Empty;
                _itemType.SelectedItem = string.Equals(existing.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase) ? "Equipment" : "Consumable";
                _category.Text = existing.Category ?? string.Empty;
                _unitPrice.Text = existing.UnitPrice.ToString("0.00", CultureInfo.InvariantCulture);
                _description.Text = existing.Description ?? string.Empty;
            }

            var note = new Label
            {
                Text = existing == null ? "Initial stock is recorded separately via 'Stock in / Issue'." : "Stock quantity is adjusted via 'Stock in / Issue'.",
                Location = new Point(30, 304),
                Size = new Size(440, 22),
                ForeColor = UiTheme.Muted
            };
            Controls.Add(note);

            var save = new Button { Text = existing == null ? "Save Item" : "Save Changes", Location = new Point(245, 336), Size = new Size(118, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(370, 336), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save);
            UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save();
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_category.Text))
            {
                MessageBox.Show(this, "Enter an item name and category.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            decimal unitPrice;
            if (!decimal.TryParse(_unitPrice.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out unitPrice) || unitPrice < 0m)
            {
                MessageBox.Show(this, "Enter a valid non-negative unit price.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Data = new CreateInventoryItemData
            {
                ItemName = _name.Text.Trim(),
                ItemType = _itemType.Text,
                Category = _category.Text.Trim(),
                Description = _description.Text.Trim(),
                SKU = _existing == null ? null : _existing.SKU,
                QuantityInStock = _existing == null ? 0 : _existing.QuantityInStock,
                ReorderLevel = _existing == null ? 5 : _existing.ReorderLevel,
                UnitPrice = unitPrice,
                IsActive = _existing == null || _existing.IsActive
            };
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
