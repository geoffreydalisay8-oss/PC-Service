using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class UserManagementForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        public UserManagementForm()
        {
            _client = new ApiClient(); Text = "Manage Users"; Size = new Size(1000, 650); StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var add = new Button { Text = "+ Add Account", Size = new Size(125, 34) };
            var edit = new Button { Text = "Edit selected", Size = new Size(120, 34) };
            var active = new Button { Text = "Activate / Deactivate", Size = new Size(160, 34) };
            var reset = new Button { Text = "Reset password", Size = new Size(125, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(90, 34) };
            UiTheme.StylePrimary(add); UiTheme.StyleSecondary(edit); UiTheme.StyleSecondary(active);
            UiTheme.StyleSecondary(reset); UiTheme.StyleSecondary(refresh);
            add.Click += async (s, e) => await CreateUserAsync();
            edit.Click += async (s, e) => await EditUserAsync();
            active.Click += async (s, e) => await ToggleUserAsync();
            reset.Click += async (s, e) => await ResetPasswordAsync();
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { add, edit, active, reset, refresh });
            Controls.Add(_grid); _grid.Dock = DockStyle.Fill; Controls.Add(toolbar);
            var description = CurrentSession.Role == UserRole.SuperAdmin
                ? "Create and maintain Admin accounts."
                : CurrentSession.Role == UserRole.Admin
                    ? "Create and maintain Manager accounts and branch assignments."
                    : "Create and maintain Staff and Technician accounts and branch assignments.";
            Controls.Add(UiTheme.CreatePageHeader("Manage Accounts", description));
            Shown += async (s, e) => await LoadAsync(); FormClosed += (s, e) => _client.Dispose();
        }
        private async Task LoadAsync()
        {
            try { _grid.DataSource = await _client.GetAsync<List<UserItem>>(_client.CompanyPath + "users"); }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Users", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
        private async Task ToggleUserAsync()
        {
            var user = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as UserItem;
            if (user == null) { MessageBox.Show(this, "Select an account first.", "Users", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var action = user.IsActive ? "deactivate" : "activate";
            if (MessageBox.Show(this, "Are you sure you want to " + action + " " + user.Username + "?", "Confirm Account Change", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                await _client.PutAsync(_client.CompanyPath + "users/" + user.UserId + "/active", new SetUserActiveData { IsActive = !user.IsActive });
                await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Users", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task EditUserAsync()
        {
            var user = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as UserItem;
            if (user == null)
            {
                MessageBox.Show(this, "Select an account first.", "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var roles = await _client.GetAsync<List<RoleItem>>(_client.CompanyPath + "users/roles");
                var branches = CurrentSession.Role == UserRole.SuperAdmin
                    ? new List<BranchItem>()
                    : await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches");
                using (var form = new UserAccountEditorForm(roles, branches, user))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    await _client.PutAsync(_client.CompanyPath + "users/" + user.UserId,
                        new UpdateUserData
                        {
                            FullName = form.Data.FullName,
                            Email = form.Data.Email,
                            RoleId = form.Data.RoleId,
                            BranchId = form.Data.BranchId
                        });
                }
                await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ResetPasswordAsync()
        {
            var user = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as UserItem;
            if (user == null)
            {
                MessageBox.Show(this, "Select an account first.", "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var form = new PasswordResetForm(user.Username))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PutAsync(_client.CompanyPath + "users/" + user.UserId + "/password",
                        new ResetUserPasswordData { Password = form.Password });
                    MessageBox.Show(this, "Password reset successfully.", "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task CreateUserAsync()
        {
            try
            {
                var roles = await _client.GetAsync<List<RoleItem>>(_client.CompanyPath + "users/roles");
                var branches = CurrentSession.Role == UserRole.SuperAdmin
                    ? new List<BranchItem>()
                    : await _client.GetAsync<List<BranchItem>>(_client.CompanyPath + "branches");
                if (roles.Count == 0) { MessageBox.Show(this, "Create roles in the tenant database before creating accounts.", "Users", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                using (var form = new UserAccountEditorForm(roles, branches))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    await _client.PostAsync(_client.CompanyPath + "users", form.Data);
                }
                await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Users", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

}
