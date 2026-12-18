using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem
{
    public class UpdateServiceStatusForm : Form
    {
        private readonly ApiClient _client = new ApiClient();
        private readonly string _path;
        private readonly int _requestId;
        private readonly int _currentUserId;
        private readonly ComboBox _status = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _operator = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _remarks = new TextBox();

        public UpdateServiceStatusForm(int requestId, int currentUserId = 0, string currentStatus = null)
        {
            _requestId = requestId;
            _currentUserId = currentUserId;
            _path = _client.CompanyPath;
            Text = "Update Repair Status"; Size = new Size(540, 390); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(UiTheme.CreatePageHeader("Update repair status", "Change the workflow stage and keep an audit trail."));
            Controls.Add(new Label { Text = "New status", Location = new Point(28, 112), Size = new Size(450, 20), ForeColor = UiTheme.Text, Font = UiTheme.Face(9.5F, FontStyle.Bold) });
            if (CurrentSession.Role == UserRole.Technician)
                _status.Items.AddRange(new object[] { "In Progress", "On Hold", "Ready for Pickup" });
            else if (CurrentSession.Role == UserRole.Staff)
                _status.Items.AddRange(new object[] { "Completed", "Cancelled" });
            else
                _status.Items.AddRange(new object[] { "Pending", "Approved", "In Progress", "On Hold", "Ready for Pickup", "Completed", "Cancelled" });
            if (!string.IsNullOrWhiteSpace(currentStatus) && _status.Items.Contains(currentStatus))
                _status.SelectedItem = currentStatus;
            else
                _status.SelectedIndex = 0;
            _status.Location = new Point(28, 134); _status.Size = new Size(460, 32); UiTheme.StyleInput(_status); Controls.Add(_status);
            Controls.Add(new Label { Text = "Changed by", Location = new Point(28, 178), Size = new Size(450, 20), ForeColor = UiTheme.Text, Font = UiTheme.Face(9.5F, FontStyle.Bold) });
            _operator.Location = new Point(28, 200); _operator.Size = new Size(460, 32); UiTheme.StyleInput(_operator); Controls.Add(_operator);
            SimpleServiceForm.AddField(this, "Notes", _remarks, 244, true);
            var save = new Button { Text = "Save Status", Location = new Point(270, 328), Size = new Size(105, 38) };
            var cancel = new Button { Text = "Cancel", Location = new Point(385, 328), Size = new Size(90, 38) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += async (s, e) => await SaveAsync(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            Shown += async (s, e) => await LoadOperatorsAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadOperatorsAsync()
        {
            try
            {
                _operator.DataSource = await _client.GetAsync<List<OperatorLookup>>(_path + "service-requests/operators");
                _operator.DisplayMember = "FullName"; _operator.ValueMember = "UserId";
                if (_currentUserId > 0)
                {
                    _operator.SelectedValue = _currentUserId;
                    _operator.Enabled = false;
                }
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Repair Status", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task SaveAsync()
        {
            if (_operator.SelectedValue == null) { MessageBox.Show(this, "An active user is required to record the status change.", "Repair Status", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                await _client.PutAsync(_path + "service-requests/" + _requestId + "/status", new UpdateRepairStatusData
                { Status = _status.Text, ChangedByUserId = (int)_operator.SelectedValue, Remarks = _remarks.Text.Trim() });
                DialogResult = DialogResult.OK; Close();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Repair Status", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    public class ServiceWorkEntryForm : Form
    {
        private readonly ApiClient _client = new ApiClient();
        private readonly string _path;
        private readonly int _requestId;
        private readonly int _assignedTechnicianId;
        private readonly ComboBox _technician = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _description = new TextBox { Multiline = true };
        private readonly TextBox _remarks = new TextBox();

        public ServiceWorkEntryForm(int requestId, int assignedTechnicianId = 0)
        {
            _requestId = requestId;
            _assignedTechnicianId = assignedTechnicianId;
            _path = _client.CompanyPath;
            Text = "Record Work Performed"; Size = new Size(560, 460); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(UiTheme.CreatePageHeader("Log repair work", "Document work performed and technician notes."));
            Controls.Add(new Label { Text = "Assigned technician", Location = new Point(28, 112), Size = new Size(470, 20), ForeColor = UiTheme.Text, Font = UiTheme.Face(9.5F, FontStyle.Bold) });
            _technician.Location = new Point(28, 134); _technician.Size = new Size(470, 32); UiTheme.StyleInput(_technician); Controls.Add(_technician);
            SimpleServiceForm.AddField(this, "Work performed", _description, 178, true);
            SimpleServiceForm.AddField(this, "Remarks", _remarks, 278);
            var save = new Button { Text = "Save Work Log", Location = new Point(265, 366), Size = new Size(120, 38) };
            var cancel = new Button { Text = "Cancel", Location = new Point(395, 366), Size = new Size(90, 38) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += async (s, e) => await SaveAsync(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            Shown += async (s, e) => await LoadTechniciansAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadTechniciansAsync()
        {
            try
            {
                _technician.DisplayMember = "FullName"; _technician.ValueMember = "UserId";
                _technician.DataSource = await _client.GetAsync<List<TechnicianItem>>(_path + "technician-assignments/technicians");
                if (_assignedTechnicianId > 0)
                {
                    _technician.SelectedValue = _assignedTechnicianId;
                    _technician.Enabled = false;
                }
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Work Log", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task SaveAsync()
        {
            if (_technician.SelectedValue == null || string.IsNullOrWhiteSpace(_description.Text))
            { MessageBox.Show(this, "Select an assigned technician and describe the work performed.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                await _client.PostAsync(_path + "service-requests/" + _requestId + "/history", new AddServiceHistoryData
                { TechnicianId = (int)_technician.SelectedValue, Description = _description.Text.Trim(), ServiceCost = 0m, Remarks = _remarks.Text.Trim() });
                DialogResult = DialogResult.OK; Close();
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Work Log", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    public class UpdateRepairStatusData
    {
        public string Status { get; set; }
        public int ChangedByUserId { get; set; }
        public string Remarks { get; set; }
    }

    public class AddServiceHistoryData
    {
        public int TechnicianId { get; set; }
        public string Description { get; set; }
        public decimal ServiceCost { get; set; }
        public string Remarks { get; set; }
    }

    /// <summary>Rounded status pill (Pending, In Progress, Completed...) using the same colours as the grids.</summary>
    internal sealed class StatusBadge : Control
    {
        private string _text = string.Empty;

        internal StatusBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = UiTheme.Surface;
            Height = 28;
            Width = 80;
            Margin = new Padding(14, 8, 0, 0);
        }

        internal string Value
        {
            set
            {
                _text = value ?? string.Empty;
                using (var font = UiTheme.Face(9F, FontStyle.Bold))
                    Width = Math.Max(60, TextRenderer.MeasureText(_text, font).Width + 28);
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_text.Length == 0) return;
            Color back, fore;
            UiTheme.GetBadgeColors(_text, out back, out fore);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var pill = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiTheme.RoundedRect(pill, Height / 2))
            using (var brush = new SolidBrush(back))
                e.Graphics.FillPath(brush, path);
            using (var font = UiTheme.Face(9F, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, _text, font, pill, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>A small titled card of label/value rows. Row = { label, value, optional style }.
    /// Styles: "strong", "good" (green), "bad" (red), "wrap" (two-line value).</summary>
    internal sealed class InfoCard : Panel
    {
        private readonly Label _title = new Label();
        private readonly TableLayoutPanel _rows = new TableLayoutPanel();
        private readonly ToolTip _tip = new ToolTip();

        internal InfoCard(string title)
        {
            BackColor = UiTheme.Surface;
            Padding = new Padding(16, 10, 14, 8);
            Margin = new Padding(0, 0, 10, 10);
            Dock = DockStyle.Fill;
            DoubleBuffered = true;

            _title.Text = title.ToUpperInvariant();
            _title.Font = UiTheme.Face(8F, FontStyle.Bold);
            _title.ForeColor = UiTheme.Muted;
            _title.Dock = DockStyle.Top;
            _title.Height = 22;

            _rows.Dock = DockStyle.Fill;
            _rows.ColumnCount = 2;
            _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84F));
            _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            Controls.Add(_rows);
            Controls.Add(_title);
        }

        internal void SetRows(IList<string[]> rows)
        {
            _rows.SuspendLayout();
            _rows.Controls.Clear();
            _rows.RowStyles.Clear();
            _rows.RowCount = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                var style = rows[i].Length > 2 ? rows[i][2] : string.Empty;
                bool wrap = style == "wrap";
                _rows.RowStyles.Add(new RowStyle(SizeType.Absolute, wrap ? 44F : 22F));

                _rows.Controls.Add(new Label
                {
                    Text = rows[i][0],
                    ForeColor = UiTheme.Muted,
                    Font = UiTheme.Face(9F),
                    AutoSize = false,
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    TextAlign = wrap ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft
                }, 0, i);

                var value = new Label
                {
                    Text = rows[i][1],
                    AutoSize = false,
                    AutoEllipsis = !wrap,
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    ForeColor = style == "bad" ? UiTheme.Danger : style == "good" ? UiTheme.Success : UiTheme.Text,
                    Font = UiTheme.Face(9.5F, (style == "strong" || style == "good" || style == "bad") ? FontStyle.Bold : FontStyle.Regular),
                    TextAlign = wrap ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft
                };
                _tip.SetToolTip(value, rows[i][1]);
                _rows.Controls.Add(value, 1, i);
            }
            _rows.ResumeLayout(true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var border = new Pen(UiTheme.Border))
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }
    }

    public class ServiceRequestDetailsForm : Form
    {
        private readonly ApiClient _client = new ApiClient();
        private readonly string _path;
        private readonly int _requestId;
        private ServiceRequestDetailItem _detail;
        private readonly Label _title = new Label();
        private readonly Label _subtitle = new Label();
        private readonly StatusBadge _badge = new StatusBadge();
        private readonly InfoCard _customerCard = new InfoCard("Customer");
        private readonly InfoCard _deviceCard = new InfoCard("Device");
        private readonly InfoCard _billingCard = new InfoCard(CurrentSession.Role == UserRole.Technician ? "Repair Summary" : "Billing");
        private readonly InfoCard _scheduleCard = new InfoCard("Schedule");
        private readonly InfoCard _issueCard = new InfoCard("Reported issue");
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 8) };
        private readonly TabPage _tabTimeline;
        private readonly TabPage _tabPastRequests;
        private readonly TabPage _tabServices;
        private readonly TabPage _tabStatus;
        private readonly TabPage _tabAssignments;
        private readonly TabPage _tabWork;
        private readonly TabPage _tabPayments;
        private readonly Button _btnPay;
        private readonly Button _btnStatus;
        private readonly Button _btnWork;
        private readonly TimelineView _timeline = new TimelineView();
        private readonly DataGridView _pastRequestsGrid = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _servicesGrid = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _statusGrid = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _assignmentsGrid = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _workGrid = ServiceManagementForm.CreateGridForExternal();
        private readonly DataGridView _paymentsGrid = ServiceManagementForm.CreateGridForExternal();

        public ServiceRequestDetailsForm(int requestId)
        {
            _requestId = requestId;
            _path = _client.CompanyPath;
            Text = "Service Request Details";
            Size = new Size(1060, 780);
            MinimumSize = new Size(920, 640);
            StartPosition = FormStartPosition.CenterParent;
            UiTheme.ApplyForm(this);

            // Header: request number + status pill + metadata subtitle, plus role-based actions on the right.
            var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = UiTheme.Surface };
            _title.Text = "Loading request...";
            _title.Font = UiTheme.Face(16F, FontStyle.Bold);
            _title.ForeColor = UiTheme.Text;
            _title.AutoSize = true;
            _title.Margin = new Padding(0);
            _badge.Visible = false;
            var titleRow = new FlowLayoutPanel
            {
                Location = new Point(26, 12),
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            titleRow.Controls.Add(_title);
            titleRow.Controls.Add(_badge);
            _subtitle.Font = UiTheme.Face(9F);
            _subtitle.ForeColor = UiTheme.Muted;
            _subtitle.Location = new Point(28, 56);
            _subtitle.Size = new Size(560, 22);

            var headerActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8, 26, 20, 12),
                BackColor = Color.Transparent
            };

            bool isTech = CurrentSession.Role == UserRole.Technician;
            bool isStaff = CurrentSession.Role == UserRole.Staff;

            if (isTech)
            {
                _btnStatus = new Button { Text = "Update status", AutoSize = true, MinimumSize = new Size(116, 36), Margin = new Padding(8, 0, 0, 0) };
                Theme.ApplyPrimaryButton(_btnStatus);
                _btnStatus.Click += async (s, e) => await UpdateStatusAsync();
                headerActions.Controls.Add(_btnStatus);

                _btnWork = new Button { Text = "Log work", AutoSize = true, MinimumSize = new Size(100, 36), Margin = new Padding(8, 0, 0, 0) };
                Theme.ApplyOutlineButton(_btnWork);
                _btnWork.Click += async (s, e) => await LogWorkAsync();
                headerActions.Controls.Add(_btnWork);
            }
            else if (isStaff)
            {
                var btnAssign = new Button { Text = "Assign technician", AutoSize = true, MinimumSize = new Size(132, 36), Margin = new Padding(8, 0, 0, 0) };
                Theme.ApplyPrimaryButton(btnAssign);
                btnAssign.Click += async (s, e) => await AssignTechnicianAsync();
                headerActions.Controls.Add(btnAssign);
            }

            header.Controls.Add(headerActions);
            header.Controls.Add(titleRow);
            header.Controls.Add(_subtitle);
            _subtitle.BringToFront();
            header.Paint += (s, e) =>
            {
                using (var accent = new SolidBrush(UiTheme.Blue)) e.Graphics.FillRectangle(accent, 0, 0, 4, header.Height);
                using (var line = new Pen(UiTheme.Border)) e.Graphics.DrawLine(line, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            // Four info cards across, the reported issue underneath.
            var cards = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 276,
                ColumnCount = 4,
                RowCount = 2,
                Padding = new Padding(16, 14, 6, 0),
                BackColor = UiTheme.Canvas
            };
            for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            cards.RowStyles.Add(new RowStyle(SizeType.Absolute, 144F));
            cards.RowStyles.Add(new RowStyle(SizeType.Absolute, 114F));
            cards.Controls.Add(_customerCard, 0, 0);
            cards.Controls.Add(_deviceCard, 1, 0);
            cards.Controls.Add(_billingCard, 2, 0);
            cards.Controls.Add(_scheduleCard, 3, 0);
            cards.Controls.Add(_issueCard, 0, 1);
            cards.SetColumnSpan(_issueCard, 4);

            if (isTech)
            {
                _tabServices = AddTab(_tabs, "Services", _servicesGrid);
                _tabWork = AddTab(_tabs, "Work Logs", _workGrid);
            }
            else
            {
                _tabPastRequests = AddTab(_tabs, "Past Requests", _pastRequestsGrid);
                _tabServices = AddTab(_tabs, "Services", _servicesGrid);
                _tabStatus = AddTab(_tabs, "Status History", _statusGrid);
                _tabAssignments = AddTab(_tabs, "Assignments", _assignmentsGrid);
                _tabWork = AddTab(_tabs, "Work Logs", _workGrid);
                _tabPayments = AddTab(_tabs, "Payments", _paymentsGrid);
            }
            var tabHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 8), BackColor = UiTheme.Canvas };
            tabHost.Controls.Add(_tabs);

            // Close stays pinned bottom-right at any window size.
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(16, 10, 16, 8),
                BackColor = UiTheme.Surface
            };
            var close = new Button { Text = "Close", Size = new Size(100, 34) };
            UiTheme.StyleSecondary(close);
            close.Click += (s, e) => Close();
            footer.Controls.Add(close);

            Controls.Add(tabHost);
            Controls.Add(cards);
            Controls.Add(footer);
            Controls.Add(header);

            Shown += async (s, e) => await LoadDetailAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private static TabPage AddTab(TabControl tabs, string title, DataGridView grid)
        {
            var page = new TabPage(title) { BackColor = Color.White, Padding = new Padding(8) };
            grid.Dock = DockStyle.Fill;
            // Hide technical ID columns and align numeric/currency headers to match cell values.
            grid.DataBindingComplete += (s, e) =>
            {
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    if (column.Name.Length > 2 && column.Name.EndsWith("Id", StringComparison.Ordinal))
                    {
                        column.Visible = false;
                        continue;
                    }
                    bool isMoney = column.Name.IndexOf("Fee", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   column.Name.IndexOf("Cost", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   column.Name.IndexOf("Price", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   column.Name.IndexOf("Total", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   column.Name.IndexOf("Amount", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isMoney || column.Name.Equals("Quantity", StringComparison.OrdinalIgnoreCase))
                    {
                        column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                        column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                        if (isMoney) column.DefaultCellStyle.Format = "C2";
                    }
                }
            };
            page.Controls.Add(grid);
            tabs.TabPages.Add(page);
            return page;
        }

        private async Task UpdateStatusAsync()
        {
            if (_detail == null) return;
            using (var dlg = new UpdateServiceStatusForm(_requestId, CurrentSession.UserId, _detail.Status))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await LoadDetailAsync();
            }
        }

        private async Task AssignTechnicianAsync()
        {
            using (var dlg = new AssignTechnicianForm(_requestId))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await LoadDetailAsync();
            }
        }

        private async Task LogWorkAsync()
        {
            using (var dlg = new ServiceWorkEntryForm(_requestId, CurrentSession.UserId))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await LoadDetailAsync();
            }
        }

        private async Task EditCustomerAsync()
        {
            if (_detail == null || _detail.CustomerId <= 0) return;
            try
            {
                var customer = await _client.GetAsync<CustomerItem>(_path + "customers/" + _detail.CustomerId);
                if (customer == null) return;

                using (var dlg = new Form
                {
                    Text = "Edit customer",
                    Size = new Size(440, 360),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    BackColor = Theme.CardBg,
                    Font = Theme.BodyFont
                })
                {
                    var txtName = new TextBox { Location = new Point(24, 42), Width = 376, Text = customer.FullName ?? string.Empty };
                    var txtPhone = new TextBox { Location = new Point(24, 102), Width = 376, Text = customer.ContactNumber ?? string.Empty };
                    var txtEmail = new TextBox { Location = new Point(24, 162), Width = 376, Text = customer.Email ?? string.Empty };
                    var txtAddress = new TextBox { Location = new Point(24, 222), Width = 376, Text = customer.Address ?? string.Empty };
                    Theme.ApplyInput(txtName); Theme.ApplyInput(txtPhone); Theme.ApplyInput(txtEmail); Theme.ApplyInput(txtAddress);

                    var ok = new Button { Text = "Save changes", Location = new Point(190, 272), Size = new Size(116, 36) };
                    var cancel = new Button { Text = "Cancel", Location = new Point(312, 272), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                    Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                    ok.Click += async (s, e) =>
                    {
                        if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtPhone.Text) || string.IsNullOrWhiteSpace(txtEmail.Text))
                        {
                            MessageBox.Show(dlg, "Full name, phone number, and email are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        try
                        {
                            await _client.PutAsync(_path + "customers/" + _detail.CustomerId, new
                            {
                                FullName = txtName.Text.Trim(),
                                ContactNumber = txtPhone.Text.Trim(),
                                Email = txtEmail.Text.Trim(),
                                Address = string.IsNullOrWhiteSpace(txtAddress.Text) ? "Online / Home Service" : txtAddress.Text.Trim()
                            });
                            dlg.DialogResult = DialogResult.OK;
                            dlg.Close();
                        }
                        catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Edit customer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    };

                    dlg.Controls.AddRange(new Control[]
                    {
                        new Label { Text = "Full name", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtName,
                        new Label { Text = "Phone number", Location = new Point(24, 80), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtPhone,
                        new Label { Text = "Email address", Location = new Point(24, 140), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtEmail,
                        new Label { Text = "Address", Location = new Point(24, 200), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtAddress,
                        ok, cancel
                    });
                    dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        await LoadDetailAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Edit customer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task RecordPaymentAsync()
        {
            if (_detail == null || _detail.BalanceDue <= 0m) return;
            using (var dlg = new Form
            {
                Text = "Record payment — " + _detail.RequestNumber,
                Size = new Size(420, 320),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.CardBg,
                Font = Theme.BodyFont
            })
            {
                var txtAmount = new TextBox { Location = new Point(24, 44), Width = 356, Text = _detail.BalanceDue.ToString("0.00", CultureInfo.CurrentCulture) };
                Theme.ApplyInput(txtAmount);

                var cboMethod = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(24, 106), Width = 356 };
                cboMethod.Items.AddRange(new object[] { "Cash", "Card", "E-Wallet", "Bank Transfer" });
                cboMethod.SelectedIndex = 0;
                Theme.ApplyInput(cboMethod);

                var txtRef = new TextBox { Location = new Point(24, 168), Width = 356 };
                Theme.ApplyInput(txtRef);

                var ok = new Button { Text = "Record payment", Location = new Point(160, 224), Size = new Size(124, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(292, 224), Size = new Size(88, 36), DialogResult = DialogResult.Cancel };
                Theme.ApplyPrimaryButton(ok); Theme.ApplyOutlineButton(cancel);

                ok.Click += async (s, e) =>
                {
                    decimal amt;
                    string err;
                    if (!Theme.ValidateMoney(txtAmount.Text, out amt, out err))
                    {
                        MessageBox.Show(dlg, err, "Invalid amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (amt <= 0m || amt > _detail.BalanceDue)
                    {
                        MessageBox.Show(dlg, "Amount must be between 0.01 and the balance due (" + Money(_detail.BalanceDue) + ").", "Payment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    try
                    {
                        await _client.PostAsync(_path + "payments", new CreatePaymentItem
                        {
                            ServiceRequestId = _requestId,
                            RecordedByUserId = CurrentSession.UserId,
                            Amount = amt,
                            PaymentMethod = cboMethod.Text,
                            PaymentStatus = "Paid",
                            ReferenceNumber = string.IsNullOrWhiteSpace(txtRef.Text) ? null : txtRef.Text.Trim()
                        });
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    catch (Exception ex) { MessageBox.Show(dlg, ex.Message, "Payment", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };

                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Amount to pay (Balance: " + Money(_detail.BalanceDue) + ")", Location = new Point(24, 20), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtAmount,
                    new Label { Text = "Payment method", Location = new Point(24, 82), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, cboMethod,
                    new Label { Text = "Reference no. (optional)", Location = new Point(24, 144), AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.SmallBoldFont }, txtRef,
                    ok, cancel
                });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    await LoadDetailAsync();
            }
        }

        private void PrintClaimStub()
        {
            if (_detail == null) return;
            using (var doc = new PrintDocument())
            {
                doc.DocumentName = "Claim Stub - " + _detail.RequestNumber;
                doc.PrintPage += (s, e) =>
                {
                    float y = 40;
                    using (var h1 = Theme.Font(15F, FontStyle.Bold))
                    using (var body = Theme.Font(10F))
                    using (var bold = Theme.Font(10F, FontStyle.Bold))
                    {
                        e.Graphics.DrawString("PC SERVICES SYSTEM — REPAIR CLAIM STUB", h1, Brushes.Black, 40, y); y += 34;
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 16;
                        e.Graphics.DrawString("Request No.: " + _detail.RequestNumber, bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Customer: " + _detail.CustomerName + " (" + Dash(_detail.CustomerContactNumber) + ")", body, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Device: " + (_detail.DeviceType + " " + _detail.DeviceBrand + " " + _detail.DeviceModel).Trim(), body, Brushes.Black, 40, y); y += 22;
                        if (!string.IsNullOrWhiteSpace(_detail.SerialNumber)) { e.Graphics.DrawString("Serial No.: " + _detail.SerialNumber, body, Brushes.Black, 40, y); y += 22; }
                        e.Graphics.DrawString("Reported Issue: " + Dash(_detail.ProblemDescription), body, Brushes.Black, new RectangleF(40, y, 500, 60)); y += 64;
                        e.Graphics.DrawString("Estimate / Total: " + Money(_detail.FinalCost ?? _detail.EstimatedCost) + "   |   Balance Due: " + Money(_detail.BalanceDue), bold, Brushes.Black, 40, y); y += 22;
                        e.Graphics.DrawString("Drop-off: " + _detail.RequestDate.ToLocalTime().ToString("MMM d, yyyy") + "   |   Expected: " + (_detail.ExpectedCompletionDate.HasValue ? _detail.ExpectedCompletionDate.Value.ToLocalTime().ToString("MMM d, yyyy") : "\u2014"), body, Brushes.Black, 40, y); y += 32;
                        e.Graphics.DrawLine(Pens.Gray, 40, y, 540, y); y += 12;
                        e.Graphics.DrawString("Please present this claim stub when picking up your device.", body, Brushes.DimGray, 40, y);
                    }
                };
                using (var preview = new PrintPreviewDialog { Document = doc, Width = 780, Height = 560 })
                    preview.ShowDialog(this);
            }
        }

        // Change the currency here once if you want a different symbol or culture.
        private static string Money(decimal amount)
        {
            return amount.ToString("C2");
        }

        private static string Dash(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "\u2014" : value;
        }

        private static string[] Row(string label, string value, string style = "")
        {
            return new[] { label, value, style };
        }

        private async Task LoadDetailAsync()
        {
            try
            {
                var detail = await _client.GetAsync<ServiceRequestDetailItem>(_path + "service-requests/" + _requestId);
                if (detail == null) return;
                _detail = detail;

                bool closed = detail.Status == "Completed" || detail.Status == "Cancelled";
                Text = "Request " + detail.RequestNumber;
                _title.Text = detail.RequestNumber;
                _badge.Value = detail.Status;
                _badge.Visible = true;
                _subtitle.Text = "Created " + detail.RequestDate.ToLocalTime().ToString("MMM d, yyyy h:mm tt") +
                    (string.IsNullOrWhiteSpace(detail.BranchName) ? "" : "   \u2022   Branch: " + detail.BranchName) +
                    (string.IsNullOrWhiteSpace(detail.CreatedByUserName) ? "" : "   \u2022   By: " + detail.CreatedByUserName);

                var technicians = (detail.Assignments ?? new List<RequestAssignmentLineItem>())
                    .Select(a => a.TechnicianName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct()
                    .ToList();

                var pastRequests = new List<ServiceRequestItem>();
                string tierLabel = "Standard";
                string customerStatus = "New";
                try
                {
                    var allReqs = await _client.GetAsync<List<ServiceRequestItem>>(_path + "service-requests");
                    if (allReqs != null)
                    {
                        var custReqs = allReqs.Where(r => r.CustomerId == detail.CustomerId).OrderByDescending(r => r.RequestDate).ToList();
                        pastRequests = custReqs.Where(r => r.ServiceRequestId != detail.ServiceRequestId).ToList();
                        var lastVisit = custReqs.Select(r => r.RequestDate).DefaultIfEmpty(detail.RequestDate).Max();
                        if ((DateTime.UtcNow - lastVisit).TotalDays > 90) customerStatus = "Inactive";
                        else if (custReqs.Count >= 2) customerStatus = "Returning";
                        else customerStatus = "New";
                    }
                }
                catch { }
                try
                {
                    var loyalty = await _client.GetAsync<List<CustomerLoyaltyItem>>(_path + "customer-loyalty");
                    var match = loyalty?.FirstOrDefault(l => l.CustomerId == detail.CustomerId);
                    if (match != null && !string.IsNullOrWhiteSpace(match.MembershipLevel))
                        tierLabel = match.MembershipLevel + " (" + match.PointsBalance + " pts)";
                }
                catch { }

                if (CurrentSession.Role == UserRole.Technician)
                {
                    _customerCard.SetRows(new List<string[]>
                    {
                        Row("Name", Dash(detail.CustomerName), "strong"),
                        Row("Phone", Dash(detail.CustomerContactNumber)),
                        Row("Email", Dash(detail.CustomerEmail)),
                        Row("Branch", Dash(detail.BranchName))
                    });
                }
                else
                {
                    _customerCard.SetRows(new List<string[]>
                    {
                        Row("Name", Dash(detail.CustomerName), "strong"),
                        Row("Phone", Dash(detail.CustomerContactNumber)),
                        Row("Email", Dash(detail.CustomerEmail)),
                        Row("Tier / Status", tierLabel + " \u2022 " + customerStatus, customerStatus == "Returning" ? "good" : "")
                    });
                }
                _deviceCard.SetRows(new List<string[]>
                {
                    Row("Type", Dash(detail.DeviceType), "strong"),
                    Row("Brand", Dash(detail.DeviceBrand)),
                    Row("Model", Dash(detail.DeviceModel)),
                    Row("Serial", Dash(detail.SerialNumber))
                });
                bool isTech = CurrentSession.Role == UserRole.Technician;
                var services = detail.Services ?? new List<RequestServiceLineItem>();
                var statuses = detail.StatusHistories ?? new List<RequestStatusHistoryLineItem>();
                var assigns = detail.Assignments ?? new List<RequestAssignmentLineItem>();
                var works = detail.ServiceHistories ?? new List<RequestWorkHistoryLineItem>();
                var payments = detail.Payments ?? new List<RequestPaymentLineItem>();

                if (isTech)
                {
                    _billingCard.SetRows(new List<string[]>
                    {
                        Row("Stage", Dash(detail.Status), "strong"),
                        Row("Services", services.Count + " item(s)"),
                        Row("Work logs", works.Count + " entry(s)"),
                        Row("Branch", Dash(detail.BranchName))
                    });
                }
                else
                {
                    decimal totalCost = detail.FinalCost ?? detail.EstimatedCost;
                    bool isPaidInFull = detail.BalanceDue <= 0m;
                    _billingCard.SetRows(new List<string[]>
                    {
                        Row("Total cost", Money(totalCost), "strong"),
                        Row("Paid", Money(detail.TotalPaid)),
                        Row("Balance", isPaidInFull ? "Paid in full" : Money(detail.BalanceDue), isPaidInFull ? "good" : "bad"),
                        Row("Status", isPaidInFull ? "Settled" : ((detail.Status == "Ready for Pickup" || detail.Status == "Completed") ? "Ready to collect" : "Pending completion"))
                    });
                }
                if (_btnPay != null)
                    _btnPay.Visible = false;
                if (_btnStatus != null) _btnStatus.Visible = !closed;
                if (_btnWork != null) _btnWork.Visible = !closed;
                _scheduleCard.SetRows(new List<string[]>
                {
                    Row("Requested", detail.RequestDate.ToLocalTime().ToString("d")),
                    Row("Expected", detail.ExpectedCompletionDate.HasValue ? detail.ExpectedCompletionDate.Value.ToLocalTime().ToString("d") : "\u2014"),
                    Row("Completed", detail.ActualCompletionDate.HasValue ? detail.ActualCompletionDate.Value.ToLocalTime().ToString("g") : "\u2014"),
                    Row("Technician", technicians.Count == 0 ? "Not assigned" : string.Join(", ", technicians),
                        technicians.Count == 0 && !closed ? "bad" : "strong")
                });
                _issueCard.SetRows(new List<string[]>
                {
                    Row("Issue", Dash(detail.ProblemDescription), "wrap"),
                    Row("Remarks", Dash(detail.Remarks))
                });

                if (_tabPastRequests != null) _tabPastRequests.Text = "Past Requests (" + pastRequests.Count + ")";
                _tabServices.Text = "Services (" + services.Count + ")";
                if (_tabStatus != null) _tabStatus.Text = "Status History (" + statuses.Count + ")";
                if (_tabAssignments != null) _tabAssignments.Text = "Assignments (" + assigns.Count + ")";
                _tabWork.Text = "Work Logs (" + works.Count + ")";
                if (_tabPayments != null) _tabPayments.Text = "Payments (" + payments.Count + ")";

                if (!isTech)
                {
                    _pastRequestsGrid.DataSource = pastRequests.Select(r => new
                    {
                        Request = r.RequestNumber,
                        Device = (r.DeviceBrand + " " + r.DeviceModel).Trim(),
                        Issue = r.ProblemDescription,
                        Status = r.Status,
                        Date = r.RequestDate.ToLocalTime().ToString("MMM d, yyyy"),
                        Total = r.FinalCost ?? r.EstimatedCost
                    }).ToList();
                    _statusGrid.DataSource = statuses;
                    _assignmentsGrid.DataSource = assigns;
                    _paymentsGrid.DataSource = payments;
                }
                _servicesGrid.DataSource = services;
                if (isTech && _servicesGrid.Columns["ServiceFee"] != null) _servicesGrid.Columns["ServiceFee"].Visible = false;
                _workGrid.DataSource = works;
                if (_workGrid.Columns["ServiceCost"] != null) _workGrid.Columns["ServiceCost"].Visible = false;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Service Request Details", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
