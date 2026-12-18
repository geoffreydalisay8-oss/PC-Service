using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class LoyaltyEnrollmentForm : Form
    {
        private readonly ComboBox _customers = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        public int CustomerId { get; private set; }

        public LoyaltyEnrollmentForm(List<CustomerItem> customers)
        {
            Text = "Enroll Customer"; Size = new Size(520, 200); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(new Label { Text = "Select customer", Location = new Point(28, 20), Size = new Size(440, 22) });
            _customers.DataSource = customers; _customers.DisplayMember = "FullName"; _customers.ValueMember = "CustomerId";
            _customers.Location = new Point(28, 46); _customers.Size = new Size(440, 28); UiTheme.StyleInput(_customers); Controls.Add(_customers);
            var enroll = new Button { Text = "Enroll", Location = new Point(270, 105), Size = new Size(90, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(370, 105), Size = new Size(90, 36) };
            UiTheme.StylePrimary(enroll); UiTheme.StyleSecondary(cancel);
            enroll.Click += (s, e) => { if (_customers.SelectedValue != null) { CustomerId = (int)_customers.SelectedValue; DialogResult = DialogResult.OK; Close(); } };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(enroll); Controls.Add(cancel); AcceptButton = enroll; CancelButton = cancel;
        }
    }
}
