using System;
using System.Drawing;
using System.Windows.Forms;
using PCServicesSystem.Controllers;

namespace PCServicesSystem
{
    public class SimpleServiceForm : Form
    {
        public ServiceTypeItem Data { get; private set; }
        public string SelectedDeviceType { get; private set; }
        private readonly TextBox _name = new TextBox();
        private readonly ComboBox _deviceType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        private readonly TextBox _description = new TextBox();
        private readonly TextBox _fee = new TextBox { Text = "0.00" };

        public SimpleServiceForm(ServiceTypeItem existing = null)
        {
            Text = existing == null ? "Add Service Type" : "Edit Service Type";
            Size = new Size(520, 380);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);

            _deviceType.Items.Add("All Devices");
            foreach (var dt in ServiceTypeMetaStore.GetAllDeviceTypes())
                _deviceType.Items.Add(dt);

            if (existing != null)
            {
                _name.Text = existing.ServiceName;
                _description.Text = existing.Description;
                _fee.Text = existing.ServiceFee.ToString("0.00");
                var meta = ServiceTypeMetaStore.Get(existing.ServiceTypeId);
                _deviceType.Text = string.IsNullOrWhiteSpace(meta.DeviceType) ? "All Devices" : meta.DeviceType;
            }
            else
            {
                _deviceType.SelectedIndex = 0;
            }

            AddField(this, "Service name", _name, 16);
            Controls.Add(new Label { Text = "Device type (choose or type a new device type)", Location = new Point(30, 72), Size = new Size(430, 22) });
            _deviceType.Location = new Point(30, 94);
            _deviceType.Size = new Size(430, 28);
            UiTheme.StyleInput(_deviceType);
            Controls.Add(_deviceType);

            AddField(this, "Description", _description, 132, true);
            AddField(this, "Fee (max $1,000,000.00)", _fee, 232);
            var save = new Button { Text = "Save", DialogResult = DialogResult.OK, Size = new Size(110, 38), Location = new Point(260, 290) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(110, 38), Location = new Point(380, 290) };
            UiTheme.StylePrimary(save);
            UiTheme.StyleSecondary(cancel);
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
            FormClosing += (s, e) =>
            {
                if (DialogResult != DialogResult.OK) return;
                decimal fee;
                string err;
                if (string.IsNullOrWhiteSpace(_name.Text))
                {
                    MessageBox.Show(this, "Please enter a service name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
                if (!Theme.ValidateMoney(_fee.Text, out fee, out err, 1000000m))
                {
                    MessageBox.Show(this, err, "Invalid fee", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                    return;
                }
                SelectedDeviceType = string.IsNullOrWhiteSpace(_deviceType.Text) ? "All Devices" : _deviceType.Text.Trim();
                Data = new ServiceTypeItem
                {
                    ServiceTypeId = existing == null ? 0 : existing.ServiceTypeId,
                    ServiceName = _name.Text.Trim(),
                    Description = _description.Text.Trim(),
                    ServiceFee = fee,
                    IsActive = existing == null || existing.IsActive
                };
            };
        }

        public static void AddField(Control parent, string text, TextBox box, int top, bool multiline = false)
        {
            parent.Controls.Add(new Label { Text = text, Location = new Point(30, top), Size = new Size(420, 22) });
            box.Location = new Point(30, top + 22);
            box.Size = new Size(430, multiline ? 70 : 25);
            box.Multiline = multiline;
            parent.Controls.Add(box);
        }
    }
}
