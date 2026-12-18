using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class PasswordResetForm : Form
    {
        private readonly TextBox _password = new TextBox { UseSystemPasswordChar = true };
        public string Password { get { return _password.Text; } }

        public PasswordResetForm(string username)
        {
            Text = "Reset Password - " + username;
            Size = new Size(500, 220);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "New password (minimum 8 characters)", _password, 24);
            var save = new Button { Text = "Reset Password", Location = new Point(230, 120), Size = new Size(120, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(360, 120), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save);
            UiTheme.StyleSecondary(cancel);
            save.Click += (sender, args) =>
            {
                if (_password.Text.Length < 8)
                {
                    MessageBox.Show(this, "Password must be at least 8 characters.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += (sender, args) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
        }
    }

}
