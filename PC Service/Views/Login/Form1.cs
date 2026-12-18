
using PC_Service;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public partial class LoginForm : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        private Panel loginCard;
        private Label lblWelcome;
        private Label lblDescription;
        private Label lblError;
        private LinkLabel lnkForgot;
        private bool isLoggingIn = false;

        public LoginForm()
        {
            InitializeComponent();

            BuildModernLoginUI();

            // Preserve original functionality
            btnLogin.Click += btnLogin_Click;
            btnExit.Click += btnExit_Click;
            chkShowPassword.CheckedChanged += chkShowPassword_CheckedChanged;

            txtUsername.KeyDown += Input_KeyDown;
            txtPassword.KeyDown += Input_KeyDown;

            AcceptButton = btnLogin;
            CancelButton = btnExit;
        }

        private void BuildModernLoginUI()
        {
            SuspendLayout();

            Text = "PC Services — Sign in";
            ClientSize = new Size(520, 600);
            MinimumSize = new Size(520, 600);
            MaximumSize = new Size(520, 600);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;
            DoubleBuffered = true;

            Controls.Clear();

            loginCard = new Panel
            {
                Location = new Point(40, 40),
                Size = new Size(440, 520),
                BackColor = Theme.CardBg
            };
            Theme.EnableDoubleBuffer(loginCard);
            loginCard.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, loginCard.Width - 1, loginCard.Height - 1);
                using (var path = Theme.RoundedRect(rect, Theme.Radius))
                using (var pen = new Pen(Theme.Border, 1))
                    e.Graphics.DrawPath(pen, path);
            };

            lblTitle.Text = "PC SERVICES SYSTEM";
            lblTitle.Font = Theme.SmallBoldFont;
            lblTitle.ForeColor = Theme.Accent;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Location = new Point(40, 32);
            lblTitle.Size = new Size(360, 20);

            lblWelcome = new Label
            {
                Text = "Welcome back",
                Font = Theme.PageTitleFont,
                ForeColor = Theme.TextPrimary,
                Location = new Point(38, 56),
                Size = new Size(360, 36)
            };

            lblDescription = new Label
            {
                Text = "Sign in with your account credentials to continue.",
                Font = Theme.BodyFont,
                ForeColor = Theme.TextSecondary,
                Location = new Point(40, 96),
                Size = new Size(360, 24)
            };

            lblUsername.Text = "Username";
            lblUsername.Font = Theme.SmallBoldFont;
            lblUsername.ForeColor = Theme.TextPrimary;
            lblUsername.Location = new Point(40, 146);
            lblUsername.Size = new Size(360, 20);

            txtUsername.BorderStyle = BorderStyle.None;
            txtUsername.Font = Theme.BodyFont;
            txtUsername.BackColor = Theme.CardBg;
            txtUsername.ForeColor = Theme.TextPrimary;
            txtUsername.Dock = DockStyle.Fill;
            txtUsername.HandleCreated += (s, e) => SendMessage(txtUsername.Handle, EM_SETCUEBANNER, (IntPtr)1, "Enter your username");
            var userBox = CreateRoundedInputHost(txtUsername, new Point(40, 170), new Size(360, 42));

            lblPassword.Text = "Password";
            lblPassword.Font = Theme.SmallBoldFont;
            lblPassword.ForeColor = Theme.TextPrimary;
            lblPassword.Location = new Point(40, 230);
            lblPassword.Size = new Size(360, 20);

            txtPassword.BorderStyle = BorderStyle.None;
            txtPassword.Font = Theme.BodyFont;
            txtPassword.BackColor = Theme.CardBg;
            txtPassword.ForeColor = Theme.TextPrimary;
            txtPassword.Dock = DockStyle.Fill;
            txtPassword.UseSystemPasswordChar = true;
            txtPassword.HandleCreated += (s, e) => SendMessage(txtPassword.Handle, EM_SETCUEBANNER, (IntPtr)1, "Enter your password");
            var passBox = CreateRoundedInputHost(txtPassword, new Point(40, 254), new Size(360, 42));

            chkShowPassword.Text = "Show password";
            chkShowPassword.Font = Theme.SmallFont;
            chkShowPassword.ForeColor = Theme.TextSecondary;
            chkShowPassword.BackColor = Theme.CardBg;
            chkShowPassword.Location = new Point(40, 304);
            chkShowPassword.Size = new Size(150, 24);
            chkShowPassword.Cursor = Cursors.Hand;

            lnkForgot = new LinkLabel
            {
                Text = "Forgot password?",
                Font = Theme.SmallFont,
                LinkColor = Theme.Accent,
                ActiveLinkColor = Theme.AccentHover,
                VisitedLinkColor = Theme.Accent,
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Theme.CardBg,
                AutoSize = true,
                Location = new Point(282, 307)
            };
            lnkForgot.Click += async (s, e) => await OpenForgotPasswordAsync();

            lblError = new Label
            {
                Location = new Point(40, 334),
                Size = new Size(360, 28),
                ForeColor = Theme.Danger,
                BackColor = Theme.CardBg,
                Font = Theme.SmallFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Visible = false
            };

            btnLogin.Text = "Sign in";
            btnLogin.Location = new Point(40, 368);
            btnLogin.Size = new Size(360, 44);
            Theme.ApplyPrimaryButton(btnLogin);

            btnExit.Text = "Exit";
            btnExit.Location = new Point(40, 422);
            btnExit.Size = new Size(360, 40);
            Theme.ApplyOutlineButton(btnExit);

            loginCard.Controls.Add(lblTitle);
            loginCard.Controls.Add(lblWelcome);
            loginCard.Controls.Add(lblDescription);
            loginCard.Controls.Add(lblUsername);
            loginCard.Controls.Add(userBox);
            loginCard.Controls.Add(lblPassword);
            loginCard.Controls.Add(passBox);
            loginCard.Controls.Add(chkShowPassword);
            loginCard.Controls.Add(lnkForgot);
            loginCard.Controls.Add(lblError);
            loginCard.Controls.Add(btnLogin);
            loginCard.Controls.Add(btnExit);

            Controls.Add(loginCard);
            ResumeLayout(true);
        }

        private static Panel CreateRoundedInputHost(TextBox input, Point location, Size size)
        {
            var host = new Panel
            {
                Location = location,
                Size = size,
                BackColor = Theme.CardBg,
                Padding = new Padding(12, 11, 12, 8)
            };
            Theme.EnableDoubleBuffer(host);
            bool focused = false;
            host.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, host.Width - 1, host.Height - 1);
                using (var path = Theme.RoundedRect(rect, Theme.Radius))
                using (var pen = new Pen(focused ? Theme.Accent : Theme.InputBorder, focused ? 1.5F : 1F))
                    e.Graphics.DrawPath(pen, path);
            };
            input.GotFocus += (s, e) => { focused = true; host.Invalidate(); };
            input.LostFocus += (s, e) => { focused = false; host.Invalidate(); };
            host.Click += (s, e) => input.Focus();
            host.Controls.Add(input);
            return host;
        }

        // ENTER KEY
        private void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnLogin.PerformClick();
            }
        }

        // LOGIN
        private async void btnLogin_Click(object sender, EventArgs e)
        {
            if (isLoggingIn)
                return;

            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                ShowInlineError("Please enter your username and password.");

                if (string.IsNullOrWhiteSpace(username))
                    txtUsername.Focus();
                else
                    txtPassword.Focus();

                return;
            }

            ClearInlineError();
            isLoggingIn = true;
            btnLogin.Enabled = false;
            btnLogin.Text = "Signing in...";
            Cursor = Cursors.WaitCursor;

            try
            {
                ApiClient.SelectedCompanyId = 0;
                LoginResponse account;

                using (var client = new ApiClient())
                {
                    account = await client.PostForAsync<LoginRequest, LoginResponse>(
                        client.CompanyPath + "users/login",
                        new LoginRequest
                        {
                            Username = username,
                            Password = password
                        });
                }

                if (account == null)
                    throw new InvalidOperationException(
                        "The server returned an empty response.");

                if (account.CompanyId > 0)
                    ApiClient.SelectedCompanyId = account.CompanyId;

                UserRole role;

                if (!TryParseRole(account.RoleName, out role))
                    throw new InvalidOperationException(
                        "The account role is not supported.");

                if (string.IsNullOrWhiteSpace(account.AccessToken))
                    throw new InvalidOperationException(
                        "The API did not return an access token.");

                // SAVE SESSION
                ApiClient.AccessToken = account.AccessToken;
                CurrentSession.Role = role;
                CurrentSession.Username = account.Username;
                CurrentSession.UserId = account.UserId;
                CurrentSession.PlanName = account.PlanName ?? string.Empty;
                CurrentSession.PlanTier = string.IsNullOrWhiteSpace(account.PlanTier) ? "Enterprise" : account.PlanTier;

                // OPEN MAIN SHELL
                var shell = new Views.Shell.MainShell(role);

                shell.FormClosed += (s, args) =>
                {
                    CurrentSession.SignOut();

                    txtUsername.Clear();
                    txtPassword.Clear();
                    chkShowPassword.Checked = false;
                    txtPassword.UseSystemPasswordChar = true;

                    Show();
                    txtUsername.Focus();
                };

                Hide();
                shell.Show();
            }
            catch (Exception error)
            {
                ShowInlineError(error.Message);
                txtPassword.Clear();
                txtPassword.Focus();
            }
            finally
            {
                isLoggingIn = false;
                btnLogin.Enabled = true;
                btnLogin.Text = "Sign in";
                Cursor = Cursors.Default;
            }
        }

        private static bool TryParseRole(
            string roleName,
            out UserRole role)
        {
            string normalized = (roleName ?? string.Empty)
                .Replace(" ", "")
                .Trim();

            return Enum.TryParse(normalized, true, out role)
                && Enum.IsDefined(typeof(UserRole), role);
        }

        private sealed class LoginRequest
        {
            public string Username { get; set; }
            public string Password { get; set; }
        }

        private sealed class LoginResponse
        {
            public int UserId { get; set; }
            public int CompanyId { get; set; }
            public string Username { get; set; }
            public string RoleName { get; set; }
            public string AccessToken { get; set; }
            public string PlanName { get; set; }
            public string PlanTier { get; set; }
        }

        // SHOW/HIDE PASSWORD
        private void chkShowPassword_CheckedChanged(
            object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar =
                !chkShowPassword.Checked;
        }

        private void ShowInlineError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }

        private void ClearInlineError()
        {
            lblError.Text = string.Empty;
            lblError.Visible = false;
        }

        private async System.Threading.Tasks.Task OpenForgotPasswordAsync()
        {
            using (var dlg = new Form
            {
                Text = "Forgot password",
                Size = new Size(420, 220),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtId = new TextBox { Location = new Point(24, 52), Width = 356, Text = txtUsername.Text.Trim() };
                Theme.ApplyInput(txtId);
                var ok = new Button { Text = "Request reset", Location = new Point(164, 118), Size = new Size(122, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(294, 118), Size = new Size(86, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok);
                Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtId.Text))
                    {
                        MessageBox.Show(dlg, "Enter your username or email.", "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        using (var client = new ApiClient())
                            await client.PostAsync(client.CompanyPath + "users/forgot-password", new { Identifier = txtId.Text.Trim() });
                        MessageBox.Show(dlg,
                            "Reset request noted. Password resets are handled by:\r\n• Manager (for Staff / Technician)\r\n• Admin (for Manager)\r\n• Super admin (for Admin)",
                            "Password reset", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Forgot password", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Username or email", Location = new Point(24, 28), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont },
                    txtId, ok, cancel
                });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                dlg.ShowDialog(this);
            }
            await System.Threading.Tasks.Task.CompletedTask;
        }

        // EXIT
        private void btnExit_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                this,
                "Are you sure you want to exit PC Service?",
                "Confirm Exit",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
                Application.Exit();
        }

        // FORM LOAD
        private void LoginForm_Load(object sender, EventArgs e)
        {
            txtUsername.Focus();
        }
    }
}
