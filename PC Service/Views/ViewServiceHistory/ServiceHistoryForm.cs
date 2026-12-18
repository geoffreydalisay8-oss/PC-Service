using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class ServiceHistoryForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();

        public ServiceHistoryForm()
        {
            _client = new ApiClient();
            Text = "View Service History";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            Controls.Add(_grid);
            _grid.Dock = DockStyle.Fill;
            Controls.Add(UiTheme.CreatePageHeader("Service History", "Recent work performed on customer service requests."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                var path = _client.CompanyPath + "reports/service-summary";
                if (CurrentSession.Role == UserRole.Technician) path += "?technicianId=" + CurrentSession.UserId;
                var summary = await _client.GetAsync<ServiceSummary>(path);
                _grid.DataSource = summary == null
                    ? new List<ServiceHistoryItem>()
                    : summary.RecentHistory ?? new List<ServiceHistoryItem>();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Service History", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

}
