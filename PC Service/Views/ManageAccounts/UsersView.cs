using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Controllers;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Views.Screens
{
    public class UsersView : ScreenBase
    {
        private readonly UserRole _role;
        private readonly UsersController _controller = new UsersController();
        private readonly StatCardTile _statTotal;
        private readonly StatCardTile _statActive;
        private readonly StatCardTile _statRevenue;
        private readonly StatCardTile _statExpiring;
        private readonly FilterBar _filterBar;
        private readonly StyledGrid _grid = new StyledGrid();
        private readonly EmptyState _empty;
        private readonly ListFooter _footer = new ListFooter();
        private readonly Button _btnEdit;
        private readonly Button _btnToggle;
        private readonly Button _btnReset;
        private readonly Button _btnRenew;
        private readonly Button _btnChangePlan;
        private readonly Button _btnHistory;
        private readonly Button _btnBi;
        private readonly Panel _unassignedBanner;
        private readonly Label _unassignedLabel;

        public UsersView(UserRole role)
        {
            _role = role;
            string title = role == UserRole.SuperAdmin ? "Admin accounts"
                : role == UserRole.Admin ? "Manager accounts"
                : "Staff and technicians";
            string subtitle = role == UserRole.SuperAdmin ? "Manage business admins, plans & renewals."
                : role == UserRole.Admin ? "Create and manage branch manager accounts."
                : "Create and manage front-desk staff and repair technician accounts.";

            PageHeader header;
            if (role == UserRole.SuperAdmin)
            {
                header = new PageHeader(title, subtitle, "+ Onboard business", async (s, e) => await OnboardBusinessAsync());
                _btnRenew = header.AddSecondaryAction("Renew", async (s, e) => await RenewBusinessAsync());
                _btnChangePlan = header.AddSecondaryAction("Change plan", async (s, e) => await ChangePlanAsync());
                _btnToggle = header.AddSecondaryAction("Suspend", async (s, e) => await ToggleActiveAsync());
                _btnEdit = header.AddSecondaryAction("Edit", async (s, e) => await EditAsync());
                _btnReset = header.AddSecondaryAction("Reset pw", async (s, e) => await ResetPasswordAsync());
                _btnHistory = header.AddSecondaryAction("History", async (s, e) => await ShowHistoryAsync());
                _btnBi = header.AddSecondaryAction("BI Overview", async (s, e) => await ShowMasterBiAsync());
            }
            else
            {
                header = new PageHeader(title, subtitle, "+ Add account", async (s, e) => await CreateAsync());
                _btnEdit = header.AddSecondaryAction("Edit", async (s, e) => await EditAsync());
                _btnToggle = header.AddSecondaryAction("Activate / deactivate", async (s, e) => await ToggleActiveAsync());
                _btnReset = header.AddSecondaryAction("Reset password", async (s, e) => await ResetPasswordAsync());
            }

            _unassignedBanner = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = Theme.PillPendingBg, Padding = new Padding(Theme.Space4, 0, Theme.Space4, 0), Visible = false };
            _unassignedLabel = new Label { Dock = DockStyle.Fill, ForeColor = Theme.PillPendingFg, Font = Theme.SmallBoldFont, TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
            _unassignedBanner.Controls.Add(_unassignedLabel);

            var stats = new StatCardRow();
            _statTotal = stats.AddCard(role == UserRole.SuperAdmin ? "Total businesses" : "Total accounts", "0", Theme.Accent);
            _statActive = stats.AddCard("Active", "0", Theme.Success);
            if (role == UserRole.SuperAdmin)
            {
                _statRevenue = stats.AddCard("Active revenue", "\u20B10.00", Theme.PillProgressFg);
                _statExpiring = stats.AddCard("Expiring soon", "0", Theme.Warning);
            }

            _filterBar = new FilterBar("Search name, username, email, role...", new[] { "All", "Active", "Inactive" });
            _filterBar.SearchChanged += (s, e) => BindFiltered();
            _filterBar.StatusFilterChanged += (s, e) => BindFiltered();
            _statTotal.SetClickAction((s, e) => _filterBar.SelectChip("All", true));
            _statActive.SetClickAction((s, e) => _filterBar.SelectChip("Active", true));

            _empty = new EmptyState("\u263A", "No accounts found", "Add an account to grant access to the workspace.", "Add account", async (s, e) => await CreateAsync());
            _empty.Visible = false;

            _grid.SelectionChanged += (s, e) => UpdateSelectionState();
            _grid.CellDoubleClick += async (s, e) => { if (e.RowIndex >= 0) await EditAsync(); };

            var card = new SurfaceCard();
            card.Controls.Add(_empty);
            card.Controls.Add(_grid);
            card.Controls.Add(_footer);

            Controls.Add(card);
            Controls.Add(_filterBar);
            Controls.Add(stats);
            Controls.Add(_unassignedBanner);
            Controls.Add(header);

            UpdateSelectionState();
            Disposed += (s, e) => _controller.Dispose();
        }

        public override async Task LoadScreenAsync()
        {
            try
            {
                if (_role == UserRole.SuperAdmin)
                {
                    var tenants = await _controller.LoadTenantAdminsAsync();
                    _statTotal.ValueText = tenants.Count.ToString();
                    _statActive.ValueText = tenants.Count(x => x.IsActive && !string.Equals(x.SubscriptionStatus, "Expired", StringComparison.OrdinalIgnoreCase)).ToString();
                    try
                    {
                        var bi = await _controller.LoadMasterBiAsync();
                        if (bi != null)
                        {
                            if (_statRevenue != null) _statRevenue.ValueText = Theme.FormatCompactCurrency(bi.ActiveSubscriptionRevenue);
                            if (_statExpiring != null) _statExpiring.ValueText = bi.ExpiringSoonCount.ToString();
                        }
                    }
                    catch { }
                    BindFiltered();
                    return;
                }

                var items = await _controller.LoadAsync();
                _statTotal.ValueText = items.Count.ToString();
                _statActive.ValueText = items.Count(x => x.IsActive).ToString();

                if (_role == UserRole.Admin)
                {
                    try
                    {
                        var branches = await _controller.LoadBranchesAsync() ?? new List<BranchItem>();
                        var unassigned = branches.Where(b => b.IsActive && !items.Any(u => u.IsActive && u.BranchId == b.BranchId && string.Equals(u.RoleName, "Manager", StringComparison.OrdinalIgnoreCase))).ToList();
                        _unassignedBanner.Visible = unassigned.Count > 0;
                        if (unassigned.Count > 0)
                            _unassignedLabel.Text = "Warning: " + unassigned.Count + " active branch(es) have no assigned manager: " + string.Join(", ", unassigned.Select(b => b.BranchName));
                    }
                    catch { _unassignedBanner.Visible = false; }
                }
                BindFiltered();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void BindFiltered()
        {
            if (_role == UserRole.SuperAdmin)
            {
                var tenantRows = _controller.FilterTenantAdmins(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x => new
                {
                    Source = x,
                    Business = x.CompanyName,
                    Admin = x.FullName,
                    Username = x.Username,
                    Plan = x.PlanName,
                    Expires = x.EndDate.HasValue ? x.EndDate.Value.ToString("MMM d, yyyy") : "\u2014",
                    Status = !x.IsActive ? "Suspended" : (string.Equals(x.SubscriptionStatus, "Expired", StringComparison.OrdinalIgnoreCase) ? "Expired" : "Active")
                }).ToList();

                _grid.DataSource = null;
                _grid.DataSource = tenantRows;
                if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
                _grid.Visible = tenantRows.Count > 0;
                _empty.Visible = tenantRows.Count == 0;
                UpdateSelectionState();
                return;
            }

            var rows = _controller.Filter(_filterBar.SearchQuery, _filterBar.SelectedStatus).Select(x => new
            {
                Source = x,
                Name = x.FullName,
                Username = x.Username,
                Email = x.Email,
                Role = x.RoleName,
                Branch = string.IsNullOrWhiteSpace(x.BranchName) ? "\u2014" : x.BranchName,
                Status = x.IsActive ? "Active" : "Inactive"
            }).ToList();

            _grid.DataSource = null;
            _grid.DataSource = rows;
            if (_grid.Columns["Source"] != null) _grid.Columns["Source"].Visible = false;
            _grid.Visible = rows.Count > 0;
            _empty.Visible = rows.Count == 0;
            UpdateSelectionState();
        }

        private TenantAdminOverviewItem SelectedTenantAdmin
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as TenantAdminOverviewItem;
            }
        }

        private UserItem SelectedUser
        {
            get
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.DataBoundItem == null) return null;
                var prop = _grid.CurrentRow.DataBoundItem.GetType().GetProperty("Source");
                return prop == null ? null : prop.GetValue(_grid.CurrentRow.DataBoundItem, null) as UserItem;
            }
        }

        private void UpdateSelectionState()
        {
            if (_role == UserRole.SuperAdmin)
            {
                var t = SelectedTenantAdmin;
                bool hasT = t != null;
                if (_btnRenew != null) _btnRenew.Enabled = hasT;
                if (_btnChangePlan != null) _btnChangePlan.Enabled = hasT;
                if (_btnHistory != null) _btnHistory.Enabled = hasT;
                _btnEdit.Enabled = hasT && t.UserId > 0;
                _btnToggle.Enabled = hasT && t.UserId > 0;
                _btnToggle.Text = hasT && !t.IsActive ? "Reinstate" : "Suspend";
                _btnReset.Enabled = hasT && t.UserId > 0;
                _footer.UpdateCounts(_grid.Rows.Count, _controller.TenantAdmins.Count, hasT ? 1 : 0);
                return;
            }

            bool has = SelectedUser != null;
            _btnEdit.Enabled = has;
            _btnToggle.Enabled = has;
            _btnReset.Enabled = has;
            _footer.UpdateCounts(_grid.Rows.Count, _controller.Items.Count, has ? 1 : 0);
        }

        private async Task CreateAsync()
        {
            try
            {
                var roles = await _controller.LoadRolesAsync() ?? new List<RoleItem>();
                var branches = _role == UserRole.SuperAdmin ? new List<BranchItem>() : (await _controller.LoadBranchesAsync() ?? new List<BranchItem>());
                using (var dlg = new UserAccountEditorForm(roles, branches))
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    await _controller.CreateAsync(dlg.Data);
                    await LoadScreenAsync();
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task EditAsync()
        {
            if (_role == UserRole.SuperAdmin)
            {
                var t = SelectedTenantAdmin;
                if (t == null || t.UserId <= 0) return;
                try
                {
                    var roles = new List<RoleItem> { new RoleItem { RoleId = 2, RoleName = "Admin" } };
                    var existing = new UserItem { UserId = t.UserId, FullName = t.FullName, Username = t.Username, Email = t.Email, RoleId = 2, RoleName = "Admin", IsActive = t.IsActive };
                    using (var dlg = new UserAccountEditorForm(roles, new List<BranchItem>(), existing, t.CompanyName))
                    {
                        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                        await _controller.UpdateTenantAdminAsync(t.CompanyId, t.UserId, new
                        {
                            CompanyName = dlg.CompanyName,
                            FullName = dlg.Data.FullName,
                            Username = dlg.Data.Username,
                            Email = dlg.Data.Email,
                            Password = string.IsNullOrWhiteSpace(dlg.Data.Password) ? null : dlg.Data.Password
                        });
                        await LoadScreenAsync();
                        ToastNotification.Show(FindForm(), "Business & admin details updated.");
                    }
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                return;
            }

            var user = SelectedUser;
            if (user == null) return;
            try
            {
                var roles = await _controller.LoadRolesAsync() ?? new List<RoleItem>();
                var branches = _role == UserRole.SuperAdmin ? new List<BranchItem>() : (await _controller.LoadBranchesAsync() ?? new List<BranchItem>());
                using (var dlg = new UserAccountEditorForm(roles, branches, user))
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    await _controller.UpdateAsync(user.UserId, new UpdateUserData
                    {
                        FullName = dlg.Data.FullName,
                        Username = dlg.Data.Username,
                        Password = string.IsNullOrWhiteSpace(dlg.Data.Password) ? null : dlg.Data.Password,
                        Email = dlg.Data.Email,
                        RoleId = dlg.Data.RoleId,
                        BranchId = dlg.Data.BranchId
                    });
                    await LoadScreenAsync();
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ToggleActiveAsync()
        {
            if (_role == UserRole.SuperAdmin)
            {
                var t = SelectedTenantAdmin;
                if (t == null || t.UserId <= 0) return;
                var tenantAction = t.IsActive ? "Suspend" : "Reinstate";
                var tenantReason = PromptRetentionReason(tenantAction + " business & admin — " + t.CompanyName, t.IsActive);
                if (tenantReason == null) return;
                try
                {
                    await _controller.SetTenantAdminActiveAsync(t.CompanyId, t.UserId, !t.IsActive, tenantReason);
                    MessageBox.Show(FindForm(),
                        "Business '" + t.CompanyName + "' (" + t.Username + ") has been " + (t.IsActive ? "suspended" : "reinstated") + ".\r\nReason: " + tenantReason,
                        "Account retention", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadScreenAsync();
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                return;
            }

            var user = SelectedUser;
            if (user == null) return;
            var action = user.IsActive ? "Deactivate" : "Reactivate";
            var reason = PromptRetentionReason(action + " account — " + user.Username, user.IsActive);
            if (reason == null) return;
            try
            {
                await _controller.SetActiveAsync(user.UserId, !user.IsActive, reason);
                MessageBox.Show(FindForm(),
                    "Account '" + user.Username + "' has been " + (user.IsActive ? "deactivated (retained for audit)" : "reactivated") + ".\r\nReason: " + reason,
                    "Account retention",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                await LoadScreenAsync();
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static string PromptRetentionReason(string title, bool isDeactivating)
        {
            using (var dlg = new Form
            {
                Text = title,
                Size = new System.Drawing.Size(440, 290),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboPreset = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new System.Drawing.Point(24, 44), Width = 376 };
                cboPreset.Items.AddRange(isDeactivating
                    ? new object[] { "Resigned / Left company", "Role or branch transfer", "Temporary leave", "Security / policy retention", "Other (specify below)" }
                    : new object[] { "Returned from leave", "Rehired / reinstated", "Role restored", "Other (specify below)" });
                cboPreset.SelectedIndex = 0;
                Theme.ApplyInput(cboPreset);

                var txtReason = new TextBox { Location = new System.Drawing.Point(24, 106), Size = new System.Drawing.Size(376, 72), Multiline = true, Text = cboPreset.Text };
                Theme.ApplyInput(txtReason);
                cboPreset.SelectedIndexChanged += (s, e) =>
                {
                    if (!cboPreset.Text.StartsWith("Other", StringComparison.OrdinalIgnoreCase))
                        txtReason.Text = cboPreset.Text;
                    else
                        txtReason.Clear();
                };

                var ok = new Button { Text = "Confirm", Location = new System.Drawing.Point(210, 198), Size = new System.Drawing.Size(92, 36) };
                var cancel = new Button { Text = "Cancel", Location = new System.Drawing.Point(310, 198), Size = new System.Drawing.Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok);
                Theme.ApplyOutlineButton(cancel);

                ok.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtReason.Text))
                    {
                        MessageBox.Show(dlg, "A reason is required before changing account retention status.", "Reason required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        txtReason.Focus();
                        return;
                    }
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Retention reason category", Location = new System.Drawing.Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cboPreset,
                    new Label { Text = "Reason details (required)", Location = new System.Drawing.Point(24, 82), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    txtReason,
                    ok,
                    cancel
                });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog() == DialogResult.OK ? txtReason.Text.Trim() : null;
            }
        }

        private async Task ResetPasswordAsync()
        {
            if (_role == UserRole.SuperAdmin)
            {
                var t = SelectedTenantAdmin;
                if (t == null || t.UserId <= 0) return;
                using (var dlg = new PasswordResetForm(t.Username))
                {
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    try
                    {
                        await _controller.ResetTenantAdminPasswordAsync(t.CompanyId, t.UserId, dlg.Password);
                        MessageBox.Show(FindForm(), "Password reset successfully.", "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
                return;
            }

            var user = SelectedUser;
            if (user == null) return;
            using (var dlg = new PasswordResetForm(user.Username))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    await _controller.ResetPasswordAsync(user.UserId, dlg.Password);
                    MessageBox.Show(FindForm(), "Password reset successfully.", "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task ShowMasterBiAsync()
        {
            try
            {
                var bi = await _controller.LoadMasterBiAsync() ?? new MasterBiDto();
                using (var dlg = new Form
                {
                    Text = "Master Business Intelligence",
                    Size = new System.Drawing.Size(540, 380),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Theme.CardBg,
                    Font = Theme.BodyFont
                })
                {
                    var grid = new StyledGrid { Dock = DockStyle.Fill };
                    grid.DataSource = new[]
                    {
                        new { Metric = "Total Businesses", Value = bi.TotalBusinesses.ToString() },
                        new { Metric = "Active Subscriptions", Value = bi.ActiveBusinesses.ToString() },
                        new { Metric = "Suspended / Expired", Value = bi.SuspendedOrExpired.ToString() },
                        new { Metric = "Expiring Within 30 Days", Value = bi.ExpiringSoonCount.ToString() },
                        new { Metric = "Active Subscription Revenue", Value = bi.ActiveSubscriptionRevenue.ToString("C2") },
                        new { Metric = "Tenant A — Basic (Transactions & Data)", Value = bi.BasicCount.ToString() },
                        new { Metric = "Tenant B — Pro (+ BI & Actions)", Value = bi.ProCount.ToString() },
                        new { Metric = "Tenant C — Enterprise (+ Multi-Branching)", Value = bi.EnterpriseCount.ToString() }
                    };

                    var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new System.Windows.Forms.Padding(12, 8, 12, 8), BackColor = Theme.CardBg };
                    var btnClose = new Button { Text = "Close", Width = 90, Height = 34, Dock = DockStyle.Right, DialogResult = DialogResult.OK };
                    Theme.ApplyOutlineButton(btnClose);
                    footer.Controls.Add(btnClose);

                    var body = new Panel { Dock = DockStyle.Fill, Padding = new System.Windows.Forms.Padding(16) };
                    body.Controls.Add(grid);
                    dlg.Controls.Add(body);
                    dlg.Controls.Add(footer);
                    dlg.AcceptButton = btnClose;
                    dlg.ShowDialog(FindForm());
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Master BI", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task ShowHistoryAsync()
        {
            var t = SelectedTenantAdmin;
            if (t == null) return;
            try
            {
                var logs = await _controller.LoadTenantAuditLogsAsync(t.CompanyId) ?? new List<TenantAuditLogItem>();
                using (var dlg = new Form
                {
                    Text = "Audit History — " + t.CompanyName,
                    Size = new System.Drawing.Size(780, 480),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Theme.CardBg,
                    Font = Theme.BodyFont
                })
                {
                    var grid = new StyledGrid { Dock = DockStyle.Fill };
                    grid.DataSource = logs.Select(l => new
                    {
                        Date = l.CreatedAt.ToLocalTime().ToString("MMM d, yyyy h:mm tt"),
                        l.Action,
                        l.Details,
                        By = l.PerformedBy
                    }).ToList();

                    var empty = new EmptyState("\u2630", "No history yet", "Actions like Onboard, Renew, Plan Change, Rename, Suspend, Reinstate, and Password Reset will appear here.");
                    empty.Visible = logs.Count == 0;
                    grid.Visible = logs.Count > 0;

                    var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(12, 8, 12, 8), BackColor = Theme.CardBg };
                    var btnClose = new Button { Text = "Close", Width = 90, Height = 34, Dock = DockStyle.Right, DialogResult = DialogResult.OK };
                    Theme.ApplyOutlineButton(btnClose);
                    footer.Controls.Add(btnClose);

                    var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
                    body.Controls.Add(empty);
                    body.Controls.Add(grid);
                    dlg.Controls.Add(body);
                    dlg.Controls.Add(footer);
                    dlg.AcceptButton = btnClose;
                    dlg.ShowDialog(FindForm());
                }
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "Audit History", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task<List<SubscriptionItem>> GetAvailablePlansAsync()
        {
            try
            {
                var plans = await _controller.LoadActivePlansAsync();
                if (plans != null && plans.Count > 0) return plans;
            }
            catch { }

            return new List<SubscriptionItem>
            {
                new SubscriptionItem { PlanName = "Basic Monthly", Price = 49m, Status = "Active" },
                new SubscriptionItem { PlanName = "Pro Multi-Branch", Price = 129m, Status = "Active" },
                new SubscriptionItem { PlanName = "Enterprise Annual", Price = 1999m, Status = "Active" }
            };
        }

        private async Task RenewBusinessAsync()
        {
            var t = SelectedTenantAdmin;
            if (t == null) return;

            using (var dlg = new Form
            {
                Text = "Renew subscription — " + t.CompanyName,
                Size = new System.Drawing.Size(420, 230),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboDuration = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new System.Drawing.Point(24, 68), Width = 356 };
                cboDuration.Items.AddRange(new object[] { "1 Year (+12 months)", "6 Months (+6 months)", "1 Month (+1 month)" });
                cboDuration.SelectedIndex = 0;
                Theme.ApplyInput(cboDuration);

                var btnOk = new Button { Text = "Renew", Location = new System.Drawing.Point(190, 132), Size = new System.Drawing.Size(92, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new System.Drawing.Point(290, 132), Size = new System.Drawing.Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnOk);
                Theme.ApplyOutlineButton(btnCancel);

                btnOk.Click += async (s, e) =>
                {
                    int months = cboDuration.SelectedIndex == 0 ? 12 : (cboDuration.SelectedIndex == 1 ? 6 : 1);
                    btnOk.Enabled = false;
                    try
                    {
                        await _controller.RenewSubscriptionAsync(t.CompanyId, months);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnOk.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Renew subscription", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                string currentInfo = "Current plan: " + t.PlanName + (t.EndDate.HasValue ? " (Expires " + t.EndDate.Value.ToString("MMM d, yyyy") + ")" : "");
                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = currentInfo, Location = new System.Drawing.Point(24, 20), Size = new System.Drawing.Size(356, 20), ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    new Label { Text = "Extension duration", Location = new System.Drawing.Point(24, 46), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cboDuration, btnOk, btnCancel
                });
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Subscription renewed for " + t.CompanyName + ".");
                }
            }
        }

        private async Task ChangePlanAsync()
        {
            var t = SelectedTenantAdmin;
            if (t == null) return;
            var plans = await GetAvailablePlansAsync();

            using (var dlg = new Form
            {
                Text = "Change plan — " + t.CompanyName,
                Size = new System.Drawing.Size(440, 260),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var cboPlan = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new System.Drawing.Point(24, 68), Width = 240 };
                foreach (var p in plans) cboPlan.Items.Add(p.PlanName);
                int matchIdx = plans.FindIndex(p => string.Equals(p.PlanName, t.PlanName, StringComparison.OrdinalIgnoreCase));
                cboPlan.SelectedIndex = matchIdx >= 0 ? matchIdx : 0;

                var numPrice = new NumericUpDown { Location = new System.Drawing.Point(276, 68), Width = 124, DecimalPlaces = 2, Minimum = 0, Maximum = 100000, Value = plans[cboPlan.SelectedIndex].Price };
                cboPlan.SelectedIndexChanged += (s, e) =>
                {
                    if (cboPlan.SelectedIndex >= 0 && cboPlan.SelectedIndex < plans.Count)
                        numPrice.Value = plans[cboPlan.SelectedIndex].Price;
                };
                Theme.ApplyInput(cboPlan);

                var btnSave = new Button { Text = "Apply plan", Location = new System.Drawing.Point(198, 160), Size = new System.Drawing.Size(104, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new System.Drawing.Point(310, 160), Size = new System.Drawing.Size(90, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnSave);
                Theme.ApplyOutlineButton(btnCancel);

                btnSave.Click += async (s, e) =>
                {
                    btnSave.Enabled = false;
                    try
                    {
                        var selectedPlan = cboPlan.SelectedIndex >= 0 && cboPlan.SelectedIndex < plans.Count ? plans[cboPlan.SelectedIndex] : null;
                        int planMonths = selectedPlan != null ? ((selectedPlan.EndDate.Year - selectedPlan.StartDate.Year) * 12) + (selectedPlan.EndDate.Month - selectedPlan.StartDate.Month) : 12;
                        if (planMonths < 1) planMonths = 12;
                        await _controller.ChangeSubscriptionPlanAsync(t.CompanyId, cboPlan.Text, numPrice.Value, planMonths);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnSave.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Change plan", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Current plan: " + t.PlanName, Location = new System.Drawing.Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    new Label { Text = "New subscription plan", Location = new System.Drawing.Point(24, 46), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    cboPlan,
                    new Label { Text = "Price", Location = new System.Drawing.Point(276, 46), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    numPrice,
                    new Label { Text = "Changing plan updates branch and user limits immediately.", Location = new System.Drawing.Point(24, 112), Size = new System.Drawing.Size(376, 24), ForeColor = Theme.TextSecondary, Font = Theme.SmallFont },
                    btnSave, btnCancel
                });
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    await LoadScreenAsync();
                    ToastNotification.Show(FindForm(), "Plan updated for " + t.CompanyName + ".");
                }
            }
        }

        private async Task OnboardBusinessAsync()
        {
            var plans = await GetAvailablePlansAsync();
            using (var dlg = new Form
            {
                Text = "Onboard new business (Create Tenant)",
                Size = new System.Drawing.Size(460, 495),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtCompany = new TextBox { Location = new System.Drawing.Point(24, 42), Width = 396 };
                var cboPlan = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new System.Drawing.Point(24, 102), Width = 250 };
                foreach (var p in plans) cboPlan.Items.Add(p.PlanName);
                cboPlan.SelectedIndex = plans.Count > 1 ? 1 : 0;
                var numPrice = new NumericUpDown { Location = new System.Drawing.Point(286, 102), Width = 134, DecimalPlaces = 2, Minimum = 0, Maximum = 100000, Value = plans[cboPlan.SelectedIndex].Price };
                cboPlan.SelectedIndexChanged += (s, e) =>
                {
                    if (cboPlan.SelectedIndex >= 0 && cboPlan.SelectedIndex < plans.Count)
                        numPrice.Value = plans[cboPlan.SelectedIndex].Price;
                };

                var txtFullName = new TextBox { Location = new System.Drawing.Point(24, 162), Width = 396 };
                var txtUsername = new TextBox { Location = new System.Drawing.Point(24, 222), Width = 190 };
                var txtEmail = new TextBox { Location = new System.Drawing.Point(228, 222), Width = 192 };
                var txtPassword = new TextBox { Location = new System.Drawing.Point(24, 282), Width = 396, UseSystemPasswordChar = true };

                foreach (Control c in new Control[] { txtCompany, cboPlan, txtFullName, txtUsername, txtEmail, txtPassword })
                    Theme.ApplyInput(c);

                var btnCreate = new Button { Text = "Create tenant & Admin", Location = new System.Drawing.Point(168, 396), Size = new System.Drawing.Size(158, 36) };
                var btnCancel = new Button { Text = "Cancel", Location = new System.Drawing.Point(334, 396), Size = new System.Drawing.Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(btnCreate);
                Theme.ApplyOutlineButton(btnCancel);

                btnCreate.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtCompany.Text) ||
                        string.IsNullOrWhiteSpace(txtFullName.Text) ||
                        string.IsNullOrWhiteSpace(txtUsername.Text) ||
                        string.IsNullOrWhiteSpace(txtPassword.Text))
                    {
                        MessageBox.Show(dlg, "Business name, admin full name, username, and password are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    btnCreate.Enabled = false;
                    try
                    {
                        var selectedPlan = cboPlan.SelectedIndex >= 0 && cboPlan.SelectedIndex < plans.Count ? plans[cboPlan.SelectedIndex] : null;
                        int planMonths = selectedPlan != null ? ((selectedPlan.EndDate.Year - selectedPlan.StartDate.Year) * 12) + (selectedPlan.EndDate.Month - selectedPlan.StartDate.Month) : 12;
                        if (planMonths < 1) planMonths = 12;
                        var res = await _controller.OnboardBusinessAsync(new
                        {
                            CompanyName = txtCompany.Text.Trim(),
                            CompanyCode = string.Empty,
                            PlanName = cboPlan.Text,
                            PlanPrice = numPrice.Value,
                            Months = planMonths,
                            AdminFullName = txtFullName.Text.Trim(),
                            AdminUsername = txtUsername.Text.Trim(),
                            AdminEmail = txtEmail.Text.Trim(),
                            AdminPassword = txtPassword.Text
                        });
                        MessageBox.Show(
                            dlg,
                            string.Format("Tenant created!\r\n\r\nBusiness: {0} (CompanyId: {1})\r\nDatabase: {2}\r\nAdmin Username: {3}\r\nSubscription: {4} (Active)",
                                res.CompanyName, res.CompanyId, res.DatabaseName, res.AdminUsername, cboPlan.Text),
                            "Tenant Onboarded",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex)
                    {
                        btnCreate.Enabled = true;
                        MessageBox.Show(dlg, ex.Message, "Onboard business", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Business name *", Location = new System.Drawing.Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtCompany,
                    new Label { Text = "Subscription plan *", Location = new System.Drawing.Point(24, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboPlan,
                    new Label { Text = "Price", Location = new System.Drawing.Point(286, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, numPrice,
                    new Label { Text = "Admin full name *", Location = new System.Drawing.Point(24, 140), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtFullName,
                    new Label { Text = "Admin username *", Location = new System.Drawing.Point(24, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtUsername,
                    new Label { Text = "Admin email", Location = new System.Drawing.Point(228, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtEmail,
                    new Label { Text = "Admin password * (min 6 chars)", Location = new System.Drawing.Point(24, 260), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtPassword,
                    new Label { Text = "Creates an isolated tenant database, activates subscription, and creates its Admin.", Location = new System.Drawing.Point(24, 326), Size = new System.Drawing.Size(396, 40), ForeColor = Theme.TextSecondary, Font = Theme.SmallFont },
                    btnCreate, btnCancel
                });
                dlg.AcceptButton = btnCreate;
                dlg.CancelButton = btnCancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    await LoadScreenAsync();
            }
        }

        public override void OnShortcutSearch() { _filterBar.FocusSearch(); }
        public override void OnShortcutPrimary() { _ = _role == UserRole.SuperAdmin ? OnboardBusinessAsync() : CreateAsync(); }
        public override void OnShortcutDetails() { _ = EditAsync(); }
    }

}
