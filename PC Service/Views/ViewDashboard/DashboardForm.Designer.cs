
namespace PCServicesSystem
{
    partial class DashboardForm
    {
        private System.ComponentModel.IContainer components = null;

        private System.Windows.Forms.Panel sidebarPanel;
        private System.Windows.Forms.Panel headerPanel;
        private System.Windows.Forms.Panel contentPanel;

        private System.Windows.Forms.Label lblBrand;
        private System.Windows.Forms.Label lblPageTitle;
        private System.Windows.Forms.Label lblDate;
        private System.Windows.Forms.Label lblAdmin;

        private System.Windows.Forms.Button btnDashboard;
        private System.Windows.Forms.Button btnRepairRequests;
        private System.Windows.Forms.Button btnServices;
        private System.Windows.Forms.Button btnPayments;
        private System.Windows.Forms.Button btnInquiries;
        private System.Windows.Forms.Button btnFeedbackComplaints;
        private System.Windows.Forms.Button btnReports;
        private System.Windows.Forms.Button btnUsers;
        private System.Windows.Forms.Button btnSettings;
        private System.Windows.Forms.Button btnInventory;
        private System.Windows.Forms.Button btnCustomerLoyalty;
        private System.Windows.Forms.Button btnServiceHistory;
        private System.Windows.Forms.Button btnTechnicianAssignments;
        private System.Windows.Forms.Button btnBranches;
        private System.Windows.Forms.Button btnLogout;

        private System.Windows.Forms.Panel cardNew;
        private System.Windows.Forms.Panel cardPending;
        private System.Windows.Forms.Panel cardProgress;
        private System.Windows.Forms.Panel cardReady;

        private System.Windows.Forms.Label lblNewRequests;
        private System.Windows.Forms.Label lblPendingRepairs;
        private System.Windows.Forms.Label lblInProgress;
        private System.Windows.Forms.Label lblReadyPickup;

        private System.Windows.Forms.Label lblTableTitle;
        private System.Windows.Forms.Label lblQuickTitle;

        private System.Windows.Forms.DataGridView dgvRecentRequests;

        private System.Windows.Forms.Button btnNewRepair;
        private System.Windows.Forms.Button btnRecordPayment;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
                components.Dispose();

            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();

            this.sidebarPanel = new System.Windows.Forms.Panel();
            this.headerPanel = new System.Windows.Forms.Panel();
            this.contentPanel = new System.Windows.Forms.Panel();

            this.lblBrand = new System.Windows.Forms.Label();
            this.lblPageTitle = new System.Windows.Forms.Label();
            this.lblDate = new System.Windows.Forms.Label();
            this.lblAdmin = new System.Windows.Forms.Label();

            this.btnDashboard = new System.Windows.Forms.Button();
            this.btnRepairRequests = new System.Windows.Forms.Button();
            this.btnServices = new System.Windows.Forms.Button();
            this.btnPayments = new System.Windows.Forms.Button();
            this.btnInquiries = new System.Windows.Forms.Button();
            this.btnFeedbackComplaints = new System.Windows.Forms.Button();
            this.btnReports = new System.Windows.Forms.Button();
            this.btnUsers = new System.Windows.Forms.Button();
            this.btnSettings = new System.Windows.Forms.Button();
            this.btnInventory = new System.Windows.Forms.Button();
            this.btnCustomerLoyalty = new System.Windows.Forms.Button();
            this.btnServiceHistory = new System.Windows.Forms.Button();
            this.btnTechnicianAssignments = new System.Windows.Forms.Button();
            this.btnBranches = new System.Windows.Forms.Button();
            this.btnLogout = new System.Windows.Forms.Button();

            this.cardNew = new System.Windows.Forms.Panel();
            this.cardPending = new System.Windows.Forms.Panel();
            this.cardProgress = new System.Windows.Forms.Panel();
            this.cardReady = new System.Windows.Forms.Panel();

            this.lblNewRequests = new System.Windows.Forms.Label();
            this.lblPendingRepairs = new System.Windows.Forms.Label();
            this.lblInProgress = new System.Windows.Forms.Label();
            this.lblReadyPickup = new System.Windows.Forms.Label();

            this.lblTableTitle = new System.Windows.Forms.Label();
            this.lblQuickTitle = new System.Windows.Forms.Label();

            this.dgvRecentRequests = new System.Windows.Forms.DataGridView();

            this.btnNewRepair = new System.Windows.Forms.Button();
            this.btnRecordPayment = new System.Windows.Forms.Button();

            this.SuspendLayout();

            // FORM
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1400, 900);
            this.MinimumSize = new System.Drawing.Size(900, 650);
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "PC Service";
            this.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);
            this.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.Load += new System.EventHandler(this.DashboardForm_Load);

            // SIDEBAR
            this.sidebarPanel.Dock = System.Windows.Forms.DockStyle.Left;
            this.sidebarPanel.Width = 252;
            this.sidebarPanel.AutoScroll = true;
            this.sidebarPanel.BackColor = System.Drawing.Color.White;

            // BRAND
            this.lblBrand.Text = "PC  /  SERVICES";
            this.lblBrand.Font = new System.Drawing.Font(
                "Segoe UI", 17F, System.Drawing.FontStyle.Bold);
            this.lblBrand.ForeColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.lblBrand.Location = new System.Drawing.Point(25, 28);
            this.lblBrand.Size = new System.Drawing.Size(216, 45);
            this.sidebarPanel.Controls.Add(this.lblBrand);

            // SIDEBAR BUTTONS
            SetupNavButton(btnDashboard, "View Dashboard", 115, true);
            SetupNavButton(btnRepairRequests, "Manage Service Request", 170);
            SetupNavButton(btnServices, "Manage Service Types", 225);
            SetupNavButton(btnPayments, "Manage Payment", 280);
            SetupNavButton(btnInquiries, "Inquiries", 335);
            SetupNavButton(btnFeedbackComplaints, "Record Feedback/Complaint", 390);
            SetupNavButton(btnReports, "View Sales Report", 445);
            SetupNavButton(btnUsers, "Manage Accounts", 500);
            SetupNavButton(btnSettings, "Manage Subscription", 555);
            SetupNavButton(btnInventory, "Inventory", 610);
            SetupNavButton(btnCustomerLoyalty, "Customer Loyalty", 665);
            SetupNavButton(btnServiceHistory, "View Service History", 720);
            SetupNavButton(btnTechnicianAssignments, "View Assign", 775);
            SetupNavButton(btnBranches, "Manage Branches", 830);

            this.btnDashboard.Click += btnDashboard_Click;
            this.btnRepairRequests.Click += btnRepairRequests_Click;
            this.btnServices.Click += btnServices_Click;
            this.btnPayments.Click += btnPayments_Click;
            this.btnInquiries.Click += btnInquiries_Click;
            this.btnFeedbackComplaints.Click += btnFeedbackComplaints_Click;
            this.btnReports.Click += btnReports_Click;
            this.btnUsers.Click += btnUsers_Click;
            this.btnSettings.Click += btnSettings_Click;
            btnRepairRequests.Text = "Manage Service Request";
            btnServices.Text = "Manage Service Types";
            btnReports.Text = "View Sales Report";
            btnUsers.Text = "Manage Accounts";
            btnSettings.Text = "Manage Subscription";
            btnTechnicianAssignments.Text = "View Assignments";
            btnBranches.Text = "Manage Branches";
            this.btnInventory.Click += btnInventory_Click;
            this.btnCustomerLoyalty.Click += btnCustomerLoyalty_Click;
            this.btnServiceHistory.Click += btnServiceHistory_Click;
            this.btnTechnicianAssignments.Click += btnTechnicianAssignments_Click;
            this.btnBranches.Click += btnBranches_Click;

            this.sidebarPanel.Controls.AddRange(new System.Windows.Forms.Control[]
            {
                btnDashboard, btnRepairRequests, btnServices, btnPayments,
                btnInquiries, btnFeedbackComplaints, btnReports, btnUsers, btnSettings,
                btnInventory, btnCustomerLoyalty, btnServiceHistory, btnTechnicianAssignments,
                btnBranches
            });

            // LOGOUT
            SetupNavButton(btnLogout, "Logout", 790);
            this.btnLogout.Click += btnLogout_Click;
            this.sidebarPanel.Controls.Add(btnLogout);

            // HEADER
            this.headerPanel.Dock = System.Windows.Forms.DockStyle.Top;
            this.headerPanel.Height = 82;
            this.headerPanel.BackColor = System.Drawing.Color.White;
            this.headerPanel.Padding = new System.Windows.Forms.Padding(30, 12, 30, 12);

            this.lblPageTitle.Text = "View Dashboard";
            this.lblPageTitle.Font = new System.Drawing.Font(
                "Segoe UI", 18F, System.Drawing.FontStyle.Bold);
            this.lblPageTitle.ForeColor = System.Drawing.Color.FromArgb(25, 40, 70);
            this.lblPageTitle.Location = new System.Drawing.Point(30, 14);
            this.lblPageTitle.Size = new System.Drawing.Size(500, 34);

            this.lblDate.ForeColor = System.Drawing.Color.FromArgb(115, 128, 148);
            this.lblDate.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.lblDate.Location = new System.Drawing.Point(32, 48);
            this.lblDate.Size = new System.Drawing.Size(350, 22);

            this.lblAdmin.Text = "ADMIN";
            this.lblAdmin.Font = new System.Drawing.Font(
                "Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.lblAdmin.ForeColor = System.Drawing.Color.FromArgb(35, 85, 160);
            this.lblAdmin.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.lblAdmin.BackColor = System.Drawing.Color.Transparent;
            this.lblAdmin.Location = new System.Drawing.Point(850, 24);
            this.lblAdmin.Size = new System.Drawing.Size(190, 32);
            this.lblAdmin.Anchor =
                System.Windows.Forms.AnchorStyles.Top |
                System.Windows.Forms.AnchorStyles.Right;

            this.headerPanel.Controls.AddRange(new System.Windows.Forms.Control[]
            {
                lblPageTitle, lblDate, lblAdmin
            });

            // MAIN CONTENT
            this.contentPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.contentPanel.AutoScroll = true;
            this.contentPanel.BackColor = System.Drawing.Color.FromArgb(248, 250, 252);

            // SUMMARY CARDS
            SetupCard(cardNew, "NEW REPAIR REQUESTS",
                lblNewRequests, 30, 35, "New requests received");

            SetupCard(cardPending, "PENDING REPAIRS",
                lblPendingRepairs, 285, 35, "Awaiting action");

            SetupCard(cardProgress, "IN PROGRESS",
                lblInProgress, 540, 35, "Currently being repaired");

            SetupCard(cardReady, "READY FOR PICKUP",
                lblReadyPickup, 795, 35, "Completed repairs");

            this.contentPanel.Controls.AddRange(new System.Windows.Forms.Control[]
            {
                cardNew, cardPending, cardProgress, cardReady
            });

            // TABLE TITLE
            this.lblTableTitle.Text = "Recent Repair Requests";
            this.lblTableTitle.Font = new System.Drawing.Font(
                "Segoe UI", 15F, System.Drawing.FontStyle.Bold);
            this.lblTableTitle.ForeColor = System.Drawing.Color.FromArgb(25, 40, 70);
            this.lblTableTitle.Location = new System.Drawing.Point(30, 205);
            this.lblTableTitle.Size = new System.Drawing.Size(400, 35);
            this.contentPanel.Controls.Add(lblTableTitle);

            // DATAGRIDVIEW
            this.dgvRecentRequests.Location = new System.Drawing.Point(30, 250);
            this.dgvRecentRequests.Size = new System.Drawing.Size(1050, 300);
            this.dgvRecentRequests.BackgroundColor = System.Drawing.Color.White;
            this.dgvRecentRequests.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.dgvRecentRequests.AllowUserToAddRows = false;
            this.dgvRecentRequests.AllowUserToDeleteRows = false;
            this.dgvRecentRequests.ReadOnly = true;
            this.dgvRecentRequests.RowHeadersVisible = false;
            this.dgvRecentRequests.SelectionMode =
                System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvRecentRequests.AutoSizeColumnsMode =
                System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvRecentRequests.EnableHeadersVisualStyles = false;
            this.dgvRecentRequests.ColumnHeadersHeight = 48;
            this.dgvRecentRequests.RowTemplate.Height = 46;
            this.dgvRecentRequests.ColumnHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.None;
            this.dgvRecentRequests.ColumnHeadersDefaultCellStyle.BackColor =
                System.Drawing.Color.FromArgb(235, 240, 248);
            this.dgvRecentRequests.ColumnHeadersDefaultCellStyle.ForeColor =
                System.Drawing.Color.FromArgb(35, 50, 75);
            this.dgvRecentRequests.ColumnHeadersDefaultCellStyle.Font =
                new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.dgvRecentRequests.DefaultCellStyle.Font =
                new System.Drawing.Font("Segoe UI", 9F);
            this.dgvRecentRequests.DefaultCellStyle.SelectionBackColor =
                System.Drawing.Color.FromArgb(220, 233, 250);
            this.dgvRecentRequests.DefaultCellStyle.SelectionForeColor =
                System.Drawing.Color.FromArgb(25, 40, 70);
            this.dgvRecentRequests.GridColor =
                System.Drawing.Color.FromArgb(235, 238, 243);

            this.dgvRecentRequests.Columns.Add("RequestID", "Request ID");
            this.dgvRecentRequests.Columns.Add("Customer", "Customer");
            this.dgvRecentRequests.Columns.Add("Device", "Device");
            this.dgvRecentRequests.Columns.Add("Issue", "Reported Issue");
            this.dgvRecentRequests.Columns.Add("Technician", "Technician");
            this.dgvRecentRequests.Columns.Add("Status", "Status");

            this.contentPanel.Controls.Add(dgvRecentRequests);

            // QUICK ACTIONS TITLE
            this.lblQuickTitle.Text = "Quick Actions";
            this.lblQuickTitle.Font = new System.Drawing.Font(
                "Segoe UI", 14F, System.Drawing.FontStyle.Bold);
            this.lblQuickTitle.ForeColor = System.Drawing.Color.FromArgb(25, 40, 70);
            this.lblQuickTitle.Location = new System.Drawing.Point(30, 585);
            this.lblQuickTitle.Size = new System.Drawing.Size(300, 35);
            this.contentPanel.Controls.Add(lblQuickTitle);

            // QUICK ACTION BUTTONS
            SetupActionButton(btnNewRepair, "+  New Repair Request", 30);
            SetupActionButton(btnRecordPayment, "+  Record Payment", 290);

            this.btnNewRepair.Click += btnNewRepair_Click;
            this.btnRecordPayment.Click += btnRecordPayment_Click;

            this.contentPanel.Controls.AddRange(new System.Windows.Forms.Control[]
            {
                btnNewRepair, btnRecordPayment
            });

            // ADD MAIN PANELS
            this.Controls.Add(this.contentPanel);
            this.Controls.Add(this.headerPanel);
            this.Controls.Add(this.sidebarPanel);

            this.ResumeLayout(false);
        }

        // SIDEBAR BUTTON DESIGN
        private void SetupNavButton(
            System.Windows.Forms.Button button,
            string text,
            int top,
            bool selected = false)
        {
            button.Text = text;
            button.Location = new System.Drawing.Point(12, top);
            button.Size = new System.Drawing.Size(214, 42);
            button.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = selected
                ? System.Drawing.Color.FromArgb(79, 70, 229)
                : System.Drawing.Color.FromArgb(15, 23, 42);
            button.ForeColor = selected
                ? System.Drawing.Color.White
                : System.Drawing.Color.FromArgb(203, 213, 225);
            button.Font = new System.Drawing.Font("Segoe UI", 9.5F, selected ? System.Drawing.FontStyle.Bold : System.Drawing.FontStyle.Regular);
            button.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            button.Padding = new System.Windows.Forms.Padding(16, 0, 0, 0);
            button.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            button.Cursor = System.Windows.Forms.Cursors.Hand;
        }

        // DASHBOARD CARD DESIGN
        private void SetupCard(
            System.Windows.Forms.Panel card,
            string title,
            System.Windows.Forms.Label value,
            int left,
            int top,
            string description)
        {
            card.Location = new System.Drawing.Point(left, top);
            card.Size = new System.Drawing.Size(245, 126);
            card.BackColor = System.Drawing.Color.White;
            card.BorderStyle = System.Windows.Forms.BorderStyle.None;
            card.Padding = new System.Windows.Forms.Padding(0);
            System.Drawing.Color accent = title.Contains("NEW") ? System.Drawing.Color.FromArgb(79, 70, 229) :
                title.Contains("PENDING") ? System.Drawing.Color.FromArgb(245, 158, 11) :
                title.Contains("PROGRESS") ? System.Drawing.Color.FromArgb(14, 165, 165) :
                System.Drawing.Color.FromArgb(34, 160, 107);
            card.Paint += (s, e) =>
            {
                using (var border = new System.Drawing.Pen(UiTheme.Border))
                    e.Graphics.DrawRectangle(border, 0, 0, card.Width - 1, card.Height - 1);
                using (var accentBrush = new System.Drawing.SolidBrush(accent))
                    e.Graphics.FillRectangle(accentBrush, 0, 0, 4, card.Height);
            };

            System.Windows.Forms.Label titleLabel =
                new System.Windows.Forms.Label();

            titleLabel.Text = title;
            titleLabel.Font = new System.Drawing.Font(
                "Segoe UI", 8F, System.Drawing.FontStyle.Bold);
            titleLabel.ForeColor = System.Drawing.Color.FromArgb(112, 125, 145);
            titleLabel.Location = new System.Drawing.Point(20, 14);
            titleLabel.Size = new System.Drawing.Size(205, 20);

            value.Text = "00";
            value.Font = new System.Drawing.Font(
                "Segoe UI", 28F, System.Drawing.FontStyle.Bold);
            value.ForeColor = accent;
            value.Location = new System.Drawing.Point(20, 36);
            value.Size = new System.Drawing.Size(200, 48);

            System.Windows.Forms.Label descriptionLabel =
                new System.Windows.Forms.Label();

            descriptionLabel.Text = description;
            descriptionLabel.Font = new System.Drawing.Font("Segoe UI", 8.75F);
            descriptionLabel.ForeColor = System.Drawing.Color.FromArgb(130, 140, 155);
            descriptionLabel.Location = new System.Drawing.Point(20, 92);
            descriptionLabel.Size = new System.Drawing.Size(205, 20);

            card.Controls.Add(titleLabel);
            card.Controls.Add(value);
            card.Controls.Add(descriptionLabel);
        }

        // QUICK ACTION BUTTON DESIGN
        private void SetupActionButton(
            System.Windows.Forms.Button button,
            string text,
            int left)
        {
            button.Text = text;
            button.Location = new System.Drawing.Point(left, 630);
            button.Size = new System.Drawing.Size(240, 50);
            button.BackColor = System.Drawing.Color.White;
            button.ForeColor = System.Drawing.Color.FromArgb(35, 85, 160);
            button.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button.FlatAppearance.BorderColor =
                System.Drawing.Color.FromArgb(210, 220, 235);
            button.Font = new System.Drawing.Font(
                "Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            button.Cursor = System.Windows.Forms.Cursors.Hand;
        }
    }
}
