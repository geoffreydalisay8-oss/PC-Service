using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class SubscriptionTermsForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _subscriptions = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _terms = ServiceManagementForm.CreateGridForExternal();

        public SubscriptionTermsForm()
        {
            _client = new ApiClient();
            Text = "Subscriptions and Terms"; Size = new Size(1100, 700); StartPosition = FormStartPosition.CenterParent;
            var tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F) };
            var subPage = CreateTab("Subscriptions", _subscriptions, "Add Plan", AddSubscriptionAsync);
            var termsPage = CreateTab("Terms and Conditions", _terms, "Publish Version", AddTermsAsync);
            tabs.TabPages.Add(subPage); tabs.TabPages.Add(termsPage);
            Controls.Add(tabs);
            Controls.Add(UiTheme.CreatePageHeader("Subscriptions and Terms", "Create company plans and publish versioned terms with effective dates."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private TabPage CreateTab(string title, DataGridView grid, string addText, EventHandler handler)
        {
            var page = new TabPage(title);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(12, 7, 8, 4), BackColor = Color.White };
            var add = new Button { Text = "+ " + addText, Size = new Size(145, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(90, 34) };
            UiTheme.StylePrimary(add); UiTheme.StyleSecondary(refresh);
            add.Click += handler; refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { add, refresh });
            grid.Dock = DockStyle.Fill;
            page.Controls.Add(grid); page.Controls.Add(toolbar);
            return page;
        }

        private async Task LoadAsync()
        {
            try
            {
                _subscriptions.DataSource = await _client.GetAsync<List<SubscriptionItem>>("api/subscriptions");
                _terms.DataSource = await _client.GetAsync<List<TermsItem>>("api/terms-and-conditions");
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Subscriptions and Terms", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async void AddSubscriptionAsync(object sender, EventArgs e)
        {
            using (var form = new SubscriptionEditorForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync("api/subscriptions", form.Data); await LoadAsync(); }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Subscription", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async void AddTermsAsync(object sender, EventArgs e)
        {
            using (var form = new TermsEditorForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync("api/terms-and-conditions", form.Data); await LoadAsync(); }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Terms and Conditions", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

}
