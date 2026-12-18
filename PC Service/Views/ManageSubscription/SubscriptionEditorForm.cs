using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class SubscriptionEditorForm : Form
    {
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _price = new TextBox();
        private readonly NumericUpDown _months = new NumericUpDown();
        private readonly ComboBox _status = new ComboBox();
        private readonly SubscriptionItem _existing;
        public SubscriptionItem Data { get; private set; }

        public SubscriptionEditorForm(SubscriptionItem existing = null)
        {
            _existing = existing;
            bool isEdit = existing != null;
            Text = isEdit ? "Edit Subscription Plan" : "Add Subscription Plan";
            Size = new Size(520, 315);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            UiTheme.ApplyForm(this);

            SimpleServiceForm.AddField(this, "Plan name", _name, 20);
            SimpleServiceForm.AddField(this, "Price", _price, 70);

            Controls.Add(new Label { Text = "Duration (months)", Location = new Point(30, 122), Size = new Size(200, 20) });
            _months.Location = new Point(30, 144);
            _months.Size = new Size(200, 28);
            _months.Minimum = 1;
            _months.Maximum = 120;
            _months.Value = 12;
            Controls.Add(_months);

            Controls.Add(new Label { Text = "Status", Location = new Point(260, 122), Size = new Size(200, 20) });
            _status.DropDownStyle = ComboBoxStyle.DropDownList;
            _status.Items.AddRange(new object[] { "Active", "Inactive" });
            _status.Location = new Point(260, 144); _status.Size = new Size(200, 28);
            _status.SelectedIndex = 0;
            Controls.Add(_status);

            if (isEdit)
            {
                _name.Text = existing.PlanName;
                _price.Text = existing.Price.ToString("0.00", CultureInfo.InvariantCulture);
                int months = ((existing.EndDate.Year - existing.StartDate.Year) * 12) + (existing.EndDate.Month - existing.StartDate.Month);
                if (months < 1 || months > 120) months = 12;
                _months.Value = months;
                _status.SelectedItem = string.Equals(existing.Status, "Active", StringComparison.OrdinalIgnoreCase) ? "Active" : "Inactive";
            }

            var save = new Button { Text = isEdit ? "Save Changes" : "Save Plan", Location = new Point(255, 210), Size = new Size(110, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(375, 210), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save();
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel);
        }

        private void Save()
        {
            decimal price;
            if (string.IsNullOrWhiteSpace(_name.Text) || !decimal.TryParse(_price.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out price) || price < 0)
            {
                MessageBox.Show(this, "Enter a plan name and a non-negative price.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var startDate = DateTime.Today;
            var endDate = startDate.AddMonths((int)_months.Value);
            Data = new SubscriptionItem
            {
                SubscriptionId = _existing != null ? _existing.SubscriptionId : 0,
                PlanName = _name.Text.Trim(),
                Price = price,
                StartDate = startDate,
                EndDate = endDate,
                Status = string.IsNullOrWhiteSpace(_status.Text) ? "Active" : _status.Text
            };
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
