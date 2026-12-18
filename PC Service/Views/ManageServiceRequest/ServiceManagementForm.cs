using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class ServiceManagementForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly DataGridView _services = CreateGridForExternal();
        private readonly DataGridView _branches = CreateGridForExternal();
        private readonly Label _status = new Label();
        private readonly bool _showServices;
        private readonly bool _showBranches;

        public ServiceManagementForm(bool showServices = true, bool showBranches = true)
        {
            _showServices = showServices;
            _showBranches = showBranches;
            _client = new ApiClient();
            _path = _client.CompanyPath;
            Text = _showServices ? "Manage Service Types" : "Manage Branches";
            Size = new Size(1100, 700);
            MinimumSize = new Size(900, 600);
            BackColor = Color.FromArgb(238, 242, 248);

            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 10), Font = new Font("Segoe UI", 10F, FontStyle.Regular) };
            if (_showServices)
            {
                var servicePage = new TabPage("Service Types");
                servicePage.Controls.Add(CreateToolbar(AddServiceAsync, EditServiceAsync, RefreshAsync, _services));
                tabs.TabPages.Add(servicePage);
            }
            if (_showBranches)
            {
                var branchPage = new TabPage("Branches");
                branchPage.Controls.Add(CreateToolbar(AddBranchAsync, EditBranchAsync, RefreshAsync, _branches));
                tabs.TabPages.Add(branchPage);
            }

            _status.Dock = DockStyle.Bottom;
            _status.Height = 30;
            _status.Padding = new Padding(14, 8, 0, 0);
            _status.Font = new Font("Segoe UI", 9F);
            _status.ForeColor = UiTheme.Muted;
            Controls.Add(tabs);
            Controls.Add(_status);
            Controls.Add(UiTheme.CreatePageHeader(Text, _showServices ? "Maintain the service catalogue and pricing." : "Manage service locations for this company."));
            Shown += async (s, e) => await RefreshAsync(s, e);
            FormClosed += (s, e) => _client.Dispose();
        }

        private static Panel CreateToolbar(EventHandler add, EventHandler edit, Func<object, EventArgs, Task> refresh, DataGridView grid)
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
            var panel = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.White };
            var addButton = new Button { Text = "+  Add", Size = new Size(110, 36), Location = new Point(12, 10), FlatStyle = FlatStyle.Flat, BackColor = UiTheme.Blue, ForeColor = Color.White };
            UiTheme.StylePrimary(addButton);
            addButton.Click += add;
            var editButton = new Button { Text = "Edit selected", Size = new Size(120, 36), Location = new Point(132, 10), FlatStyle = FlatStyle.Flat, BackColor = Color.White };
            UiTheme.StyleSecondary(editButton);
            editButton.Click += edit;
            var refreshButton = new Button { Text = "Refresh", Size = new Size(100, 36), Location = new Point(260, 10), FlatStyle = FlatStyle.Flat, BackColor = Color.White };
            UiTheme.StyleSecondary(refreshButton);
            refreshButton.Click += async (s, e) => await refresh(s, e);
            panel.Controls.Add(addButton);
            panel.Controls.Add(editButton);
            panel.Controls.Add(refreshButton);
            grid.Dock = DockStyle.Fill;
            page.Controls.Add(grid);
            page.Controls.Add(panel);
            return page;
        }

        private async Task RefreshAsync(object sender, EventArgs e)
        {
            try
            {
                int serviceCount = 0;
                int branchCount = 0;
                if (_showServices)
                {
                    var services = await _client.GetAsync<List<ServiceTypeItem>>(_path + "service-types");
                    _services.DataSource = services;
                    serviceCount = services.Count;
                }
                if (_showBranches)
                {
                    var branches = await _client.GetAsync<List<BranchItem>>(_path + "branches");
                    _branches.DataSource = branches;
                    branchCount = branches.Count;
                }
                _status.Text = (_showServices ? serviceCount + " service type(s)." : "") +
                    (_showBranches ? " " + branchCount + " branch(es)." : "").Trim();
            }
            catch (Exception error) { _status.Text = "Unable to load data."; ShowError(error); }
        }

        private async void AddServiceAsync(object sender, EventArgs e)
        {
            using (var form = new SimpleServiceForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync(_path + "service-types", form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void AddBranchAsync(object sender, EventArgs e)
        {
            using (var form = new SimpleBranchForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync(_path + "branches", form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void EditServiceAsync(object sender, EventArgs e)
        {
            var item = _services.CurrentRow == null ? null : _services.CurrentRow.DataBoundItem as ServiceTypeItem;
            if (item == null) { MessageBox.Show(this, "Select a service type first.", "Services", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new SimpleServiceForm(item))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PutAsync(_path + "service-types/" + item.ServiceTypeId, form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void EditBranchAsync(object sender, EventArgs e)
        {
            var item = _branches.CurrentRow == null ? null : _branches.CurrentRow.DataBoundItem as BranchItem;
            if (item == null) { MessageBox.Show(this, "Select a branch first.", "Branches", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new SimpleBranchForm(item))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PutAsync(_path + "branches/" + item.BranchId, form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private void ShowError(Exception error)
        {
            MessageBox.Show(this, error.Message, "Service and Branch Management", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static DataGridView CreateGridForExternal()
        {
            var grid = new DataGridView();
            UiTheme.StyleGrid(grid);
            return grid;
        }
    }

}
