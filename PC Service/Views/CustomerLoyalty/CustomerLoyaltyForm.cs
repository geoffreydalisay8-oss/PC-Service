using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class CustomerLoyaltyForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly List<UserItem> _users;
        private List<CustomerLoyaltyItem> _accounts = new List<CustomerLoyaltyItem>();

        public CustomerLoyaltyForm()
        {
            _client = new ApiClient();
            _users = new List<UserItem>();
            Text = "Customer Loyalty";
            Size = new Size(1000, 650);
            StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var enroll = new Button { Text = "+ Enroll Customer", Size = new Size(145, 34) };
            var earn = new Button { Text = "Award Points", Size = new Size(125, 34) };
            var redeem = new Button { Text = "Redeem Points", Size = new Size(130, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(90, 34) };
            UiTheme.StylePrimary(enroll); UiTheme.StyleSecondary(earn); UiTheme.StyleSecondary(redeem); UiTheme.StyleSecondary(refresh);
            enroll.Click += async (s, e) => await EnrollCustomerAsync();
            earn.Click += async (s, e) => await ApplyPointsAsync("Earn");
            redeem.Click += async (s, e) => await ApplyPointsAsync("Redeem");
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { enroll, earn, redeem, refresh });
            Controls.Add(_grid); _grid.Dock = DockStyle.Fill;
            Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Customer Loyalty", "Award earned points or redeem balances; every change is recorded."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                _accounts = await _client.GetAsync<List<CustomerLoyaltyItem>>(_client.CompanyPath + "customer-loyalty");
                if (_users.Count == 0)
                    _users.Add(new UserItem { UserId = CurrentSession.UserId, FullName = CurrentSession.Username });
                _grid.DataSource = null; _grid.DataSource = _accounts;
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task EnrollCustomerAsync()
        {
            try
            {
                var customers = await _client.GetAsync<List<CustomerItem>>(_client.CompanyPath + "customers");
                var available = customers.FindAll(x => !_accounts.Exists(a => a.CustomerId == x.CustomerId));
                if (available.Count == 0) { MessageBox.Show(this, "All customers are already enrolled.", "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                using (var form = new LoyaltyEnrollmentForm(available))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    await _client.PostAsync(_client.CompanyPath + "customer-loyalty", new { CustomerId = form.CustomerId });
                }
                await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ApplyPointsAsync(string type)
        {
            if (_grid.CurrentRow == null) { MessageBox.Show(this, "Select a loyalty account first.", "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (_users.Count == 0) { MessageBox.Show(this, "Create an active staff account before recording points.", "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var account = _grid.CurrentRow.DataBoundItem as CustomerLoyaltyItem;
            using (var form = new LoyaltyPointsForm(account, _users, type))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "customer-loyalty/transactions", form.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Customer Loyalty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

}
