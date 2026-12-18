using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class AssignTechnicianForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly int _serviceRequestId;
        private readonly ComboBox _technicians = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _remarks = new TextBox { Multiline = true };

        public AssignTechnicianForm(int serviceRequestId)
        {
            _serviceRequestId = serviceRequestId;
            _client = new ApiClient();
            _path = _client.CompanyPath;
            Text = "Assign Technician";
            Size = new Size(520, 310);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            UiTheme.StyleInput(_technicians);
            UiTheme.StyleInput(_remarks);

            Controls.Add(new Label { Text = "Technician", Location = new Point(30, 20), Size = new Size(430, 22) });
            _technicians.Location = new Point(30, 44); _technicians.Size = new Size(430, 25);
            Controls.Add(_technicians);
            Controls.Add(new Label { Text = "Remarks", Location = new Point(30, 82), Size = new Size(430, 22) });
            _remarks.Location = new Point(30, 106); _remarks.Size = new Size(430, 70);
            Controls.Add(_remarks);

            var save = new Button { Text = "Assign", DialogResult = DialogResult.None, Location = new Point(260, 220), Size = new Size(95, 36) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(365, 220), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save);
            UiTheme.StyleSecondary(cancel);
            Controls.Add(save); Controls.Add(cancel);
            AcceptButton = save; CancelButton = cancel;

            Shown += async (s, e) => await LoadAsync();
            save.Click += async (s, e) => await SaveAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                var technicians = await _client.GetAsync<List<TechnicianItem>>(_path + "technician-assignments/technicians");
                _technicians.DataSource = technicians;
                _technicians.DisplayMember = "FullName";
                _technicians.ValueMember = "UserId";
                if (technicians.Count == 0)
                    MessageBox.Show(this, "No active technician accounts are available.", "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task SaveAsync()
        {
            if (_technicians.SelectedValue == null)
            {
                MessageBox.Show(this, "Select a technician first.", "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                await _client.PostAsync(_path + "technician-assignments", new AssignTechnicianData
                {
                    ServiceRequestId = _serviceRequestId,
                    TechnicianId = (int)_technicians.SelectedValue,
                    Remarks = _remarks.Text.Trim()
                });
                MessageBox.Show(this, "Technician assigned successfully.", "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception error)
            {
                DialogResult = DialogResult.None;
                MessageBox.Show(this, error.Message, "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
