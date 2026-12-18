using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class InventoryMovementForm : Form
    {
        private readonly ComboBox _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _user = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _quantity = new TextBox();
        private readonly TextBox _remarks = new TextBox();
        private readonly InventoryItem _item;
        public CreateInventoryTransactionData Data { get; private set; }

        public InventoryMovementForm(InventoryItem item, List<UserItem> users)
        {
            _item = item;
            Text = "Record Stock Movement"; Size = new Size(540, 330); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(new Label { Text = "Movement type", Location = new Point(30, 18), Size = new Size(430, 20) });
            if (string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase))
                _type.Items.Add("Received");
            else
                _type.Items.AddRange(new object[] { "Received", "Used" });
            _type.SelectedIndex = 0; _type.Location = new Point(30, 40); _type.Size = new Size(440, 28); UiTheme.StyleInput(_type); Controls.Add(_type);
            Controls.Add(new Label { Text = "Recorded by", Location = new Point(30, 78), Size = new Size(430, 20) });
            _user.DataSource = users; _user.DisplayMember = "FullName"; _user.ValueMember = "UserId"; _user.Location = new Point(30, 100); _user.Size = new Size(440, 28); UiTheme.StyleInput(_user); Controls.Add(_user);
            SimpleServiceForm.AddField(this, "Quantity", _quantity, 138);
            SimpleServiceForm.AddField(this, "Remarks", _remarks, 184);
            var save = new Button { Text = "Record", Location = new Point(270, 250), Size = new Size(95, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(375, 250), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            Text = "Stock Movement - " + item.ItemName;
        }

        private void Save()
        {
            int quantity;
            if (!int.TryParse(_quantity.Text, out quantity) || quantity <= 0 || _user.SelectedValue == null)
            { MessageBox.Show(this, "Select an operator and enter a positive quantity.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new CreateInventoryTransactionData { InventoryItemId = _item.InventoryItemId, PerformedByUserId = (int)_user.SelectedValue, TransactionType = _type.Text, Quantity = quantity, Remarks = _remarks.Text.Trim() };
            DialogResult = DialogResult.OK; Close();
        }
    }

}
