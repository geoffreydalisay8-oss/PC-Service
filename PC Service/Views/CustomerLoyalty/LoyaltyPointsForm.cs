using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class LoyaltyPointsForm : Form
    {
        private readonly ComboBox _operator = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _points = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly CustomerLoyaltyItem _account;
        private readonly string _type;
        public LoyaltyTransactionData Data { get; private set; }

        public LoyaltyPointsForm(CustomerLoyaltyItem account, List<UserItem> users, string type)
        {
            _account = account; _type = type;
            Text = type + " Points - " + account.CustomerName; Size = new Size(520, 300); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(new Label { Text = "Recorded by", Location = new Point(30, 18), Size = new Size(430, 20) });
            _operator.DataSource = users; _operator.DisplayMember = "FullName"; _operator.ValueMember = "UserId"; _operator.Location = new Point(30, 40); _operator.Size = new Size(430, 28); UiTheme.StyleInput(_operator); Controls.Add(_operator);
            SimpleServiceForm.AddField(this, "Points", _points, 82);
            SimpleServiceForm.AddField(this, "Description", _description, 128);
            var save = new Button { Text = type, Location = new Point(270, 210), Size = new Size(90, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(370, 210), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
        }

        private void Save()
        {
            int points;
            if (!int.TryParse(_points.Text, out points) || points <= 0 || _operator.SelectedValue == null)
            { MessageBox.Show(this, "Select an operator and enter positive points.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new LoyaltyTransactionData { CustomerLoyaltyId = _account.CustomerLoyaltyId, PerformedByUserId = (int)_operator.SelectedValue, Points = points, TransactionType = _type, Description = _description.Text.Trim() };
            DialogResult = DialogResult.OK; Close();
        }
    }

}
