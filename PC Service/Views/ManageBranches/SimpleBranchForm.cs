using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class SimpleBranchForm : Form
    {
        public BranchItem Data { get; private set; }
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _address = new TextBox();
        private readonly TextBox _phone = new TextBox();
        public SimpleBranchForm(BranchItem existing = null)
        {
            Text = existing == null ? "Add Branch" : "Edit Branch"; Size = new Size(520, 350); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            if (existing != null) { _name.Text = existing.BranchName; _address.Text = existing.Address; _phone.Text = existing.ContactNumber; }
            SimpleServiceForm.AddField(this, "Branch name", _name, 20);
            SimpleServiceForm.AddField(this, "Address", _address, 80, true);
            SimpleServiceForm.AddField(this, "Contact number", _phone, 180);
            var save = new Button { Text = "Save", DialogResult = DialogResult.OK, Size = new Size(110, 38), Location = new Point(260, 270) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(110, 38), Location = new Point(380, 270) };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            FormClosing += (s, e) =>
            {
                if (DialogResult == DialogResult.OK && string.IsNullOrWhiteSpace(_name.Text)) { MessageBox.Show("Branch name is required."); e.Cancel = true; }
                else if (DialogResult == DialogResult.OK) Data = new BranchItem { BranchId = existing == null ? 0 : existing.BranchId, BranchName = _name.Text.Trim(), Address = _address.Text.Trim(), ContactNumber = _phone.Text.Trim(), IsActive = existing == null || existing.IsActive };
            };
        }
    }

}
