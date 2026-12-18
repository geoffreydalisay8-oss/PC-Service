
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Drawing;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public partial class DashboardForm : Form
    {
        private readonly UserRole _role;
        private readonly List<Control> _dashboardControls = new List<Control>();
        private Form _activeModuleForm;

        public DashboardForm(UserRole role)
        {
            _role = role;
            InitializeComponent();
            UiTheme.ApplyForm(this);
            sidebarPanel.BackColor = Color.FromArgb(15, 23, 42);
            sidebarPanel.Width = 238;
            lblBrand.ForeColor = Color.White;
            lblPageTitle.ForeColor = UiTheme.Text;
            headerPanel.BackColor = UiTheme.Surface;
            contentPanel.BackColor = UiTheme.Canvas;
            UiTheme.StyleGrid(dgvRecentRequests);
            UiTheme.StylePrimary(btnNewRepair);
            UiTheme.StylePrimary(btnRecordPayment);
            StyleSidebarLogoutButton();
            headerPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(UiTheme.Border))
                    e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
            };
            lblAdmin.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color back, fore;
                UiTheme.GetBadgeColors(RoleBasedAccess.GetRoleDisplayName(_role), out back, out fore);
                var rect = new Rectangle(0, 0, lblAdmin.Width - 1, lblAdmin.Height - 1);
                using (var path = UiTheme.RoundedRect(rect, lblAdmin.Height / 2))
                using (var brush = new SolidBrush(back))
                    e.Graphics.FillPath(brush, path);
                TextRenderer.DrawText(e.Graphics, lblAdmin.Text.Trim(), lblAdmin.Font, rect, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            var navSection = new Label
            {
                Text = "WORKSPACE",
                Location = new System.Drawing.Point(18, 82),
                Size = new System.Drawing.Size(220, 18),
                ForeColor = System.Drawing.Color.FromArgb(143, 160, 184),
                Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Bold)
            };
            sidebarPanel.Controls.Add(navSection);
            navSection.BringToFront();
            _dashboardControls.AddRange(contentPanel.Controls.Cast<Control>());
            Resize += (sender, args) =>
            {
                LayoutSidebarNavigation();
                LayoutDashboardContent();
            };
        }

        // DASHBOARD LOAD
        private async void DashboardForm_Load(object sender, EventArgs e)
        {
            lblDate.Text = DateTime.Now.ToString(
                "dddd, MMMM dd, yyyy");

            lblAdmin.Text = "  " + RoleBasedAccess.GetRoleDisplayName(_role) + "  ";
            lblAdmin.Height = 34;
            lblAdmin.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            lblAdmin.ForeColor = System.Drawing.Color.FromArgb(35, 91, 165);
            ApplyRolePermissions();
            LayoutDashboardContent();
            if (RoleBasedAccess.HasAccess(_role, ApplicationFeature.Dashboard))
                await LoadDashboardDataAsync();
            else
            {
                foreach (Control control in _dashboardControls)
                    control.Visible = false;

                if (_role == UserRole.Staff)
                {
                    SetActiveNavButton(btnRepairRequests);
                    ShowModule(new RepairRequestsForm(), "Manage Service Request");
                }
                else
                {
                    lblPageTitle.Text = "Workspace";
                }
            }
        }

        private void ApplyRolePermissions()
        {
            btnDashboard.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Dashboard);
            btnRepairRequests.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.ServiceRequests);
            btnServices.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.ServiceTypes);
            btnPayments.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Payments);
            btnInquiries.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Inquiries);
            btnFeedbackComplaints.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.FeedbackComplaints);
            btnReports.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.SalesReport) ||
                RoleBasedAccess.HasAccess(_role, ApplicationFeature.GenerateReports);
            btnUsers.Visible = RoleBasedAccess.HasAccess(_role, GetAccountFeature());
            btnUsers.Text = _role == UserRole.SuperAdmin ? "Manage Admin Accounts" :
                _role == UserRole.Admin ? "Manage Manager Accounts" : "Manage Staff/Tech Accounts";
            btnSettings.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Subscriptions) ||
                RoleBasedAccess.HasAccess(_role, ApplicationFeature.TermsAndConditions);
            btnInventory.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Inventory);
            btnCustomerLoyalty.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.CustomerLoyalty);
            btnServiceHistory.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.ServiceHistory);
            btnTechnicianAssignments.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Assignments);
            btnBranches.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Branches);

            ApplyDashboardPermissions();
            LayoutSidebarNavigation();
        }

        private void ApplyDashboardPermissions()
        {
            btnNewRepair.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.ServiceRequests);
            btnRecordPayment.Visible = RoleBasedAccess.HasAccess(_role, ApplicationFeature.Payments);
            lblQuickTitle.Visible = btnNewRepair.Visible || btnRecordPayment.Visible;
        }

        private void LayoutDashboardContent()
        {
            if (contentPanel == null || cardNew == null)
                return;

            int availableWidth = Math.Max(360, contentPanel.ClientSize.Width - 60);
            int columns = availableWidth < 620 ? 1 : availableWidth < 980 ? 2 : 4;
            int gap = 16;
            int cardWidth = Math.Max(220, (availableWidth - (columns - 1) * gap) / columns);
            var cards = new[] { cardNew, cardPending, cardProgress, cardReady };
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Width = cardWidth;
                cards[i].Location = new System.Drawing.Point(
                    30 + (i % columns) * (cardWidth + gap),
                    30 + (i / columns) * 142);
            }

            int cardRows = (cards.Length + columns - 1) / columns;
            int tableTop = 42 + cardRows * 142;
            lblTableTitle.Location = new System.Drawing.Point(30, tableTop);
            dgvRecentRequests.Location = new System.Drawing.Point(30, tableTop + 42);
            dgvRecentRequests.Width = availableWidth;
            dgvRecentRequests.Height = Math.Max(180, Math.Min(320, contentPanel.ClientSize.Height - tableTop - 180));
            int actionTop = dgvRecentRequests.Bottom + 28;
            lblQuickTitle.Location = new System.Drawing.Point(30, actionTop);
            btnNewRepair.Location = new System.Drawing.Point(30, actionTop + 42);
            btnRecordPayment.Location = new System.Drawing.Point(286, actionTop + 42);
            btnNewRepair.Width = Math.Min(240, availableWidth);
            btnRecordPayment.Width = Math.Min(240, availableWidth);
            if (availableWidth < 500)
                btnRecordPayment.Location = new System.Drawing.Point(30, actionTop + 98);
        }

        private ApplicationFeature GetAccountFeature()
        {
            switch (_role)
            {
                case UserRole.SuperAdmin: return ApplicationFeature.AdminAccounts;
                case UserRole.Admin: return ApplicationFeature.ManagerAccounts;
                case UserRole.Manager: return ApplicationFeature.StaffTechnicianAccounts;
                default: return ApplicationFeature.AdminAccounts;
            }
        }

        private void StyleSidebarLogoutButton()
        {
            btnLogout.FlatStyle = FlatStyle.Flat;
            btnLogout.UseVisualStyleBackColor = false;
            btnLogout.FlatAppearance.BorderSize = 1;
            btnLogout.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            btnLogout.BackColor = Color.FromArgb(30, 41, 59);
            btnLogout.ForeColor = Color.FromArgb(248, 113, 113);
            btnLogout.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            btnLogout.TextAlign = ContentAlignment.MiddleLeft;
            btnLogout.Padding = new Padding(16, 0, 0, 0);
            btnLogout.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 65, 85);
            btnLogout.FlatAppearance.MouseDownBackColor = Color.FromArgb(71, 85, 105);
            btnLogout.Cursor = Cursors.Hand;
        }

        private void SetActiveNavButton(Button active)
        {
            var navigationButtons = new[]
            {
                btnDashboard, btnRepairRequests, btnServices, btnPayments,
                btnInquiries, btnFeedbackComplaints, btnReports, btnUsers, btnSettings,
                btnInventory, btnCustomerLoyalty, btnServiceHistory, btnTechnicianAssignments,
                btnBranches
            };
            foreach (var button in navigationButtons)
            {
                bool isSelected = button == active;
                button.BackColor = isSelected ? UiTheme.Blue : Color.FromArgb(15, 23, 42);
                button.ForeColor = isSelected ? Color.White : Color.FromArgb(203, 213, 225);
                button.Font = new Font("Segoe UI", 9.5F, isSelected ? FontStyle.Bold : FontStyle.Regular);
                button.FlatAppearance.MouseOverBackColor = isSelected ? UiTheme.BlueHover : Color.FromArgb(30, 41, 59);
            }
        }

        private void LayoutSidebarNavigation()
        {
            var navigationButtons = new[]
            {
                btnDashboard, btnRepairRequests, btnServices, btnPayments,
                btnInquiries, btnFeedbackComplaints, btnReports, btnUsers, btnSettings,
                btnInventory, btnCustomerLoyalty, btnServiceHistory, btnTechnicianAssignments,
                btnBranches
            };
            int top = 104;
            foreach (var button in navigationButtons)
            {
                if (!button.Visible)
                    continue;

                button.Location = new System.Drawing.Point(12, top);
                button.Width = sidebarPanel.ClientSize.Width - 24;
                top += button.Height + 6;
            }

            btnLogout.Location = new System.Drawing.Point(12, top + 16);
            btnLogout.Width = sidebarPanel.ClientSize.Width - 24;
            sidebarPanel.AutoScrollMinSize = new System.Drawing.Size(0, top + btnLogout.Height + 36);
        }

        private bool HasAccess(ApplicationFeature feature)
        {
            if (RoleBasedAccess.HasAccess(_role, feature))
                return true;

            MessageBox.Show(
                "You do not have permission to access this feature.",
                "Access Denied",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        // DASHBOARD DATA
        private async Task LoadDashboardDataAsync()
        {
            try
            {
                using (var client = new ApiClient())
                {
                    // Load repair requests safely. The API may return null if there are no records.
                    var requests = await client.GetAsync<List<ServiceRequestItem>>(client.CompanyPath + "service-requests")
                        ?? new List<ServiceRequestItem>();

                    // Use case-insensitive status checks so status capitalization doesn't affect counts.
                    lblNewRequests.Text = requests.Count(x => string.Equals(x.Status, "Pending", StringComparison.OrdinalIgnoreCase)).ToString();
                    lblPendingRepairs.Text = requests.Count(x => string.Equals(x.Status, "Approved", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Status, "On Hold", StringComparison.OrdinalIgnoreCase)).ToString();
                    lblInProgress.Text = requests.Count(x => string.Equals(x.Status, "In Progress", StringComparison.OrdinalIgnoreCase)).ToString();
                    lblReadyPickup.Text = requests.Count(x => string.Equals(x.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase)).ToString();

                    // Always show the newest requests first, rather than relying on API ordering.
                    var recentRequests = requests
                        .OrderByDescending(x => x.RequestDate)
                        .Take(8)
                        .ToList();

                    dgvRecentRequests.Rows.Clear();
                    foreach (var request in recentRequests)
                    {
                        dgvRecentRequests.Rows.Add(
                            request.RequestNumber,
                            request.CustomerName,
                            request.DeviceType + " " + request.DeviceBrand + " " + request.DeviceModel,
                            request.ProblemDescription,
                            "—",
                            request.Status);
                    }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "Dashboard data could not be loaded. Check the API and company database.\r\n\r\n" + error.Message,
                    "Dashboard", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // SIDEBAR NAVIGATION

        private void btnDashboard_Click(object sender, EventArgs e)
        {
            ShowDashboardContent();
        }

        private void ShowDashboardContent()
        {
            SetActiveNavButton(btnDashboard);
            CloseActiveModule();
            foreach (Control control in _dashboardControls)
                control.Visible = true;
            ApplyDashboardPermissions();

            lblPageTitle.Text = "View Dashboard";
            if (RoleBasedAccess.HasAccess(_role, ApplicationFeature.Dashboard))
                _ = LoadDashboardDataAsync();
        }

        private void ShowModule(Form module, string title)
        {
            CloseActiveModule();
            foreach (Control control in _dashboardControls)
                control.Visible = false;

            _activeModuleForm = module;
            UiTheme.ApplyForm(module);
            module.TopLevel = false;
            module.FormBorderStyle = FormBorderStyle.None;
            module.Dock = DockStyle.Fill;
            contentPanel.Controls.Add(module);
            module.Show();
            lblPageTitle.Text = title;
        }

        private void CloseActiveModule()
        {
            if (_activeModuleForm == null)
                return;

            contentPanel.Controls.Remove(_activeModuleForm);
            _activeModuleForm.Close();
            _activeModuleForm.Dispose();
            _activeModuleForm = null;
        }

        private void btnRepairRequests_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.ServiceRequests)) return;

            SetActiveNavButton(btnRepairRequests);
            ShowModule(new RepairRequestsForm(), "Manage Service Request");
        }

        private void btnServices_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.ServiceTypes)) return;
            SetActiveNavButton(btnServices);
            ShowModule(new ServiceManagementForm(true, false), "Manage Service Types");
        }

        private void btnPayments_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Payments)) return;
            SetActiveNavButton(btnPayments);
            ShowModule(new PaymentForm(), "Manage Payment");
        }

        // CUSTOMER CONCERNS
        private void btnInquiries_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Inquiries)) return;

            SetActiveNavButton(btnInquiries);
            ShowModule(new CustomerConcernsForm(_role, CustomerConcernModule.Inquiries), "Inquiries");
        }

        private void btnFeedbackComplaints_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.FeedbackComplaints)) return;

            SetActiveNavButton(btnFeedbackComplaints);
            ShowModule(new CustomerConcernsForm(_role, CustomerConcernModule.FeedbackComplaints),
                "Record Feedback and Complaint");
        }

        private void btnReports_Click(object sender, EventArgs e)
        {
            if (!RoleBasedAccess.HasAccess(_role, ApplicationFeature.SalesReport) &&
                !RoleBasedAccess.HasAccess(_role, ApplicationFeature.GenerateReports))
            {
                MessageBox.Show("You do not have permission to access this feature.", "Access Denied",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SetActiveNavButton(btnReports);
            ShowModule(new SalesReportsForm(), "View Sales Report");
        }

        private void btnUsers_Click(object sender, EventArgs e)
        {
            if (!HasAccess(GetAccountFeature())) return;
            SetActiveNavButton(btnUsers);
            var accountTitle = _role == UserRole.SuperAdmin ? "Manage Admin Accounts" :
                _role == UserRole.Admin ? "Manage Manager Accounts" : "Manage Staff/Technician Accounts";
            ShowModule(new UserManagementForm(), accountTitle);
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Subscriptions) &&
                !HasAccess(ApplicationFeature.TermsAndConditions)) return;
            SetActiveNavButton(btnSettings);
            ShowModule(new SubscriptionTermsForm(), "Manage Subscription / Terms and Conditions");
        }

        private void btnInventory_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Inventory)) return;
            SetActiveNavButton(btnInventory);
            ShowModule(new InventoryManagementForm(), "Inventory");
        }

        private void btnCustomerLoyalty_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.CustomerLoyalty)) return;
            SetActiveNavButton(btnCustomerLoyalty);
            ShowModule(new CustomerLoyaltyForm(), "Customer Loyalty");
        }

        private void btnServiceHistory_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.ServiceHistory)) return;
            SetActiveNavButton(btnServiceHistory);
            ShowModule(new ServiceHistoryForm(), "View Service History");
        }

        private void btnTechnicianAssignments_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Assignments)) return;
            SetActiveNavButton(btnTechnicianAssignments);
            ShowModule(new TechnicianAssignmentsViewForm(), "View Assignments");
        }

        private void btnBranches_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Branches)) return;
            SetActiveNavButton(btnBranches);
            ShowModule(new ServiceManagementForm(false, true), "Manage Branches");
        }

        // QUICK ACTIONS

        private void btnNewRepair_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.ServiceRequests)) return;

            SetActiveNavButton(btnRepairRequests);
            ShowModule(new RepairRequestsForm(openNewRequest: true), "Manage Service Request");
        }

        private void btnRecordPayment_Click(object sender, EventArgs e)
        {
            if (!HasAccess(ApplicationFeature.Payments)) return;
            SetActiveNavButton(btnPayments);
            ShowModule(new PaymentForm(), "Manage Payment");
        }

        // LOGOUT
        private void btnLogout_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "Are you sure you want to logout?",
                "Confirm Logout",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                CurrentSession.SignOut();
                LoginForm login = new LoginForm();

                login.Show();

                this.Close();
            }
        }
    }

    public enum CustomerConcernModule
    {
        Inquiries,
        FeedbackComplaints
    }

    public class CustomerConcernsForm : Form
    {
        private readonly CustomerConcernModule _module;
        private readonly ApiClient _client;
        private readonly string _companyPath;
        private readonly DataGridView _inquiriesGrid;
        private readonly DataGridView _feedbackComplaintsGrid;
        private readonly Label _connectionStatus;
        private readonly Button _refreshButton;
        private readonly UserRole _role;
        private bool _isClosing;

        public CustomerConcernsForm(UserRole role, CustomerConcernModule module)
        {
            _role = role;
            _module = module;
            if (!RoleBasedAccess.HasConcernPermission(role, CustomerConcernPermission.View))
                throw new UnauthorizedAccessException("This role cannot view customer concerns.");

            _client = new ApiClient();
            _companyPath = _client.CompanyPath;
            _inquiriesGrid = module == CustomerConcernModule.Inquiries ? CreateGrid() : null;
            _feedbackComplaintsGrid = module == CustomerConcernModule.FeedbackComplaints ? CreateGrid() : null;
            _connectionStatus = new Label();
            _refreshButton = new Button();

            string moduleTitle = module == CustomerConcernModule.Inquiries
                ? "Inquiries"
                : "Record Feedback and Complaint";
            Text = moduleTitle + " | PC Services";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new System.Drawing.Size(900, 600);
            Size = new System.Drawing.Size(1150, 740);
            BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
            Font = new System.Drawing.Font("Segoe UI", 9F);

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = System.Drawing.Color.White,
                Padding = new Padding(28, 16, 24, 12)
            };
            var title = new Label
            {
                Text = moduleTitle,
                Font = new System.Drawing.Font("Segoe UI", 19F, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.FromArgb(25, 40, 70),
                Location = new System.Drawing.Point(28, 12),
                Size = new System.Drawing.Size(500, 36)
            };
            var subtitle = new Label
            {
                Text = module == CustomerConcernModule.Inquiries
                    ? "Submit and manage customer questions or requests."
                    : "Review and manage customer feedback and complaints.",
                Font = new System.Drawing.Font("Segoe UI", 9F),
                ForeColor = System.Drawing.Color.FromArgb(105, 115, 130),
                Location = new System.Drawing.Point(30, 52),
                Size = new System.Drawing.Size(600, 24)
            };
            _refreshButton.Text = "Refresh";
            _refreshButton.Size = new System.Drawing.Size(105, 36);
            _refreshButton.Location = new System.Drawing.Point(980, 28);
            _refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            StyleButton(_refreshButton, false);
            _refreshButton.Click += RefreshButton_Click;
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(_refreshButton);

            bool canSubmit = RoleBasedAccess.HasConcernPermission(_role, CustomerConcernPermission.Submit);
            bool canManage = RoleBasedAccess.HasConcernPermission(_role, CustomerConcernPermission.Manage);
            Panel modulePage = module == CustomerConcernModule.Inquiries
                ? CreatePage("Submit and manage customer questions or requests.", "Add Inquiry", "Edit selected", "Delete selected", _inquiriesGrid, AddInquiry_Click, EditInquiry_Click, DeleteInquiry_Click, canSubmit, canManage)
                : CreatePage("Review and manage customer feedback and complaints.", "Add Feedback / Complaint", "Edit selected", "Delete selected", _feedbackComplaintsGrid, AddFeedbackComplaint_Click, UpdateFeedbackComplaint_Click, DeleteFeedbackComplaint_Click, canSubmit, canManage);

            _connectionStatus.Dock = DockStyle.Bottom;
            _connectionStatus.Height = 30;
            _connectionStatus.Padding = new Padding(22, 6, 0, 0);
            _connectionStatus.BackColor = System.Drawing.Color.White;
            _connectionStatus.ForeColor = System.Drawing.Color.FromArgb(90, 100, 115);
            _connectionStatus.Text = "Connecting to customer records...";

            Controls.Add(modulePage);
            Controls.Add(_connectionStatus);
            Controls.Add(header);

            Shown += CustomerConcernsForm_Shown;
            FormClosing += CustomerConcernsForm_FormClosing;
            FormClosed += CustomerConcernsForm_FormClosed;
        }

        private static DataGridView CreateGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoGenerateColumns = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = System.Drawing.Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = System.Drawing.Color.FromArgb(235, 238, 243),
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 42,
                RowTemplate = { Height = 38 },
                ColumnHeadersDefaultCellStyle =
                {
                    BackColor = System.Drawing.Color.FromArgb(235, 240, 248),
                    ForeColor = System.Drawing.Color.FromArgb(35, 50, 75),
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold),
                    SelectionBackColor = System.Drawing.Color.FromArgb(235, 240, 248),
                    SelectionForeColor = System.Drawing.Color.FromArgb(35, 50, 75)
                },
                DefaultCellStyle =
                {
                    BackColor = System.Drawing.Color.White,
                    ForeColor = System.Drawing.Color.FromArgb(50, 60, 75),
                    Font = new System.Drawing.Font("Segoe UI", 9F),
                    SelectionBackColor = System.Drawing.Color.FromArgb(220, 233, 250),
                    SelectionForeColor = System.Drawing.Color.FromArgb(25, 40, 70),
                    Padding = new Padding(6, 0, 6, 0)
                },
                AlternatingRowsDefaultCellStyle =
                {
                    BackColor = System.Drawing.Color.FromArgb(249, 250, 252)
                }
            };
            grid.DataBindingComplete += Grid_DataBindingComplete;
            return grid;
        }

        private static Panel CreatePage(
            string description,
            string addButtonText,
            string manageButtonText,
            string deleteButtonText,
            DataGridView grid,
            EventHandler addClickHandler,
            EventHandler manageClickHandler,
            EventHandler deleteClickHandler,
            bool canSubmit,
            bool canManage)
        {
            var page = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251),
                Padding = new Padding(16)
            };
            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 74,
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251)
            };
            var pageDescription = new Label
            {
                Text = description,
                Dock = DockStyle.Fill,
                ForeColor = System.Drawing.Color.FromArgb(105, 115, 130),
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft
            };
            var addButton = new Button
            {
                Text = addButtonText,
                Size = new System.Drawing.Size(145, 38),
                Dock = DockStyle.Right,
                Visible = canSubmit
            };
            StyleButton(addButton, true);
            addButton.Click += addClickHandler;
            var manageButton = new Button
            {
                Text = manageButtonText,
                Size = new System.Drawing.Size(145, 38),
                Dock = DockStyle.Right,
                Visible = canManage
            };
            StyleButton(manageButton, false);
            manageButton.Click += manageClickHandler;
            var deleteButton = new Button
            {
                Text = deleteButtonText,
                Size = new System.Drawing.Size(135, 38),
                Dock = DockStyle.Right,
                Visible = canManage
            };
            StyleButton(deleteButton, false);
            deleteButton.Click += deleteClickHandler;
            toolbar.Controls.Add(pageDescription);
            toolbar.Controls.Add(addButton);
            toolbar.Controls.Add(deleteButton);
            toolbar.Controls.Add(manageButton);

            var gridPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 5, 0, 0),
                BackColor = System.Drawing.Color.White
            };
            gridPanel.Controls.Add(grid);
            page.Controls.Add(gridPanel);
            page.Controls.Add(toolbar);
            return page;
        }

        private static void StyleButton(Button button, bool primary)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(210, 220, 235);
            button.BackColor = primary
                ? System.Drawing.Color.FromArgb(42, 91, 160)
                : System.Drawing.Color.White;
            button.ForeColor = primary
                ? System.Drawing.Color.White
                : System.Drawing.Color.FromArgb(35, 85, 160);
            button.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            button.Cursor = Cursors.Hand;
        }

        private static void Grid_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            var grid = (DataGridView)sender;
            var headers = new Dictionary<string, string>
            {
                { "InquiryId", "Inquiry #" },
                { "FeedbackComplaintId", "Record #" },
                { "FullName", "Full Name" },
                { "Address", "Address" },
                { "Phone", "Phone" },
                { "Email", "Email" },
                { "Subject", "Subject" },
                { "Message", "Message" },
                { "Type", "Type" },
                { "Status", "Status" },
                { "InquiryDate", "Submitted" },
                { "SubmittedAt", "Submitted" }
            };

            foreach (DataGridViewColumn column in grid.Columns)
            {
                string header;
                if (headers.TryGetValue(column.Name, out header))
                    column.HeaderText = header;

                if (column.Name == "Resolution")
                    column.Visible = false;
                else if (column.Name == "Message")
                    column.FillWeight = 200;
                else if (column.Name == "Subject")
                    column.FillWeight = 130;
                else if (column.Name == "InquiryDate" || column.Name == "SubmittedAt")
                {
                    column.FillWeight = 115;
                    column.DefaultCellStyle.Format = "g";
                }
            }
        }

        private async void CustomerConcernsForm_Shown(object sender, EventArgs e)
        {
            await LoadRecordsAsync();
        }

        private async void RefreshButton_Click(object sender, EventArgs e)
        {
            await LoadRecordsAsync();
        }

        private async Task LoadRecordsAsync()
        {
            _refreshButton.Enabled = false;
            _connectionStatus.Text = "Loading customer records...";
            try
            {
                if (_module == CustomerConcernModule.Inquiries)
                {
                    var inquiries = await GetAsync<List<InquiryRecord>>(_companyPath + "inquiries");
                    _inquiriesGrid.DataSource = inquiries;
                    _connectionStatus.Text = "Connected  |  " + inquiries.Count + " inquiries";
                }
                else
                {
                    var feedbackComplaints = await GetAsync<List<FeedbackComplaintRecord>>(
                        _companyPath + "feedback-complaints");
                    _feedbackComplaintsGrid.DataSource = feedbackComplaints;
                    _connectionStatus.Text = "Connected  |  " + feedbackComplaints.Count + " feedback & complaints";
                }
            }
            catch (Exception error)
            {
                if (_isClosing)
                    return;

                _connectionStatus.Text = "Unable to load records. Check the API and database connection.";
                string details = error is TaskCanceledException
                    ? "The API request timed out. Confirm the database is available and try again."
                    : error is HttpRequestException
                        ? "Could not connect to the API at " + _client.BaseAddress + ". Restart PC Service and try again."
                        : error.Message;
                MessageBox.Show(this,
                    "Could not load " + (_module == CustomerConcernModule.Inquiries ? "inquiries" : "feedback and complaints") + ".\r\n\r\n" + details,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!_isClosing)
                    _refreshButton.Enabled = true;
            }
        }

        private async void AddInquiry_Click(object sender, EventArgs e)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Submit))
                return;

            using (var entry = new InquiryEditorForm(null))
            {
                if (entry.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    await PostAsync(_companyPath + "inquiries", entry.Request);
                    await LoadRecordsAsync();
                }
                catch (Exception error)
                {
                    ShowSaveError(error);
                }
            }
        }

        private async void AddFeedbackComplaint_Click(object sender, EventArgs e)
        {
            using (var typeForm = new FeedbackComplaintTypeForm())
            {
                if (typeForm.ShowDialog(this) == DialogResult.OK)
                    await AddFeedbackComplaintAsync(typeForm.SelectedType);
            }
        }

        private async Task AddFeedbackComplaintAsync(string type)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Submit))
                return;

            try
            {
                using (var entry = new RecordEntryForm(type))
                {
                    if (entry.ShowDialog(this) != DialogResult.OK)
                        return;

                    await PostAsync(_companyPath + "feedback-complaints", new CreateFeedbackComplaintRequest
                    {
                        Type = type,
                        Message = entry.Message
                    });
                    MessageBox.Show(this, type + " saved.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    await LoadRecordsAsync();
                }
            }
            catch (Exception error)
            {
                ShowSaveError(error);
            }
        }

        private bool EnsureConcernPermission(CustomerConcernPermission permission)
        {
            if (RoleBasedAccess.HasConcernPermission(_role, permission))
                return true;

            MessageBox.Show(this,
                "Your role does not have permission to perform this action.",
                "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private async void UpdateInquiry_Click(object sender, EventArgs e)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Manage))
                return;

            var inquiry = _inquiriesGrid.CurrentRow == null
                ? null
                : _inquiriesGrid.CurrentRow.DataBoundItem as InquiryRecord;
            if (inquiry == null)
            {
                MessageBox.Show(this, "Select an inquiry to update.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var statusForm = new ConcernStatusForm(inquiry.Status))
            {
                if (statusForm.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    await PutAsync(_companyPath + "inquiries/" + inquiry.InquiryId + "/status",
                        new UpdateInquiryStatusRequest { Status = statusForm.Status });
                    await LoadRecordsAsync();
                }
                catch (Exception error)
                {
                    ShowSaveError(error);
                }
            }
        }

        private async void EditInquiry_Click(object sender, EventArgs e)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Manage)) return;
            var inquiry = _inquiriesGrid.CurrentRow == null
                ? null
                : _inquiriesGrid.CurrentRow.DataBoundItem as InquiryRecord;
            if (inquiry == null)
            {
                MessageBox.Show(this, "Select an inquiry to edit.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var editor = new InquiryEditorForm(inquiry))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await PutAsync(_companyPath + "inquiries/" + inquiry.InquiryId, editor.Request);
                    await LoadRecordsAsync();
                }
                catch (Exception error) { ShowSaveError(error); }
            }
        }

        private async void DeleteInquiry_Click(object sender, EventArgs e)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Manage)) return;
            var inquiry = _inquiriesGrid.CurrentRow == null
                ? null
                : _inquiriesGrid.CurrentRow.DataBoundItem as InquiryRecord;
            if (inquiry == null) return;
            if (MessageBox.Show(this, "Delete this inquiry?", "Confirm Delete",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                await DeleteAsync(_companyPath + "inquiries/" + inquiry.InquiryId);
                await LoadRecordsAsync();
            }
            catch (Exception error) { ShowSaveError(error); }
        }

        private async void UpdateFeedbackComplaint_Click(object sender, EventArgs e)
        {
            await UpdateFeedbackComplaintAsync(_feedbackComplaintsGrid);
        }

        private async Task UpdateFeedbackComplaintAsync(DataGridView grid)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Manage))
                return;

            var record = grid.CurrentRow == null
                ? null
                : grid.CurrentRow.DataBoundItem as FeedbackComplaintRecord;
            if (record == null)
            {
                MessageBox.Show(this, "Select a record to update.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var editor = new FeedbackComplaintEditorForm(record))
            {
                if (editor.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    await PutAsync(_companyPath + "feedback-complaints/" + record.FeedbackComplaintId,
                        editor.Request);
                    await LoadRecordsAsync();
                }
                catch (Exception error)
                {
                    ShowSaveError(error);
                }
            }
        }

        private async void DeleteFeedbackComplaint_Click(object sender, EventArgs e)
        {
            if (!EnsureConcernPermission(CustomerConcernPermission.Manage)) return;
            var record = _feedbackComplaintsGrid.CurrentRow == null
                ? null
                : _feedbackComplaintsGrid.CurrentRow.DataBoundItem as FeedbackComplaintRecord;
            if (record == null) return;
            if (MessageBox.Show(this, "Delete this " + record.Type.ToLowerInvariant() + " record?",
                "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                await DeleteAsync(_companyPath + "feedback-complaints/" + record.FeedbackComplaintId);
                await LoadRecordsAsync();
            }
            catch (Exception error) { ShowSaveError(error); }
        }

        private Task DeleteAsync(string relativeUri)
        {
            return _client.DeleteAsync(relativeUri);
        }

        private Task<T> GetAsync<T>(string relativeUri)
        {
            return _client.GetAsync<T>(relativeUri);
        }

        private Task PostAsync<T>(string relativeUri, T request)
        {
            return _client.PostAsync(relativeUri, request);
        }

        private Task PutAsync<T>(string relativeUri, T request)
        {
            return _client.PutAsync(relativeUri, request);
        }

        private void ShowSaveError(Exception error)
        {
            MessageBox.Show(this,
                "The record was not saved.\r\n\r\n" + error.Message,
                "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void CustomerConcernsForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _isClosing = true;
        }

        private void CustomerConcernsForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            _client.Dispose();
        }

        private class CreateInquiryRequest
        {
            public int? CustomerId { get; set; }
            public string FullName { get; set; }
            public string Address { get; set; }
            public string Phone { get; set; }
            public string Email { get; set; }
            public string Subject { get; set; }
            public string Message { get; set; }
            public string Status { get; set; }
        }

        private class CreateFeedbackComplaintRequest
        {
            public string Type { get; set; }
            public string Message { get; set; }
        }

        private class UpdateInquiryStatusRequest
        {
            public string Status { get; set; }
        }

        private class UpdateFeedbackComplaintRequest
        {
            public string Type { get; set; }
            public string Message { get; set; }
            public string Status { get; set; }
        }

        private class InquiryRecord
        {
            public int InquiryId { get; set; }
            public string FullName { get; set; }
            public string Address { get; set; }
            public string Phone { get; set; }
            public string Email { get; set; }
            public string Subject { get; set; }
            public string Message { get; set; }
            public string Status { get; set; }
            public DateTime InquiryDate { get; set; }
        }

        private class FeedbackComplaintRecord
        {
            public int FeedbackComplaintId { get; set; }
            public string Type { get; set; }
            public string Message { get; set; }
            public string Resolution { get; set; }
            public string Status { get; set; }
            public DateTime SubmittedAt { get; set; }
        }

        private class FeedbackComplaintEditorForm : Form
        {
            private readonly ComboBox _type = new ComboBox();
            private readonly TextBox _message = new TextBox();
            private readonly ComboBox _status = new ComboBox();

            public UpdateFeedbackComplaintRequest Request { get; private set; }

            public FeedbackComplaintEditorForm(FeedbackComplaintRecord existing)
            {
                Text = "Edit Feedback or Complaint";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new System.Drawing.Size(560, 390);
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
                Font = new System.Drawing.Font("Segoe UI", 9F);

                AddField("Type", _type, 22, 18);
                _type.DropDownStyle = ComboBoxStyle.DropDownList;
                _type.Items.AddRange(new object[] { "Feedback", "Complaint" });
                _type.SelectedItem = existing.Type;

                AddField("Comment / Message", _message, 22, 78);
                _message.Multiline = true;
                _message.ScrollBars = ScrollBars.Vertical;
                _message.Height = 110;
                _message.Text = existing.Message ?? string.Empty;

                AddField("Status", _status, 22, 212);
                _status.DropDownStyle = ComboBoxStyle.DropDownList;
                _status.Items.AddRange(new object[] { "Pending", "In Progress", "Resolved", "Closed" });
                if (!_status.Items.Contains(existing.Status))
                    _status.Items.Add(existing.Status);
                _status.SelectedItem = existing.Status;

                var save = new Button
                {
                    Text = "Save",
                    DialogResult = DialogResult.None,
                    Left = 320,
                    Top = 315,
                    Width = 100,
                    Height = 38,
                    BackColor = System.Drawing.Color.FromArgb(42, 91, 160),
                    ForeColor = System.Drawing.Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                save.FlatAppearance.BorderSize = 0;
                save.Click += Save_Click;

                var cancel = new Button
                {
                    Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Left = 432,
                    Top = 315,
                    Width = 100,
                    Height = 38
                };

                Controls.Add(save);
                Controls.Add(cancel);
                AcceptButton = save;
                CancelButton = cancel;
            }

            private void AddField(string label, Control field, int left, int top)
            {
                Controls.Add(new Label
                {
                    Text = label,
                    Left = left,
                    Top = top,
                    Width = 500,
                    Height = 20,
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
                });
                field.Left = left;
                field.Top = top + 23;
                field.Width = 510;
                field.Font = new System.Drawing.Font("Segoe UI", 9F);
                Controls.Add(field);
            }

            private void Save_Click(object sender, EventArgs e)
            {
                if (string.IsNullOrWhiteSpace(_message.Text))
                {
                    MessageBox.Show(this, "Enter a comment or message.", "Validation",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _message.Focus();
                    return;
                }

                Request = new UpdateFeedbackComplaintRequest
                {
                    Type = _type.SelectedItem as string,
                    Message = _message.Text.Trim(),
                    Status = _status.SelectedItem as string
                };
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private class InquiryEditorForm : Form
        {
            private readonly TextBox _fullName = new TextBox();
            private readonly TextBox _address = new TextBox();
            private readonly TextBox _phone = new TextBox();
            private readonly TextBox _email = new TextBox();
            private readonly TextBox _subject = new TextBox();
            private readonly TextBox _message = new TextBox();
            private readonly ComboBox _status = new ComboBox();

            public CreateInquiryRequest Request { get; private set; }

            public InquiryEditorForm(InquiryRecord existing)
            {
                Text = existing == null ? "New Inquiry" : "Edit Inquiry";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new System.Drawing.Size(560, 650);
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
                Font = new System.Drawing.Font("Segoe UI", 9F);

                AddField("Full name", _fullName, 22, 18);
                AddField("Address (optional)", _address, 22, 78);
                AddField("Phone", _phone, 22, 138);
                AddField("Email", _email, 22, 198);
                AddField("Subject", _subject, 22, 258);
                AddField("Message", _message, 22, 318);
                _message.Multiline = true;
                _message.ScrollBars = ScrollBars.Vertical;
                _message.Height = 90;
                if (existing != null)
                {
                    AddField("Status", _status, 22, 422);
                    _status.DropDownStyle = ComboBoxStyle.DropDownList;
                    _status.Items.AddRange(new object[] { "Pending", "In Progress", "Resolved", "Closed" });
                    if (!_status.Items.Contains(existing.Status)) _status.Items.Add(existing.Status);
                    _status.SelectedItem = existing.Status;
                }
                else
                {
                    _status.Items.Add("Pending");
                    _status.SelectedIndex = 0;
                }

                var save = new Button
                {
                    Text = "Save",
                    DialogResult = DialogResult.None,
                    Left = 320,
                    Top = 575,
                    Width = 100,
                    Height = 38,
                    BackColor = System.Drawing.Color.FromArgb(42, 91, 160),
                    ForeColor = System.Drawing.Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                save.FlatAppearance.BorderSize = 0;
                save.Click += Save_Click;
                var cancel = new Button
                {
                    Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Left = 432,
                    Top = 575,
                    Width = 100,
                    Height = 38
                };
                Controls.Add(save);
                Controls.Add(cancel);
                AcceptButton = save;
                CancelButton = cancel;

                if (existing != null)
                {
                    _fullName.Text = existing.FullName;
                    _address.Text = existing.Address;
                    _phone.Text = existing.Phone;
                    _email.Text = existing.Email;
                    _subject.Text = existing.Subject;
                    _message.Text = existing.Message;
                }
            }

            private void AddField(string label, Control field, int left, int top)
            {
                Controls.Add(new Label
                {
                    Text = label,
                    Left = left,
                    Top = top,
                    Width = 500,
                    Height = 20,
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
                });
                field.Left = left;
                field.Top = top + 23;
                field.Width = 510;
                field.Font = new System.Drawing.Font("Segoe UI", 9F);
                Controls.Add(field);
            }

            private void Save_Click(object sender, EventArgs e)
            {
                Request = new CreateInquiryRequest
                {
                    FullName = _fullName.Text.Trim(),
                    Address = _address.Text.Trim(),
                    Phone = _phone.Text.Trim(),
                    Email = _email.Text.Trim(),
                    Subject = _subject.Text.Trim(),
                    Message = _message.Text.Trim(),
                    Status = _status.SelectedItem as string
                };

                if (string.IsNullOrWhiteSpace(Request.FullName))
                {
                    ShowValidationError("Enter a full name.", _fullName);
                    return;
                }
                if (string.IsNullOrWhiteSpace(Request.Phone) && string.IsNullOrWhiteSpace(Request.Email))
                {
                    ShowValidationError("Enter a phone number or email address.", _phone);
                    return;
                }
                if (!string.IsNullOrWhiteSpace(Request.Email) &&
                    !System.Text.RegularExpressions.Regex.IsMatch(
                        Request.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                {
                    ShowValidationError("Enter a valid email address.", _email);
                    return;
                }
                if (string.IsNullOrWhiteSpace(Request.Subject))
                {
                    ShowValidationError("Enter a subject.", _subject);
                    return;
                }
                if (string.IsNullOrWhiteSpace(Request.Message))
                {
                    ShowValidationError("Enter a message.", _message);
                    return;
                }

                DialogResult = DialogResult.OK;
                Close();
            }

            private void ShowValidationError(string message, Control field)
            {
                Request = null;
                MessageBox.Show(this, message, "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                field.Focus();
            }
        }

        private class FeedbackComplaintTypeForm : Form
        {
            private readonly ComboBox _type = new ComboBox();
            public string SelectedType { get { return _type.SelectedItem as string; } }

            public FeedbackComplaintTypeForm()
            {
                Text = "New Feedback or Complaint";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new System.Drawing.Size(380, 150);
                Controls.Add(new Label { Text = "Choose the record type", Left = 20, Top = 18, Width = 330, Height = 22 });
                _type.Left = 20;
                _type.Top = 46;
                _type.Width = 340;
                _type.DropDownStyle = ComboBoxStyle.DropDownList;
                _type.Items.AddRange(new object[] { "Feedback", "Complaint" });
                _type.SelectedIndex = 0;
                Controls.Add(_type);
                var ok = new Button { Text = "Continue", Left = 140, Top = 92, Width = 100, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Left = 250, Top = 92, Width = 100, DialogResult = DialogResult.Cancel };
                Controls.Add(ok);
                Controls.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }

        private class ConcernStatusForm : Form
        {
            private readonly ComboBox _status;

            public string Status { get { return (string)_status.SelectedItem; } }

            public ConcernStatusForm(string currentStatus)
            {
                Text = "Update Concern";
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new System.Drawing.Size(440, 180);
                BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
                Font = new System.Drawing.Font("Segoe UI", 9F);

                var statusLabel = new Label
                {
                    Text = "Status",
                    Location = new System.Drawing.Point(22, 22),
                    Size = new System.Drawing.Size(390, 22),
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
                };
                _status = new ComboBox
                {
                    Location = new System.Drawing.Point(22, 48),
                    Size = new System.Drawing.Size(390, 28),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                _status.Items.AddRange(new object[] { "Pending", "In Progress", "Resolved", "Closed" });
                if (!_status.Items.Contains(currentStatus))
                    _status.Items.Add(currentStatus);
                _status.SelectedItem = currentStatus;

                var save = new Button
                {
                    Text = "Save",
                    DialogResult = DialogResult.OK,
                    Location = new System.Drawing.Point(182, 112),
                    Size = new System.Drawing.Size(110, 38),
                    BackColor = System.Drawing.Color.FromArgb(42, 91, 160),
                    ForeColor = System.Drawing.Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                save.FlatAppearance.BorderSize = 0;
                var cancel = new Button
                {
                    Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Location = new System.Drawing.Point(302, 112),
                    Size = new System.Drawing.Size(110, 38),
                    FlatStyle = FlatStyle.Flat
                };
                AcceptButton = save;
                CancelButton = cancel;
                Controls.AddRange(new Control[]
                {
                    statusLabel, _status, save, cancel
                });
            }
        }
    }

    public class CustomerManagementForm : Form
    {
        private readonly UserRole _role;
        private readonly ApiClient _client;
        private readonly string _companyPath;
        private readonly DataGridView _grid;
        private readonly Label _status;

        public CustomerManagementForm(UserRole role)
        {
            if (!RoleBasedAccess.HasCustomerPermission(role, CustomerDataPermission.View))
                throw new UnauthorizedAccessException("This role cannot view customer records.");

            _role = role;
            _client = new ApiClient();
            _companyPath = _client.CompanyPath;
            Text = "Customers";
            BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
            Font = new System.Drawing.Font("Segoe UI", 9F);

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = System.Drawing.Color.White,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 42,
                ColumnHeadersDefaultCellStyle =
                {
                    BackColor = System.Drawing.Color.FromArgb(235, 240, 248),
                    ForeColor = System.Drawing.Color.FromArgb(35, 50, 75),
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
                },
                DefaultCellStyle =
                {
                    Font = new System.Drawing.Font("Segoe UI", 9F),
                    SelectionBackColor = System.Drawing.Color.FromArgb(220, 233, 250),
                    SelectionForeColor = System.Drawing.Color.FromArgb(25, 40, 70)
                }
            };
            _grid.DataBindingComplete += CustomerGrid_DataBindingComplete;
            _grid.CellDoubleClick += EditCustomer_Click;

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 58,
                Padding = new Padding(12, 8, 8, 4),
                BackColor = System.Drawing.Color.White,
                FlowDirection = FlowDirection.LeftToRight
            };
            var editButton = CreateButton("Edit Selected", EditCustomer_Click, false);
            var deleteButton = CreateButton("Delete Selected", DeleteCustomer_Click, false);
            editButton.Visible = RoleBasedAccess.HasCustomerPermission(role, CustomerDataPermission.Update);
            deleteButton.Visible = RoleBasedAccess.HasCustomerPermission(role, CustomerDataPermission.Delete);
            toolbar.Controls.Add(editButton);
            toolbar.Controls.Add(deleteButton);
            toolbar.Controls.Add(CreateButton("Refresh", RefreshCustomers_Click, false));

            _status = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                Padding = new Padding(14, 6, 0, 0),
                BackColor = System.Drawing.Color.White,
                ForeColor = System.Drawing.Color.FromArgb(90, 100, 115)
            };
            Controls.Add(_grid);
            Controls.Add(_status);
            Controls.Add(toolbar);
            Shown += async (sender, args) => await LoadCustomersAsync();
            FormClosed += (sender, args) => _client.Dispose();
        }

        internal static Button CreateButton(string text, EventHandler handler, bool primary)
        {
            var button = new Button
            {
                Text = text,
                Width = 140,
                Height = 36,
                Margin = new Padding(4),
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? System.Drawing.Color.FromArgb(42, 91, 160) : System.Drawing.Color.White,
                ForeColor = primary ? System.Drawing.Color.White : System.Drawing.Color.FromArgb(35, 85, 160),
                Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(210, 220, 235);
            button.Click += handler;
            return button;
        }

        private static void CustomerGrid_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            var grid = (DataGridView)sender;
            var hidden = new[] { "CreatedAt" };
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (column.Name == "CustomerId") column.HeaderText = "ID";
                else if (column.Name == "FullName") column.HeaderText = "Full Name";
                else if (column.Name == "ContactNumber") column.HeaderText = "Contact Number";
                else if (column.Name == "Email") column.HeaderText = "Email Address";
                else if (column.Name == "Address") column.HeaderText = "Address";
                column.Visible = !hidden.Contains(column.Name);
            }
        }

        private async Task LoadCustomersAsync()
        {
            _status.Text = "Loading customers...";
            try
            {
                var customers = await GetAsync<List<CustomerItem>>(_companyPath + "customers");
                _grid.DataSource = customers;
                _status.Text = customers.Count + " customer record(s). Double-click a row to edit.";
            }
            catch (Exception error)
            {
                _status.Text = "Unable to load customers.";
                ShowError("Could not load customers.", error);
            }
        }

        private async void RefreshCustomers_Click(object sender, EventArgs e)
        {
            await LoadCustomersAsync();
        }

        private async void EditCustomer_Click(object sender, EventArgs e)
        {
            if (!RoleBasedAccess.HasCustomerPermission(_role, CustomerDataPermission.Update)) return;
            var customer = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as CustomerItem;
            if (customer == null) return;
            using (var editor = new CustomerEditorForm(customer))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await SendAsync(HttpMethod.Put, _companyPath + "customers/" + customer.CustomerId, editor.Customer);
                    await LoadCustomersAsync();
                }
                catch (Exception error) { ShowError("Could not update the customer.", error); }
            }
        }

        private async void DeleteCustomer_Click(object sender, EventArgs e)
        {
            if (!RoleBasedAccess.HasCustomerPermission(_role, CustomerDataPermission.Delete)) return;
            var customer = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as CustomerItem;
            if (customer == null)
            {
                MessageBox.Show(this, "Select a customer first.", "Customers", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, "Delete customer " + customer.FullName + "?", "Confirm Delete",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            try
            {
                await _client.DeleteAsync(_companyPath + "customers/" + customer.CustomerId);
                await LoadCustomersAsync();
            }
            catch (Exception error) { ShowError("Could not delete the customer.", error); }
        }

        private Task<T> GetAsync<T>(string path)
        {
            return _client.GetAsync<T>(path);
        }

        private Task SendAsync<T>(HttpMethod method, string path, T body)
        {
            return _client.SendAsync(method, path, body);
        }

        private void ShowError(string message, Exception error)
        {
            MessageBox.Show(this, message + "\r\n\r\n" + error.Message, "Customer Management",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    public class CustomerEditorForm : Form
    {
        private readonly TextBox _fullName = new TextBox();
        private readonly TextBox _contact = new TextBox();
        private readonly TextBox _email = new TextBox();
        private readonly TextBox _address = new TextBox();
        public CustomerSaveData Customer { get; private set; }

        public CustomerEditorForm(CustomerItem existing)
        {
            Text = "Edit Customer";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new System.Drawing.Size(500, 390);
            BackColor = System.Drawing.Color.FromArgb(245, 247, 251);
            Font = new System.Drawing.Font("Segoe UI", 9F);
            var labels = new[] { "Full Name", "Contact Number", "Email Address", "Address" };
            var fields = new[] { _fullName, _contact, _email, _address };
            for (int i = 0; i < fields.Length; i++)
            {
                Controls.Add(new Label
                {
                    Text = labels[i],
                    Left = 24,
                    Top = 20 + i * 66,
                    Width = 440,
                    Height = 22,
                    Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold)
                });
                fields[i].Left = 24;
                fields[i].Top = 44 + i * 66;
                fields[i].Width = 450;
                fields[i].Font = new System.Drawing.Font("Segoe UI", 10F);
                Controls.Add(fields[i]);
            }
            _address.Height = 54;
            _address.Multiline = true;
            _fullName.Text = existing.FullName;
            _contact.Text = existing.ContactNumber;
            _email.Text = existing.Email;
            _address.Text = existing.Address;
            var save = new Button
            {
                Text = "Save",
                Left = 244,
                Top = 316,
                Width = 110,
                Height = 38,
                DialogResult = DialogResult.OK,
                BackColor = System.Drawing.Color.FromArgb(42, 91, 160),
                ForeColor = System.Drawing.Color.White,
                FlatStyle = FlatStyle.Flat
            };
            save.FlatAppearance.BorderSize = 0;
            save.Click += Save_Click;
            var cancel = new Button { Text = "Cancel", Left = 364, Top = 316, Width = 110, Height = 38, DialogResult = DialogResult.Cancel };
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
            FormClosing += ValidateClosing;
        }

        private void Save_Click(object sender, EventArgs e)
        {
            Customer = new CustomerSaveData
            {
                FullName = _fullName.Text.Trim(),
                ContactNumber = _contact.Text.Trim(),
                Email = _email.Text.Trim(),
                Address = _address.Text.Trim()
            };
        }

        private void ValidateClosing(object sender, FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK) return;
            if (Customer == null || string.IsNullOrWhiteSpace(Customer.FullName) ||
                string.IsNullOrWhiteSpace(Customer.ContactNumber) || string.IsNullOrWhiteSpace(Customer.Email) ||
                string.IsNullOrWhiteSpace(Customer.Address))
            {
                MessageBox.Show(this, "Complete all customer fields before saving.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
            else if (!System.Text.RegularExpressions.Regex.IsMatch(
                Customer.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show(this, "Enter a valid email address.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        }
    }

    public class CustomerItem
    {
        public int CustomerId { get; set; }
        public string FullName { get; set; }
        public string ContactNumber { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
    }

    public class CustomerSaveData
    {
        public string FullName { get; set; }
        public string ContactNumber { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
    }

    public class RepairRequestsForm : Form
    {
        private const string OpenFilter = "Open (not completed)";

        private readonly ApiClient _client;
        private readonly string _companyPath;
        private readonly DataGridView _grid;
        private readonly Label _status;
        private readonly bool _openNewRequest;
        private readonly System.Drawing.Font _boldFont = UiTheme.Face(9.5F, System.Drawing.FontStyle.Bold);

        private readonly ComboBox _statusFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };

        // Row actions: disabled until a request is selected.
        private Button _viewButton;
        private Button _assignButton;
        private Button _statusButton;

        public RepairRequestsForm(bool openNewRequest = false)
        {
            _openNewRequest = openNewRequest;
            _client = new ApiClient();
            _companyPath = _client.CompanyPath;
            Text = "Manage Repair Requests";
            BackColor = UiTheme.Canvas;
            Font = UiTheme.Face(9.5F);
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                BackgroundColor = UiTheme.Surface,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 46,
                ColumnHeadersDefaultCellStyle = { BackColor = UiTheme.Canvas, ForeColor = UiTheme.Muted }
            };
            UiTheme.StyleGrid(_grid);
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.ScrollBars = ScrollBars.Vertical;
            _grid.CellToolTipTextNeeded += RequestGrid_CellToolTipTextNeeded;
            _grid.DataBindingComplete += Grid_DataBindingComplete;
            _grid.CellFormatting += Grid_CellFormatting;
            _grid.SelectionChanged += (s, e) => UpdateActionState();
            _grid.CellDoubleClick += ViewDetails_Click;

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(16, 11, 12, 7), BackColor = UiTheme.Surface, AutoScroll = true, WrapContents = false };
            bool canCreate = CurrentSession.Role == UserRole.Staff || CurrentSession.Role == UserRole.Manager;
            bool canAssign = CurrentSession.Role == UserRole.Staff || CurrentSession.Role == UserRole.Manager;

            var newBtn = CustomerManagementForm.CreateButton("+  New Request", NewRequest_Click, true);
            UiTheme.StylePrimary(newBtn);
            newBtn.Visible = canCreate;
            toolbar.Controls.Add(newBtn);

            _viewButton = CustomerManagementForm.CreateButton("View Details", ViewDetails_Click, false);
            UiTheme.StyleSecondary(_viewButton);
            toolbar.Controls.Add(_viewButton);

            _assignButton = CustomerManagementForm.CreateButton("Assign Technician", AssignTechnician_Click, false);
            UiTheme.StyleSecondary(_assignButton);
            _assignButton.Visible = canAssign;
            toolbar.Controls.Add(_assignButton);

            _statusButton = CustomerManagementForm.CreateButton("Update Status", UpdateStatus_Click, false);
            UiTheme.StyleSecondary(_statusButton);
            toolbar.Controls.Add(_statusButton);

            var refreshButton = CustomerManagementForm.CreateButton("Refresh", Refresh_Click, false);
            UiTheme.StyleSecondary(refreshButton);
            toolbar.Controls.Add(refreshButton);

            var filterBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(18, 10, 12, 6), BackColor = UiTheme.Canvas, WrapContents = false };
            filterBar.Controls.Add(new Label { Text = "STATUS", AutoSize = true, ForeColor = UiTheme.Muted, Font = UiTheme.Face(8.5F, FontStyle.Bold), Margin = new Padding(0, 9, 10, 0) });
            _statusFilter.Items.AddRange(new object[] { OpenFilter, "All", "Pending", "Approved", "In Progress", "On Hold", "Ready for Pickup", "Completed", "Cancelled" });
            _statusFilter.SelectedIndex = 0;
            _statusFilter.Margin = new Padding(0, 3, 12, 0);
            _statusFilter.SelectedIndexChanged += async (s, e) => await LoadRequestsAsync();
            UiTheme.StyleInput(_statusFilter);
            filterBar.Controls.Add(_statusFilter);

            var clearBtn = CustomerManagementForm.CreateButton("Reset Filter", ClearFilters_Click, false);
            UiTheme.StyleSecondary(clearBtn);
            clearBtn.Width = 100;
            clearBtn.Height = 30;
            clearBtn.Margin = new Padding(2, 1, 0, 0);
            filterBar.Controls.Add(clearBtn);

            _status = new Label { Dock = DockStyle.Bottom, Height = 38, Padding = new Padding(18, 10, 0, 0), BackColor = UiTheme.Surface, ForeColor = UiTheme.Muted, Font = UiTheme.Face(9F) };
            Controls.Add(_grid);
            Controls.Add(_status);
            Controls.Add(filterBar);
            Controls.Add(toolbar);
            UpdateActionState();
            Shown += RepairRequestsForm_Shown;
            FormClosed += (sender, args) => { _client.Dispose(); _boldFont.Dispose(); };
        }

        private async void RepairRequestsForm_Shown(object sender, EventArgs e)
        {
            await LoadRequestsAsync();
            if (_openNewRequest) await StartNewRequestAsync();
        }

        private async void Refresh_Click(object sender, EventArgs e) { await LoadRequestsAsync(); }
        private async void NewRequest_Click(object sender, EventArgs e) { await StartNewRequestAsync(); }

        private async void ClearFilters_Click(object sender, EventArgs e)
        {
            if (_statusFilter.SelectedIndex != 0)
                _statusFilter.SelectedIndex = 0;
            else
                await LoadRequestsAsync();
        }

        /// <summary>Row actions only make sense with a request selected, so grey them out otherwise.</summary>
        private void UpdateActionState()
        {
            bool hasSelection = _grid != null && _grid.SelectedRows.Count > 0;
            if (_viewButton != null) _viewButton.Enabled = hasSelection;
            if (_assignButton != null) _assignButton.Enabled = hasSelection;
            if (_statusButton != null) _statusButton.Enabled = hasSelection;
        }

        private void ViewDetails_Click(object sender, EventArgs e)
        {
            // Ignore double-clicks on the column header.
            var cell = e as DataGridViewCellEventArgs;
            if (cell != null && cell.RowIndex < 0) return;

            var item = GetSelectedRequest();
            if (item == null) return;
            using (var form = new ServiceRequestDetailsForm(item.ServiceRequestId))
                form.ShowDialog(this);
        }

        private async void AssignTechnician_Click(object sender, EventArgs e)
        {
            var item = GetSelectedRequest();
            if (item == null) return;
            using (var form = new AssignTechnicianForm(item.ServiceRequestId))
                if (form.ShowDialog(this) == DialogResult.OK) await LoadRequestsAsync();
        }

        private async void UpdateStatus_Click(object sender, EventArgs e)
        {
            var item = GetSelectedRequest();
            if (item == null) return;
            using (var form = new UpdateServiceStatusForm(item.ServiceRequestId, CurrentSession.UserId, item.Status))
                if (form.ShowDialog(this) == DialogResult.OK) await LoadRequestsAsync();
        }

        private ServiceRequestItem GetSelectedRequest()
        {
            if (_grid.CurrentRow == null)
            {
                MessageBox.Show(this, "Select a repair request first.", "Repair Requests", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            return _grid.CurrentRow.DataBoundItem as ServiceRequestItem;
        }

        private async Task LoadRequestsAsync()
        {
            _status.Text = "Loading repair requests...";
            try
            {
                // Remember the selected request so a refresh does not lose your place.
                int? keepId = null;
                var current = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as ServiceRequestItem;
                if (current != null) keepId = current.ServiceRequestId;

                var queryParts = new List<string>();
                var selectedStatus = _statusFilter.SelectedItem as string;
                bool openOnly = selectedStatus == OpenFilter;
                if (!string.IsNullOrWhiteSpace(selectedStatus) && selectedStatus != "All" && !openOnly)
                    queryParts.Add("status=" + Uri.EscapeDataString(selectedStatus));

                var url = _companyPath + "service-requests";
                if (queryParts.Count > 0)
                    url += "?" + string.Join("&", queryParts);

                var requests = await GetAsync<List<ServiceRequestItem>>(url)
                    ?? new List<ServiceRequestItem>();
                if (openOnly)
                    requests = requests.Where(r => !r.IsClosed).ToList();

                _grid.DataSource = requests;
                RestoreSelection(keepId);
                UpdateActionState();

                _status.Text = requests.Count + " request(s) shown.  Double-click a row for details.  " +
                    "Amber age = pending 3+ days.  Red = past target date.";
            }
            catch (Exception error) { _status.Text = "Unable to load repair requests."; ShowError(error); }
        }

        private void RestoreSelection(int? keepId)
        {
            _grid.ClearSelection();
            _grid.CurrentCell = null;
            if (!keepId.HasValue) return;

            foreach (DataGridViewRow row in _grid.Rows)
            {
                var item = row.DataBoundItem as ServiceRequestItem;
                if (item == null || item.ServiceRequestId != keepId.Value) continue;
                foreach (DataGridViewCell cell in row.Cells)
                {
                    if (!cell.Visible) continue;
                    _grid.CurrentCell = cell;
                    break;
                }
                row.Selected = true;
                return;
            }
        }

        private async Task StartNewRequestAsync()
        {
            try
            {
                var serviceTypes = await _client.GetAsync<List<ServiceTypeItem>>(_companyPath + "service-types");
                var activeServiceTypes = (serviceTypes ?? new List<ServiceTypeItem>())
                    .Where(x => x.IsActive)
                    .ToList();
                using (var form = new NewRepairRequestForm(activeServiceTypes))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    await _client.PostAsync(_companyPath + "service-requests", form.Request);
                }
                MessageBox.Show(this, "Repair request saved.", "Repair Request", MessageBoxButtons.OK, MessageBoxIcon.Information);
                await LoadRequestsAsync();
            }
            catch (Exception error) { ShowError(error); }
        }

        private Task<T> GetAsync<T>(string path)
        {
            return _client.GetAsync<T>(path);
        }

        private void ShowError(Exception error)
        {
            MessageBox.Show(this, "The repair request operation failed.\r\n\r\n" + error.Message,
                "Repair Requests", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void RequestGrid_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            var grid = (DataGridView)sender;
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
                e.ToolTipText = Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].FormattedValue);
        }

        /// <summary>Highlights stale pending requests (amber) and requests past their target date (red).</summary>
        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var item = _grid.Rows[e.RowIndex].DataBoundItem as ServiceRequestItem;
            if (item == null) return;

            var name = _grid.Columns[e.ColumnIndex].Name;
            bool isAge = name == "Age";
            bool isTarget = name == "ExpectedCompletionDate";
            if (item.IsOverdue && (isAge || isTarget))
            {
                e.CellStyle.ForeColor = UiTheme.Danger;
                e.CellStyle.Font = _boldFont;
            }
            else if (item.IsStale && isAge)
            {
                e.CellStyle.ForeColor = UiTheme.Warning;
                e.CellStyle.Font = _boldFont;
            }
        }

        private static bool ColumnIsEmpty(DataGridView grid, string columnName)
        {
            if (!grid.Columns.Contains(columnName) || grid.Rows.Count == 0) return false;
            foreach (DataGridViewRow row in grid.Rows)
            {
                var value = row.Cells[columnName].Value as string;
                if (!string.IsNullOrWhiteSpace(value)) return false;
            }
            return true;
        }

        private static void Grid_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            var grid = (DataGridView)sender;
            var hidden = new List<string>
            {
                "ServiceRequestId", "CustomerId", "BranchId", "ActualCompletionDate",
                "DeviceBrand", "DeviceModel", "SerialNumber", "ProblemDescription",
                "RequestDate", "FinalCost", "Age", "PaymentStatus", "BalanceDue"
            };
            if (ColumnIsEmpty(grid, "BranchName")) hidden.Add("BranchName");

            var headers = new Dictionary<string, string>
            {
                { "RequestNumber", "Request #" }, { "CustomerName", "Customer" },
                { "DeviceType", "Device" }, { "BranchName", "Branch" },
                { "ExpectedCompletionDate", "Target Date" }, { "EstimatedCost", "Estimate" },
                { "AssignedTechnicians", "Technician" }, { "PaymentStatus", "Payment" },
                { "BalanceDue", "Balance Due" }, { "Age", "Age" }
            };
            var sizing = new Dictionary<string, int[]>
            {
                { "RequestNumber", new[] { 105, 12 } }, { "CustomerName", new[] { 100, 12 } },
                { "DeviceType", new[] { 70, 8 } }, { "BranchName", new[] { 75, 8 } },
                { "Status", new[] { 80, 9 } }, { "AssignedTechnicians", new[] { 105, 12 } },
                { "Age", new[] { 60, 7 } }, { "ExpectedCompletionDate", new[] { 90, 10 } },
                { "EstimatedCost", new[] { 90, 10 } }, { "PaymentStatus", new[] { 80, 9 } },
                { "BalanceDue", new[] { 90, 10 } }
            };

            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.Visible = !hidden.Contains(column.Name);
                string header;
                if (headers.TryGetValue(column.Name, out header)) column.HeaderText = header;
                if (column.Name == "EstimatedCost" || column.Name == "FinalCost" || column.Name == "BalanceDue")
                    column.DefaultCellStyle.Format = "C2";
                if (column.Name == "FinalCost") column.DefaultCellStyle.NullValue = "Not set";

                int[] dimensions;
                if (sizing.TryGetValue(column.Name, out dimensions))
                {
                    column.MinimumWidth = dimensions[0];
                    if (column.Name == "RequestNumber" || column.Name == "CustomerName")
                    {
                        column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                        column.Width = column.Name == "RequestNumber" ? 125 : 120;
                    }
                    else
                    {
                        column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                        column.FillWeight = dimensions[1];
                    }
                }
                column.ToolTipText = column.HeaderText;
            }

            var order = new[]
            {
                "RequestNumber", "CustomerName", "DeviceType", "BranchName", "Status",
                "AssignedTechnicians", "Age", "ExpectedCompletionDate", "EstimatedCost",
                "PaymentStatus", "BalanceDue"
            };
            int index = 0;
            foreach (var name in order)
                if (grid.Columns.Contains(name)) grid.Columns[name].DisplayIndex = index++;

            // Keep the request number and customer visible while scrolling sideways.
            if (grid.Columns.Contains("RequestNumber")) grid.Columns["RequestNumber"].Frozen = true;
            if (grid.Columns.Contains("CustomerName")) grid.Columns["CustomerName"].Frozen = true;
        }
    }

    public class ServiceRequestItem
    {
        public int ServiceRequestId { get; set; }
        public string RequestNumber { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string DeviceType { get; set; }
        public string DeviceBrand { get; set; }
        public string DeviceModel { get; set; }
        public string SerialNumber { get; set; }
        public int? BranchId { get; set; }
        public string BranchName { get; set; }
        public string ProblemDescription { get; set; }
        public string Status { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime? ActualCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public decimal? FinalCost { get; set; }
        public string PaymentStatus { get; set; }
        public decimal BalanceDue { get; set; }
        public string AssignedTechnicians { get; set; }
        public string Remarks { get; set; }

        // ---- Display helpers (calculated on the client, never sent to the API) ----
        [System.ComponentModel.Browsable(false)]
        public bool IsClosed
        {
            get { return Status == "Completed" || Status == "Cancelled"; }
        }

        [System.ComponentModel.Browsable(false)]
        public int AgeDays
        {
            get { return Math.Max(0, (int)(DateTime.UtcNow - RequestDate.ToUniversalTime()).TotalDays); }
        }

        public string Age
        {
            get
            {
                if (IsClosed) return "\u2014";
                int days = AgeDays;
                if (days == 0) return "Today";
                return days == 1 ? "1 day" : days + " days";
            }
        }

        [System.ComponentModel.Browsable(false)]
        public bool IsStale
        {
            get { return !IsClosed && Status == "Pending" && AgeDays >= 3; }
        }

        [System.ComponentModel.Browsable(false)]
        public bool IsOverdue
        {
            get
            {
                return !IsClosed && ExpectedCompletionDate.HasValue &&
                    ExpectedCompletionDate.Value.ToLocalTime().Date < DateTime.Today;
            }
        }
    }

    public class NewRepairRequestForm : Form
    {
        private readonly ApiClient _client = new ApiClient();
        private readonly string _companyPath;
        private readonly List<ServiceTypeItem> _providedServiceTypes;
        private readonly ComboBox _existingCustomer = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label _loyaltyBadge = new Label
        {
            Text = "Loyalty: New customer (not yet enrolled)",
            Height = 28,
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
            BackColor = UiTheme.BlueSoft,
            ForeColor = UiTheme.Blue,
            Font = UiTheme.Face(8.75F, System.Drawing.FontStyle.Bold),
            Padding = new Padding(10, 0, 10, 0)
        };
        private List<CustomerLoyaltyItem> _loyaltyAccounts = new List<CustomerLoyaltyItem>();
        private readonly ComboBox _existingDevice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _customerName = new TextBox();
        private readonly TextBox _customerPhone = new TextBox();
        private readonly TextBox _customerEmail = new TextBox();
        private readonly ComboBox _deviceType = new ComboBox();
        private readonly TextBox _brand = new TextBox();
        private readonly TextBox _model = new TextBox();
        private readonly TextBox _serial = new TextBox();
        private readonly ComboBox _serviceTypes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly DateTimePicker _expectedDate = new DateTimePicker { Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };
        private readonly TextBox _problem = new TextBox();
        private readonly TextBox _estimate = new TextBox { Text = "0.00" };
        private readonly TextBox _remarks = new TextBox();
        private bool _loadingLookups;
        public CreateServiceRequestData Request { get; private set; }

        public NewRepairRequestForm(List<ServiceTypeItem> serviceTypes = null)
        {
            _providedServiceTypes = serviceTypes;
            _companyPath = _client.CompanyPath;
            Text = "New Repair Request";
            AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;   // resizable, so nothing is clipped on small screens or high DPI
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new System.Drawing.Size(1040, 760);
            MinimumSize = new System.Drawing.Size(900, 640);
            BackColor = UiTheme.Canvas;
            Font = UiTheme.Face(9.5F);
            _estimate.ReadOnly = true;
            _estimate.BackColor = UiTheme.BlueSoft;
            _estimate.ForeColor = UiTheme.Blue;
            _estimate.Font = UiTheme.Face(10F, System.Drawing.FontStyle.Bold);

            // Sensible default turnaround (3 days). Untick the box to leave it blank.
            _expectedDate.Value = DateTime.Today.AddDays(3);
            _expectedDate.Checked = true;

            _deviceType.Items.AddRange(PCServicesSystem.Controllers.ServiceTypeMetaStore.GetAllDeviceTypes().ToArray());
            _deviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            _serviceTypes.DropDownHeight = 220;
            _serviceTypes.IntegralHeight = false;
            _problem.Multiline = true;
            _problem.ScrollBars = ScrollBars.Vertical;
            _problem.Height = 84;
            _remarks.Multiline = true;
            _remarks.ScrollBars = ScrollBars.Vertical;
            _remarks.Height = 76;

            foreach (var input in new Control[]
            {
                _existingCustomer, _existingDevice, _deviceType, _serviceTypes, _customerName,
                _customerPhone, _customerEmail, _brand, _model, _serial, _estimate, _expectedDate
            })
            {
                var textBox = input as TextBox;
                if (textBox != null) UiTheme.StyleInput(textBox);
                var comboBox = input as ComboBox;
                if (comboBox != null) UiTheme.StyleInput(comboBox);
                input.Height = 34;
            }
            _problem.Font = UiTheme.Face(9.5F);
            _remarks.Font = UiTheme.Face(9.5F);

            var left = NewColumn();
            AddRow(left, "Customer", _existingCustomer);
            _loyaltyBadge.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _loyaltyBadge.Margin = new Padding(0, 6, 0, 2);
            left.Controls.Add(_loyaltyBadge);
            AddRow(left, "Customer name", _customerName);
            AddRow(left, "Phone number", _customerPhone);
            AddRow(left, "Email (optional)", _customerEmail);
            AddRow(left, "Customer device", _existingDevice);
            AddRow(left, "Device type", _deviceType);
            AddRow(left, "Brand", _brand);
            AddRow(left, "Model", _model);
            AddRow(left, "Serial number (optional)", _serial);

            var right = NewColumn();
            AddRow(right, "Service type", _serviceTypes);
            AddRow(right, "Problem description", _problem);
            AddPair(right, "Estimated cost", _estimate, "Expected completion", _expectedDate);
            AddRow(right, "Remarks (optional)", _remarks);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(22, 18, 22, 16),
                BackColor = UiTheme.Canvas
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.Margin = new Padding(0, 0, 12, 0);
            right.Margin = new Padding(12, 0, 0, 0);
            body.Controls.Add(CreateSectionCard("CUSTOMER & DEVICE", left), 0, 0);
            body.Controls.Add(CreateSectionCard("REPAIR DETAILS", right), 1, 0);

            var save = new Button
            {
                Text = "Create Request",
                Width = 140,
                Height = 38,
                Margin = new Padding(6, 0, 0, 0),
                DialogResult = DialogResult.OK,
                BackColor = UiTheme.Blue,
                ForeColor = System.Drawing.Color.White,
                FlatStyle = FlatStyle.Flat
            };
            UiTheme.StylePrimary(save);
            save.Click += Save_Click;
            var cancel = new Button { Text = "Cancel", Width = 100, Height = 38, Margin = new Padding(6, 0, 0, 0), DialogResult = DialogResult.Cancel };
            UiTheme.StyleSecondary(cancel);

            // Buttons stay pinned to the bottom-right however the window is sized.
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 68,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(24, 14, 24, 12),
                BackColor = UiTheme.Surface
            };
            footer.Controls.Add(cancel);
            footer.Controls.Add(save);

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(UiTheme.CreatePageHeader("Create repair request", "Add customer and device details, choose services, and describe the repair."));
            AcceptButton = save;
            CancelButton = cancel;

            _existingCustomer.SelectedIndexChanged += async (s, e) => await OnCustomerChangedAsync();
            _existingDevice.SelectedIndexChanged += (s, e) => OnDeviceChanged();
            _serviceTypes.SelectedIndexChanged += (s, e) => RecalculateEstimateFromServices();
            Shown += async (s, e) => await LoadLookupsAsync();
            FormClosing += ValidateClosing;
            FormClosed += (s, e) => _client.Dispose();
        }

        private static TableLayoutPanel NewColumn()
        {
            var column = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows,
                BackColor = UiTheme.Surface,
                Padding = new Padding(2, 0, 2, 4)
            };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            return column;
        }

        private static Panel CreateSectionCard(string title, Control content)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Surface,
                Padding = new Padding(18, 14, 18, 16),
                Margin = new Padding(0, 0, 8, 0)
            };
            var heading = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 34,
                ForeColor = UiTheme.Blue,
                Font = UiTheme.Face(9F, System.Drawing.FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            content.Dock = DockStyle.Fill;
            card.Controls.Add(content);
            card.Controls.Add(heading);
            card.Paint += (s, e) =>
            {
                using (var border = new Pen(UiTheme.Border))
                    e.Graphics.DrawRectangle(border, 0, 0, card.Width - 1, card.Height - 1);
            };
            return card;
        }

        private static Label NewCaption(string text, Padding margin)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Margin = margin,
                Font = UiTheme.Face(9F, System.Drawing.FontStyle.Bold),
                ForeColor = UiTheme.Text
            };
        }

        private static void AddRow(TableLayoutPanel column, string label, Control field)
        {
            column.Controls.Add(NewCaption(label, new Padding(0, 10, 0, 3)));
            field.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = new Padding(0);
            column.Controls.Add(field);
        }

        private static void AddPair(TableLayoutPanel column, string leftLabel, Control leftField, string rightLabel, Control rightField)
        {
            var pair = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0)
            };
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            leftField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            rightField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            leftField.Margin = new Padding(0, 0, 6, 0);
            rightField.Margin = new Padding(6, 0, 0, 0);
            pair.Controls.Add(NewCaption(leftLabel, new Padding(0, 10, 0, 3)), 0, 0);
            pair.Controls.Add(NewCaption(rightLabel, new Padding(6, 10, 0, 3)), 1, 0);
            pair.Controls.Add(leftField, 0, 1);
            pair.Controls.Add(rightField, 1, 1);
            column.Controls.Add(pair);
        }

        private async Task LoadLookupsAsync()
        {
            _loadingLookups = true;
            var lookupErrors = new List<string>();
            try
            {
                var customerItems = new List<CustomerItem> { new CustomerItem { CustomerId = 0, FullName = "(New Customer)" } };
                try
                {
                    var existingCustomers = await _client.GetAsync<List<CustomerItem>>(_companyPath + "customers");
                    if (existingCustomers != null) customerItems.AddRange(existingCustomers);
                }
                catch (Exception ex) { lookupErrors.Add("Customers: " + ex.Message); }
                try
                {
                    _loyaltyAccounts = await _client.GetAsync<List<CustomerLoyaltyItem>>(_companyPath + "customer-loyalty")
                        ?? new List<CustomerLoyaltyItem>();
                }
                catch { _loyaltyAccounts = new List<CustomerLoyaltyItem>(); }
                _existingCustomer.DataSource = customerItems;
                _existingCustomer.DisplayMember = "FullName";
                _existingCustomer.ValueMember = "CustomerId";

                var services = _providedServiceTypes;
                if (services == null)
                {
                    try { services = await _client.GetAsync<List<ServiceTypeItem>>(_companyPath + "service-types"); }
                    catch (Exception ex)
                    {
                        services = new List<ServiceTypeItem>();
                        lookupErrors.Add("Service types: " + ex.Message);
                    }
                }
                _serviceTypes.Items.Clear();
                foreach (var svc in (services ?? new List<ServiceTypeItem>()).Where(s => s.IsActive))
                    _serviceTypes.Items.Add(new ServiceTypeChoice(svc));
                _serviceTypes.SelectedIndex = -1;
                RecalculateEstimateFromServices();
            }
            finally
            {
                _loadingLookups = false;
                ResetDeviceList();
            }

            if (lookupErrors.Count > 0)
                MessageBox.Show(this,
                    "Some lists could not be loaded, so this form may be incomplete:\r\n\r\n" +
                    string.Join("\r\n", lookupErrors),
                    "New Repair Request", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private async Task OnCustomerChangedAsync()
        {
            if (_loadingLookups) return;
            var customer = _existingCustomer.SelectedItem as CustomerItem;
            bool isNewCustomer = customer == null || customer.CustomerId == 0;
            _customerName.ReadOnly = !isNewCustomer;
            _customerPhone.ReadOnly = !isNewCustomer;
            _customerEmail.ReadOnly = !isNewCustomer;

            if (isNewCustomer)
            {
                _loyaltyBadge.Text = "Loyalty: New customer (not yet enrolled)";
                _customerName.Clear();
                _customerPhone.Clear();
                _customerEmail.Clear();
                ResetDeviceList();
                return;
            }

            var loyalty = _loyaltyAccounts.FirstOrDefault(x => x.CustomerId == customer.CustomerId);
            _loyaltyBadge.Text = loyalty != null
                ? string.Format("Loyalty: {0}  •  {1:N0} pts  (view only)", string.IsNullOrWhiteSpace(loyalty.MembershipLevel) ? "Bronze" : loyalty.MembershipLevel, loyalty.PointsBalance)
                : "Loyalty: Standard  •  0 pts  (not enrolled — view only)";

            _customerName.Text = customer.FullName ?? string.Empty;
            _customerPhone.Text = customer.ContactNumber ?? string.Empty;
            _customerEmail.Text = customer.Email ?? string.Empty;

            var deviceChoices = new List<CustomerDeviceItem>
            {
                new CustomerDeviceItem { DeviceId = 0, DeviceType = "(New Device)", Brand = "", Model = "" }
            };
            try
            {
                var devices = await _client.GetAsync<List<CustomerDeviceItem>>(_companyPath + "customers/" + customer.CustomerId + "/devices");
                if (devices != null) deviceChoices.AddRange(devices);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not load this customer's devices: " + ex.Message,
                    "New Repair Request", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            _existingDevice.DataSource = deviceChoices;
            _existingDevice.DisplayMember = "DisplayLabel";
            _existingDevice.ValueMember = "DeviceId";
        }

        private void ResetDeviceList()
        {
            _existingDevice.DataSource = new List<CustomerDeviceItem>
            {
                new CustomerDeviceItem { DeviceId = 0, DeviceType = "(New Device)", Brand = "", Model = "" }
            };
            _existingDevice.DisplayMember = "DisplayLabel";
            _existingDevice.ValueMember = "DeviceId";
        }

        private void OnDeviceChanged()
        {
            var device = _existingDevice.SelectedItem as CustomerDeviceItem;
            bool isNewDevice = device == null || device.DeviceId == 0;
            _deviceType.Enabled = isNewDevice;
            _brand.ReadOnly = !isNewDevice;
            _model.ReadOnly = !isNewDevice;
            _serial.ReadOnly = !isNewDevice;

            if (isNewDevice)
            {
                _deviceType.SelectedIndex = -1;
                _brand.Clear();
                _model.Clear();
                _serial.Clear();
            }
            else
            {
                // Older devices may have a free-text type that is not in the list; keep it selectable.
                if (!string.IsNullOrWhiteSpace(device.DeviceType) && !_deviceType.Items.Contains(device.DeviceType))
                    _deviceType.Items.Add(device.DeviceType);
                _deviceType.SelectedItem = device.DeviceType;
                _brand.Text = device.Brand ?? string.Empty;
                _model.Text = device.Model ?? string.Empty;
                _serial.Text = device.SerialNumber ?? string.Empty;
            }
        }

        private void RecalculateEstimateFromServices()
        {
            var choice = _serviceTypes.SelectedItem as ServiceTypeChoice;
            decimal estimate = choice == null ? 0m : choice.Item.ServiceFee;
            _estimate.Text = estimate.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture);
        }

        private void Save_Click(object sender, EventArgs e)
        {
            var customer = _existingCustomer.SelectedItem as CustomerItem;
            var device = _existingDevice.SelectedItem as CustomerDeviceItem;
            var selectedService = _serviceTypes.SelectedItem as ServiceTypeChoice;
            var estimate = selectedService == null ? 0m : selectedService.Item.ServiceFee;
            var selectedServiceIds = selectedService == null
                ? new List<int>()
                : new List<int> { selectedService.Item.ServiceTypeId };

            Request = new CreateServiceRequestData
            {
                CustomerId = customer != null ? customer.CustomerId : 0,
                DeviceId = device != null && device.DeviceId > 0 ? (int?)device.DeviceId : null,
                BranchId = null,
                CustomerFullName = _customerName.Text.Trim(),
                CustomerContactNumber = _customerPhone.Text.Trim(),
                CustomerEmail = _customerEmail.Text.Trim(),
                DeviceType = _deviceType.Text.Trim(),
                DeviceBrand = _brand.Text.Trim(),
                DeviceModel = _model.Text.Trim(),
                SerialNumber = _serial.Text.Trim(),
                ProblemDescription = _problem.Text.Trim(),
                ExpectedCompletionDate = _expectedDate.Checked ? (DateTime?)_expectedDate.Value.Date : null,
                EstimatedCost = estimate,
                ServiceTypeIds = selectedServiceIds,
                Remarks = _remarks.Text.Trim()
            };
        }

        private void ValidateClosing(object sender, FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK) return;
            if (Request == null)
            {
                e.Cancel = true;
                return;
            }
            if (Request.CustomerId == 0 && (string.IsNullOrWhiteSpace(Request.CustomerFullName) ||
                (string.IsNullOrWhiteSpace(Request.CustomerContactNumber) && string.IsNullOrWhiteSpace(Request.CustomerEmail))))
            {
                MessageBox.Show(this, "Enter the customer name and a phone number or email address.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (!string.IsNullOrWhiteSpace(Request.CustomerEmail) &&
                !System.Text.RegularExpressions.Regex.IsMatch(Request.CustomerEmail, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show(this, "Enter a valid customer email address.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (!Request.DeviceId.HasValue && (string.IsNullOrWhiteSpace(Request.DeviceType) ||
                string.IsNullOrWhiteSpace(Request.DeviceBrand) || string.IsNullOrWhiteSpace(Request.DeviceModel)))
            {
                MessageBox.Show(this, "Complete the device type, brand, and model fields.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (_serviceTypes.Items.Count > 0 && (Request.ServiceTypeIds == null || Request.ServiceTypeIds.Count == 0))
            {
                MessageBox.Show(this, "Select a service type.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (!string.IsNullOrWhiteSpace(Request.CustomerContactNumber) &&
                !System.Text.RegularExpressions.Regex.IsMatch(Request.CustomerContactNumber, @"^[0-9+()\-\s]{7,20}$"))
            {
                MessageBox.Show(this, "Enter a valid phone number (digits, spaces, +, -, parentheses; 7-20 characters).", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (Request.CustomerId == 0 && Request.CustomerFullName.Length < 2)
            {
                MessageBox.Show(this, "Enter the customer's full name.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (!string.IsNullOrWhiteSpace(Request.ProblemDescription) && Request.ProblemDescription.Length < 10)
            {
                MessageBox.Show(this, "Describe the problem in at least 10 characters so the technician knows what to look at.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            if (string.IsNullOrWhiteSpace(Request.ProblemDescription) || Request.EstimatedCost < 0)
            {
                MessageBox.Show(this, "Enter a problem description and a valid non-negative estimated cost.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        }

        private sealed class ServiceTypeChoice
        {
            public ServiceTypeItem Item { get; private set; }
            public ServiceTypeChoice(ServiceTypeItem item) { Item = item; }
            public override string ToString()
            {
                return Item.ServiceName + " (" + Item.ServiceFee.ToString("C2") + ")";
            }
        }
    }

    public class CreateServiceRequestData
    {
        public int CustomerId { get; set; }
        public int? DeviceId { get; set; }
        public int? BranchId { get; set; }
        public string CustomerFullName { get; set; }
        public string CustomerContactNumber { get; set; }
        public string CustomerEmail { get; set; }
        public string DeviceType { get; set; }
        public string DeviceBrand { get; set; }
        public string DeviceModel { get; set; }
        public string SerialNumber { get; set; }
        public string ProblemDescription { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public decimal EstimatedCost { get; set; }
        public List<int> ServiceTypeIds { get; set; }
        public string Remarks { get; set; }
    }
}