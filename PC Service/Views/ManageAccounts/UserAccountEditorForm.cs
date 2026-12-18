using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class UserAccountEditorForm : Form
    {
        private readonly UserItem _existing;
        private readonly TextBox _companyName = new TextBox();
        private readonly TextBox _fullName = new TextBox();
        private readonly TextBox _username = new TextBox();
        private readonly TextBox _password = new TextBox { UseSystemPasswordChar = true };
        private readonly TextBox _email = new TextBox();
        private readonly ComboBox _role = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _branch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        public CreateUserData Data { get; private set; }
        public string CompanyName => _companyName.Text.Trim();

        public UserAccountEditorForm(List<RoleItem> roles, List<BranchItem> branches, UserItem existing = null, string companyName = null)
        {
            bool showBranch = branches != null && branches.Count > 0;
            bool showCompany = companyName != null;
            int yOffset = showCompany ? 46 : 0;
            _existing = existing;
            Text = existing == null ? "Create User Account" : (showCompany ? "Edit Business & Admin" : "Edit User Account");
            Size = new Size(560, (showBranch ? 500 : 410) + yOffset);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);

            if (showCompany)
            {
                SimpleServiceForm.AddField(this, "Business name", _companyName, 12);
                _companyName.Text = companyName;
            }
            SimpleServiceForm.AddField(this, "Full name", _fullName, 12 + yOffset);
            SimpleServiceForm.AddField(this, "Username", _username, 58 + yOffset);
            SimpleServiceForm.AddField(this, existing == null ? "Password (minimum 8 characters)" : "New password (leave blank to keep current)", _password, 104 + yOffset);
            SimpleServiceForm.AddField(this, "Email", _email, 150 + yOffset);

            if (existing != null)
            {
                _username.Text = existing.Username;
                _fullName.Text = existing.FullName;
                _email.Text = existing.Email;
            }

            Controls.Add(new Label { Text = "Role", Location = new Point(30, 196 + yOffset), Size = new Size(440, 20) });
            _role.DisplayMember = "RoleName";
            _role.ValueMember = "RoleId";
            _role.DataSource = roles;
            _role.Location = new Point(30, 218 + yOffset);
            _role.Size = new Size(440, 28);
            UiTheme.StyleInput(_role);
            Controls.Add(_role);

            if (showBranch)
            {
                Controls.Add(new Label { Text = "Branch (optional)", Location = new Point(30, 258 + yOffset), Size = new Size(440, 20) });
                branches.Insert(0, new BranchItem { BranchId = 0, BranchName = "Unassigned" });
                _branch.DisplayMember = "BranchName";
                _branch.ValueMember = "BranchId";
                _branch.DataSource = branches;
                _branch.Location = new Point(30, 280 + yOffset);
                _branch.Size = new Size(440, 28);
                UiTheme.StyleInput(_branch);
                Controls.Add(_branch);
            }
            else
            {
                _branch.Visible = false;
            }

            Load += (s, e) =>
            {
                if (existing != null)
                {
                    _role.SelectedValue = existing.RoleId;
                    if (showBranch)
                        _branch.SelectedValue = existing.BranchId.GetValueOrDefault();
                }
            };

            int btnY = (showBranch ? 355 : 280) + yOffset;
            var save = new Button { Text = existing == null ? "Create Account" : "Save Changes", Location = new Point(260, btnY), Size = new Size(120, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(390, btnY), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save);
            UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save();
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }

        private void Save()
        {
            var selectedRole = _role.SelectedItem as RoleItem;
            var selectedBranch = _branch.SelectedItem as BranchItem;
            bool invalidPassword = (_existing == null && _password.Text.Length < 8)
                || (_existing != null && _password.Text.Length > 0 && _password.Text.Length < 8);
            if (string.IsNullOrWhiteSpace(_fullName.Text) || string.IsNullOrWhiteSpace(_username.Text) ||
                invalidPassword || selectedRole == null)
            {
                MessageBox.Show(this, "Enter name, username, a role, and a password of at least 8 characters (when creating or changing password).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int branchId = _branch.Visible && selectedBranch != null ? selectedBranch.BranchId : 0;
            Data = new CreateUserData
            {
                FullName = _fullName.Text.Trim(),
                Username = _username.Text.Trim(),
                Password = _password.Text,
                Email = _email.Text.Trim(),
                RoleId = selectedRole.RoleId,
                BranchId = branchId == 0 ? (int?)null : branchId,
                IsActive = true
            };
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
