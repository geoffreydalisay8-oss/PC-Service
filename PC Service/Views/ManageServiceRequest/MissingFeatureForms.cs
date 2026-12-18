using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class ServiceManagementForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly DataGridView _services = CreateGridForExternal();
        private readonly DataGridView _branches = CreateGridForExternal();
        private readonly Label _status = new Label();
        private readonly bool _showServices;
        private readonly bool _showBranches;

        public ServiceManagementForm(bool showServices = true, bool showBranches = true)
        {
            _showServices = showServices;
            _showBranches = showBranches;
            _client = new ApiClient();
            _path = _client.CompanyPath;
            Text = _showServices ? "Manage Service Types" : "Manage Branches";
            Size = new Size(1100, 700);
            MinimumSize = new Size(900, 600);
            BackColor = Color.FromArgb(238, 242, 248);

            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 10), Font = new Font("Segoe UI", 10F, FontStyle.Regular) };
            if (_showServices)
            {
                var servicePage = new TabPage("Service Types");
                servicePage.Controls.Add(CreateToolbar(AddServiceAsync, EditServiceAsync, RefreshAsync, _services));
                tabs.TabPages.Add(servicePage);
            }
            if (_showBranches)
            {
                var branchPage = new TabPage("Branches");
                branchPage.Controls.Add(CreateToolbar(AddBranchAsync, EditBranchAsync, RefreshAsync, _branches));
                tabs.TabPages.Add(branchPage);
            }

            _status.Dock = DockStyle.Bottom;
            _status.Height = 30;
            _status.Padding = new Padding(14, 8, 0, 0);
            _status.Font = new Font("Segoe UI", 9F);
            _status.ForeColor = UiTheme.Muted;
            Controls.Add(tabs);
            Controls.Add(_status);
            Controls.Add(UiTheme.CreatePageHeader(Text, _showServices ? "Maintain the service catalogue and pricing." : "Manage service locations for this company."));
            Shown += async (s, e) => await RefreshAsync(s, e);
            FormClosed += (s, e) => _client.Dispose();
        }

        private static Panel CreateToolbar(EventHandler add, EventHandler edit, Func<object, EventArgs, Task> refresh, DataGridView grid)
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };
            var panel = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.White };
            var addButton = new Button { Text = "+  Add", Size = new Size(110, 36), Location = new Point(12, 10), FlatStyle = FlatStyle.Flat, BackColor = UiTheme.Blue, ForeColor = Color.White };
            UiTheme.StylePrimary(addButton);
            addButton.Click += add;
            var editButton = new Button { Text = "Edit selected", Size = new Size(120, 36), Location = new Point(132, 10), FlatStyle = FlatStyle.Flat, BackColor = Color.White };
            UiTheme.StyleSecondary(editButton);
            editButton.Click += edit;
            var refreshButton = new Button { Text = "Refresh", Size = new Size(100, 36), Location = new Point(260, 10), FlatStyle = FlatStyle.Flat, BackColor = Color.White };
            UiTheme.StyleSecondary(refreshButton);
            refreshButton.Click += async (s, e) => await refresh(s, e);
            panel.Controls.Add(addButton);
            panel.Controls.Add(editButton);
            panel.Controls.Add(refreshButton);
            grid.Dock = DockStyle.Fill;
            page.Controls.Add(grid);
            page.Controls.Add(panel);
            return page;
        }

        private async Task RefreshAsync(object sender, EventArgs e)
        {
            try
            {
                int serviceCount = 0;
                int branchCount = 0;
                if (_showServices)
                {
                    var services = await _client.GetAsync<List<ServiceTypeItem>>(_path + "service-types");
                    _services.DataSource = services;
                    serviceCount = services.Count;
                }
                if (_showBranches)
                {
                    var branches = await _client.GetAsync<List<BranchItem>>(_path + "branches");
                    _branches.DataSource = branches;
                    branchCount = branches.Count;
                }
                _status.Text = (_showServices ? serviceCount + " service type(s)." : "") +
                    (_showBranches ? " " + branchCount + " branch(es)." : "").Trim();
            }
            catch (Exception error) { _status.Text = "Unable to load data."; ShowError(error); }
        }

        private async void AddServiceAsync(object sender, EventArgs e)
        {
            using (var form = new SimpleServiceForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync(_path + "service-types", form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void AddBranchAsync(object sender, EventArgs e)
        {
            using (var form = new SimpleBranchForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PostAsync(_path + "branches", form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void EditServiceAsync(object sender, EventArgs e)
        {
            var item = _services.CurrentRow == null ? null : _services.CurrentRow.DataBoundItem as ServiceTypeItem;
            if (item == null) { MessageBox.Show(this, "Select a service type first.", "Services", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new SimpleServiceForm(item))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PutAsync(_path + "service-types/" + item.ServiceTypeId, form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private async void EditBranchAsync(object sender, EventArgs e)
        {
            var item = _branches.CurrentRow == null ? null : _branches.CurrentRow.DataBoundItem as BranchItem;
            if (item == null) { MessageBox.Show(this, "Select a branch first.", "Branches", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new SimpleBranchForm(item))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { await _client.PutAsync(_path + "branches/" + item.BranchId, form.Data); await RefreshAsync(sender, e); }
                catch (Exception error) { ShowError(error); }
            }
        }

        private void ShowError(Exception error)
        {
            MessageBox.Show(this, error.Message, "Service and Branch Management", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static DataGridView CreateGridForExternal()
        {
            var grid = new DataGridView();
            UiTheme.StyleGrid(grid);
            return grid;
        }
    }

    public class SimpleServiceForm : Form
    {
        public ServiceTypeItem Data { get; private set; }
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly TextBox _fee = new TextBox { Text = "0.00" };

        public SimpleServiceForm(ServiceTypeItem existing = null)
        {
            Text = existing == null ? "Add Service Type" : "Edit Service Type"; Size = new Size(520, 310); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            if (existing != null) { _name.Text = existing.ServiceName; _description.Text = existing.Description; _fee.Text = existing.ServiceFee.ToString("0.00"); }
            AddField(this, "Service name", _name, 20);
            AddField(this, "Description", _description, 80, true);
            AddField(this, "Fee", _fee, 180);
            var save = new Button { Text = "Save", DialogResult = DialogResult.OK, Size = new Size(110, 38), Location = new Point(260, 230) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(110, 38), Location = new Point(380, 230) };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            FormClosing += (s, e) =>
            {
                decimal fee = 0;
                if (DialogResult == DialogResult.OK && (string.IsNullOrWhiteSpace(_name.Text) || !decimal.TryParse(_fee.Text, NumberStyles.Currency, CultureInfo.CurrentCulture, out fee)))
                { MessageBox.Show("Enter a name and valid fee."); e.Cancel = true; }
                else if (DialogResult == DialogResult.OK) Data = new ServiceTypeItem { ServiceTypeId = existing == null ? 0 : existing.ServiceTypeId, ServiceName = _name.Text.Trim(), Description = _description.Text.Trim(), ServiceFee = fee, IsActive = existing == null || existing.IsActive };
            };
        }
        public static void AddField(Control parent, string text, TextBox box, int top, bool multiline = false)
        { parent.Controls.Add(new Label { Text = text, Location = new Point(30, top), Size = new Size(420, 22) }); box.Location = new Point(30, top + 22); box.Size = new Size(430, multiline ? 70 : 25); box.Multiline = multiline; parent.Controls.Add(box); }
    }

    public class SimpleBranchForm : Form
    {
        public BranchItem Data { get; private set; }
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _address = new TextBox();
        private readonly TextBox _phone = new TextBox();
        public SimpleBranchForm(BranchItem existing = null)
        {
            Text = existing == null ? "Add Branch" : "Edit Branch"; Size = new Size(520, 350); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            if (existing != null) { _name.Text = existing.BranchName; _address.Text = existing.Address; _phone.Text = existing.ContactNumber; }
            SimpleServiceForm.AddField(this, "Branch name", _name, 20);
            SimpleServiceForm.AddField(this, "Address", _address, 80, true);
            SimpleServiceForm.AddField(this, "Contact number", _phone, 180);
            var save = new Button { Text = "Save", DialogResult = DialogResult.OK, Size = new Size(110, 38), Location = new Point(260, 270) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(110, 38), Location = new Point(380, 270) };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            FormClosing += (s, e) =>
            {
                if (DialogResult == DialogResult.OK && string.IsNullOrWhiteSpace(_name.Text)) { MessageBox.Show("Branch name is required."); e.Cancel = true; }
                else if (DialogResult == DialogResult.OK) Data = new BranchItem { BranchId = existing == null ? 0 : existing.BranchId, BranchName = _name.Text.Trim(), Address = _address.Text.Trim(), ContactNumber = _phone.Text.Trim(), IsActive = existing == null || existing.IsActive };
            };
        }
    }

    public class AssignTechnicianForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly int _serviceRequestId;
        private readonly ComboBox _technicians = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _remarks = new TextBox { Multiline = true };

        public AssignTechnicianForm(int serviceRequestId)
        {
            _serviceRequestId = serviceRequestId;
            _client = new ApiClient();
            _path = _client.CompanyPath;
            Text = "Assign Technician";
            Size = new Size(520, 300);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            UiTheme.StyleInput(_technicians);
            UiTheme.StyleInput(_remarks);

            Controls.Add(new Label { Text = "Technician", Location = new Point(30, 20), Size = new Size(430, 22) });
            _technicians.Location = new Point(30, 44); _technicians.Size = new Size(430, 25);
            Controls.Add(_technicians);
            Controls.Add(new Label { Text = "Remarks", Location = new Point(30, 82), Size = new Size(430, 22) });
            _remarks.Location = new Point(30, 106); _remarks.Size = new Size(430, 70);
            Controls.Add(_remarks);

            var save = new Button { Text = "Assign", DialogResult = DialogResult.None, Location = new Point(260, 220), Size = new Size(95, 36) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(365, 220), Size = new Size(95, 36) };
            Controls.Add(save); Controls.Add(cancel);
            AcceptButton = save; CancelButton = cancel;

            Shown += async (s, e) => await LoadAsync();
            save.Click += async (s, e) => await SaveAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async System.Threading.Tasks.Task LoadAsync()
        {
            try
            {
                var technicians = await _client.GetAsync<List<TechnicianItem>>(_path + "technician-assignments/technicians");
                _technicians.DataSource = technicians;
                _technicians.DisplayMember = "FullName";
                _technicians.ValueMember = "UserId";
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async System.Threading.Tasks.Task SaveAsync()
        {
            if (_technicians.SelectedValue == null) return;
            try
            {
                await _client.PostAsync(_path + "technician-assignments", new AssignTechnicianData
                {
                    ServiceRequestId = _serviceRequestId,
                    TechnicianId = (int)_technicians.SelectedValue,
                    Remarks = _remarks.Text.Trim()
                });
                DialogResult = DialogResult.OK;
                Close();
                MessageBox.Show(this, "Technician assigned successfully.", "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error)
            {
                DialogResult = DialogResult.None;
                MessageBox.Show(this, error.Message, "Assign Technician", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public class TechnicianItem { public int UserId { get; set; } public string FullName { get; set; } }
    public class AssignTechnicianData { public int ServiceRequestId { get; set; } public int TechnicianId { get; set; } public string Remarks { get; set; } }

    public class InventoryManagementForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(14, 7, 0, 0), ForeColor = UiTheme.Muted };
        private List<InventoryItem> _items = new List<InventoryItem>();
        private List<UserItem> _users = new List<UserItem>();

        public InventoryManagementForm()
        {
            _client = new ApiClient();
            Text = "Inventory";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var add = new Button { Text = "+ Add Item", Size = new Size(120, 34) };
            var movement = new Button { Text = "Receive / Use Stock", Size = new Size(155, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(95, 34) };
            UiTheme.StylePrimary(add); UiTheme.StyleSecondary(movement); UiTheme.StyleSecondary(refresh);
            add.Click += async (s, e) => await AddItemAsync();
            movement.Click += async (s, e) => await RecordMovementAsync();
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { add, movement, refresh });
            Controls.Add(_grid); Controls.Add(_status); Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Inventory", "Receive stock, record usage against repairs, and monitor reorder levels."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                _items = await _client.GetAsync<List<InventoryItem>>(_client.CompanyPath + "inventory-items");
                _users = new List<UserItem>
                {
                    new UserItem { UserId = CurrentSession.UserId, FullName = CurrentSession.Username }
                };
                _grid.DataSource = null;
                _grid.DataSource = _items;
                var lowStock = _items.FindAll(x => x.QuantityInStock <= x.ReorderLevel).Count;
                _status.Text = _items.Count + " item(s)  |  " + lowStock + " at or below reorder level";
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private async Task AddItemAsync()
        {
            using (var form = new InventoryItemEditorForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "inventory-items", form.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task RecordMovementAsync()
        {
            if (_grid.CurrentRow == null) { MessageBox.Show(this, "Select an item first.", "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (_users.Count == 0) { MessageBox.Show(this, "Create an active staff account before recording stock movements.", "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var item = _grid.CurrentRow.DataBoundItem as InventoryItem;
            using (var form = new InventoryMovementForm(item, _users))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "inventory-transactions", form.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Inventory", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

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

    public class InventoryItemEditorForm : Form
    {
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _category = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly TextBox _reorder = new TextBox { Text = "0" };
        private readonly TextBox _price = new TextBox { Text = "0.00" };
        public CreateInventoryItemData Data { get; private set; }

        public InventoryItemEditorForm()
        {
            Text = "Add Inventory Item"; Size = new Size(540, 390); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "Item name", _name, 12);
            SimpleServiceForm.AddField(this, "Category", _category, 68);
            SimpleServiceForm.AddField(this, "Description", _description, 124);
            SimpleServiceForm.AddField(this, "Reorder level", _reorder, 204);
            SimpleServiceForm.AddField(this, "Unit price", _price, 250);
            var note = new Label { Text = "Initial stock is recorded separately as a stock receipt.", Location = new Point(30, 302), Size = new Size(450, 24), ForeColor = UiTheme.Muted };
            Controls.Add(note);
            var save = new Button { Text = "Save Item", Location = new Point(270, 330), Size = new Size(105, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(385, 330), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
        }

        private void Save()
        {
            int reorder; decimal price;
            if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_category.Text) ||
                !int.TryParse(_reorder.Text, out reorder) || !decimal.TryParse(_price.Text, out price) || reorder < 0 || price < 0)
            { MessageBox.Show(this, "Enter a name, category, and valid non-negative reorder level and price.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new CreateInventoryItemData { ItemName = _name.Text.Trim(), Category = _category.Text.Trim(), Description = _description.Text.Trim(), QuantityInStock = 0, ReorderLevel = reorder, UnitPrice = price, IsActive = true };
            DialogResult = DialogResult.OK; Close();
        }
    }

    public class InventoryMovementForm : Form
    {
        private readonly ComboBox _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _user = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _quantity = new TextBox();
        private readonly TextBox _remarks = new TextBox();
        private readonly InventoryItem _item;
        public CreateInventoryTransactionData Data { get; private set; }

        public InventoryMovementForm(InventoryItem item, List<UserItem> users)
        {
            _item = item;
            Text = "Record Stock Movement"; Size = new Size(540, 330); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(new Label { Text = "Movement type", Location = new Point(30, 18), Size = new Size(430, 20) });
            _type.Items.AddRange(new object[] { "Received", "Used" }); _type.SelectedIndex = 0; _type.Location = new Point(30, 40); _type.Size = new Size(440, 28); UiTheme.StyleInput(_type); Controls.Add(_type);
            Controls.Add(new Label { Text = "Recorded by", Location = new Point(30, 78), Size = new Size(430, 20) });
            _user.DataSource = users; _user.DisplayMember = "FullName"; _user.ValueMember = "UserId"; _user.Location = new Point(30, 100); _user.Size = new Size(440, 28); UiTheme.StyleInput(_user); Controls.Add(_user);
            SimpleServiceForm.AddField(this, "Quantity", _quantity, 138);
            SimpleServiceForm.AddField(this, "Remarks", _remarks, 184);
            var save = new Button { Text = "Record", Location = new Point(270, 250), Size = new Size(95, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(375, 250), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            Text = "Stock Movement - " + item.ItemName;
        }

        private void Save()
        {
            int quantity;
            if (!int.TryParse(_quantity.Text, out quantity) || quantity <= 0 || _user.SelectedValue == null)
            { MessageBox.Show(this, "Select an operator and enter a positive quantity.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new CreateInventoryTransactionData { InventoryItemId = _item.InventoryItemId, PerformedByUserId = (int)_user.SelectedValue, TransactionType = _type.Text, Quantity = quantity, Remarks = _remarks.Text.Trim() };
            DialogResult = DialogResult.OK; Close();
        }
    }

    public class CreateInventoryItemData
    {
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string SKU { get; set; }
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; }
    }

    public class CreateInventoryTransactionData
    {
        public int InventoryItemId { get; set; }
        public int PerformedByUserId { get; set; }
        public int? ServiceRequestId { get; set; }
        public string TransactionType { get; set; }
        public int Quantity { get; set; }
        public string Remarks { get; set; }
    }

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

    public class LoyaltyPointsForm : Form
    {
        private readonly ComboBox _operator = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _points = new TextBox();
        private readonly TextBox _description = new TextBox();
        private readonly CustomerLoyaltyItem _account;
        private readonly string _type;
        public LoyaltyTransactionData Data { get; private set; }

        public LoyaltyPointsForm(CustomerLoyaltyItem account, List<UserItem> users, string type)
        {
            _account = account; _type = type;
            Text = type + " Points - " + account.CustomerName; Size = new Size(520, 300); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            Controls.Add(new Label { Text = "Recorded by", Location = new Point(30, 18), Size = new Size(430, 20) });
            _operator.DataSource = users; _operator.DisplayMember = "FullName"; _operator.ValueMember = "UserId"; _operator.Location = new Point(30, 40); _operator.Size = new Size(430, 28); UiTheme.StyleInput(_operator); Controls.Add(_operator);
            SimpleServiceForm.AddField(this, "Points", _points, 82);
            SimpleServiceForm.AddField(this, "Description", _description, 128);
            var save = new Button { Text = type, Location = new Point(270, 210), Size = new Size(90, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(370, 210), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
        }

        private void Save()
        {
            int points;
            if (!int.TryParse(_points.Text, out points) || points <= 0 || _operator.SelectedValue == null)
            { MessageBox.Show(this, "Select an operator and enter positive points.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new LoyaltyTransactionData { CustomerLoyaltyId = _account.CustomerLoyaltyId, PerformedByUserId = (int)_operator.SelectedValue, Points = points, TransactionType = _type, Description = _description.Text.Trim() };
            DialogResult = DialogResult.OK; Close();
        }
    }

    public class LoyaltyTransactionData
    {
        public int CustomerLoyaltyId { get; set; }
        public int PerformedByUserId { get; set; }
        public int Points { get; set; }
        public string TransactionType { get; set; }
        public string Description { get; set; }
    }

    public class ServiceHistoryForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();

        public ServiceHistoryForm()
        {
            _client = new ApiClient();
            Text = "View Service History";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            Controls.Add(_grid);
            _grid.Dock = DockStyle.Fill;
            Controls.Add(UiTheme.CreatePageHeader("Service History", "Recent work performed on customer service requests."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                var path = _client.CompanyPath + "reports/service-summary";
                if (CurrentSession.Role == UserRole.Technician) path += "?technicianId=" + CurrentSession.UserId;
                var summary = await _client.GetAsync<ServiceSummary>(path);
                _grid.DataSource = summary.RecentHistory;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Service History", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    public class TechnicianAssignmentsViewForm : Form
    {
        private readonly ApiClient _client;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();

        public TechnicianAssignmentsViewForm()
        {
            _client = new ApiClient();
            Text = "View Assignments";
            Size = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var update = new Button { Text = "Update Status", Size = new Size(115, 34), Visible = CurrentSession.Role == UserRole.Technician };
            var log = new Button { Text = "Log Work", Size = new Size(100, 34), Visible = CurrentSession.Role == UserRole.Technician };
            var refresh = new Button { Text = "Refresh", Size = new Size(90, 34) };
            UiTheme.StylePrimary(update); UiTheme.StyleSecondary(log); UiTheme.StyleSecondary(refresh);
            update.Click += async (s, e) => await UpdateSelectedStatusAsync();
            log.Click += async (s, e) => await LogSelectedWorkAsync();
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { update, log, refresh });
            Controls.Add(_grid); _grid.Dock = DockStyle.Fill; Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Assignments", CurrentSession.Role == UserRole.Technician
                ? "Review your assigned repairs, update progress, and record work."
                : "Review technician workloads and assigned service requests."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                var path = _client.CompanyPath + "technician-assignments";
                if (CurrentSession.Role == UserRole.Technician) path += "?technicianId=" + CurrentSession.UserId;
                _grid.DataSource = await _client.GetAsync<List<TechnicianAssignmentItem>>(path);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Technician Assignments", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task UpdateSelectedStatusAsync()
        {
            var assignment = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as TechnicianAssignmentItem;
            if (assignment == null) { MessageBox.Show(this, "Select an assignment first.", "Assignments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new UpdateServiceStatusForm(assignment.ServiceRequestId, CurrentSession.UserId))
                if (form.ShowDialog(this) == DialogResult.OK) await LoadAsync();
        }

        private async Task LogSelectedWorkAsync()
        {
            var assignment = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as TechnicianAssignmentItem;
            if (assignment == null) { MessageBox.Show(this, "Select an assignment first.", "Assignments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            using (var form = new ServiceWorkEntryForm(assignment.ServiceRequestId, assignment.TechnicianId))
                if (form.ShowDialog(this) == DialogResult.OK) await LoadAsync();
        }
    }

    public class InventoryItem
    {
        public int InventoryItemId { get; set; }
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public string SKU { get; set; }
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; }
    }

    public class CustomerLoyaltyItem
    {
        public int CustomerLoyaltyId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public int PointsBalance { get; set; }
        public string MembershipLevel { get; set; }
        public DateTime EnrollmentDate { get; set; }
    }

    public class ServiceSummary
    {
        public List<ServiceHistoryItem> RecentHistory { get; set; }
    }

    public class ServiceHistoryItem
    {
        public int ServiceHistoryId { get; set; }
        public int ServiceRequestId { get; set; }
        public string Description { get; set; }
        public DateTime PerformedDate { get; set; }
        public string TechnicianName { get; set; }
    }

    public class TechnicianAssignmentItem
    {
        public int TechnicianAssignmentId { get; set; }
        public int ServiceRequestId { get; set; }
        public int TechnicianId { get; set; }
        public string TechnicianName { get; set; }
        public string RequestNumber { get; set; }
        public string CustomerName { get; set; }
        public string DeviceType { get; set; }
        public string DeviceBrand { get; set; }
        public string DeviceModel { get; set; }
        public string ProblemDescription { get; set; }
        public string Status { get; set; }
        public DateTime? ExpectedCompletionDate { get; set; }
        public DateTime AssignedDate { get; set; }
        public string Remarks { get; set; }
    }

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

    public class SubscriptionEditorForm : Form
    {
        private readonly TextBox _name = new TextBox();
        private readonly TextBox _price = new TextBox();
        private readonly DateTimePicker _start = new DateTimePicker();
        private readonly DateTimePicker _end = new DateTimePicker();
        public SubscriptionItem Data { get; private set; }
        public SubscriptionEditorForm()
        {
            Text = "Add Subscription Plan"; Size = new Size(540, 360); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "Plan name", _name, 20); SimpleServiceForm.AddField(this, "Price", _price, 70);
            Controls.Add(new Label { Text = "Start date", Location = new Point(30, 120), Size = new Size(200, 20) }); _start.Location = new Point(30, 142); _start.Size = new Size(200, 28); Controls.Add(_start);
            Controls.Add(new Label { Text = "End date", Location = new Point(260, 120), Size = new Size(200, 20) }); _end.Location = new Point(260, 142); _end.Size = new Size(200, 28); _end.Value = DateTime.Today.AddYears(1); Controls.Add(_end);
            var save = new Button { Text = "Save Plan", Location = new Point(270, 220), Size = new Size(95, 36) }; var cancel = new Button { Text = "Cancel", Location = new Point(375, 220), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel); save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); }; Controls.Add(save); Controls.Add(cancel);
        }
        private void Save()
        {
            decimal price; if (string.IsNullOrWhiteSpace(_name.Text) || !decimal.TryParse(_price.Text, out price) || price < 0 || _end.Value.Date < _start.Value.Date) { MessageBox.Show(this, "Enter a plan name, non-negative price, and valid date range.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new SubscriptionItem { PlanName = _name.Text.Trim(), Price = price, StartDate = _start.Value, EndDate = _end.Value, Status = "Active" }; DialogResult = DialogResult.OK; Close();
        }
    }

    public class TermsEditorForm : Form
    {
        private readonly TextBox _title = new TextBox(); private readonly TextBox _content = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical }; private readonly TextBox _version = new TextBox(); private readonly DateTimePicker _effective = new DateTimePicker();
        public TermsItem Data { get; private set; }
        public TermsEditorForm()
        {
            Text = "Publish Terms and Conditions"; Size = new Size(600, 500); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "Title", _title, 16); SimpleServiceForm.AddField(this, "Version number", _version, 62);
            Controls.Add(new Label { Text = "Terms content", Location = new Point(30, 108), Size = new Size(480, 20) }); _content.Location = new Point(30, 130); _content.Size = new Size(500, 205); UiTheme.StyleInput(_content); Controls.Add(_content);
            Controls.Add(new Label { Text = "Effective date", Location = new Point(30, 345), Size = new Size(200, 20) }); _effective.Location = new Point(30, 367); _effective.Size = new Size(220, 28); Controls.Add(_effective);
            var save = new Button { Text = "Publish", Location = new Point(320, 400), Size = new Size(95, 36) }; var cancel = new Button { Text = "Cancel", Location = new Point(425, 400), Size = new Size(95, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel); save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); }; Controls.Add(save); Controls.Add(cancel);
        }
        private void Save()
        {
            int version; if (string.IsNullOrWhiteSpace(_title.Text) || string.IsNullOrWhiteSpace(_content.Text) || !int.TryParse(_version.Text, out version) || version <= 0) { MessageBox.Show(this, "Enter a title, content, and positive version number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Data = new TermsItem { Title = _title.Text.Trim(), Content = _content.Text.Trim(), Version = version, IsActive = true, EffectiveDate = _effective.Value }; DialogResult = DialogResult.OK; Close();
        }
    }

    public class PaymentForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly ComboBox _request = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _operator = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _amount = new TextBox();
        private readonly ComboBox _method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

        public PaymentForm()
        {
            _client = new ApiClient(); _path = _client.CompanyPath;
            Text = "Manage Payment"; Size = new Size(1100, 700); StartPosition = FormStartPosition.CenterParent;
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 150, BackColor = Color.White };
            _request.Location = new Point(20, 30); _request.Size = new Size(240, 25);
            _operator.Location = new Point(270, 30); _operator.Size = new Size(180, 25);
            _amount.Location = new Point(460, 30); _amount.Size = new Size(120, 25);
            _method.Location = new Point(590, 30); _method.Size = new Size(140, 25);
            _method.Items.AddRange(new object[] { "Cash", "Card", "Bank Transfer", "E-Wallet" }); _method.SelectedIndex = 0;
            toolbar.Controls.AddRange(new Control[] { new Label { Text = "Service Request", Location = new Point(20, 8), AutoSize = true }, _request, new Label { Text = "Operator", Location = new Point(270, 8), AutoSize = true }, _operator, new Label { Text = "Amount", Location = new Point(460, 8), AutoSize = true }, _amount, new Label { Text = "Method", Location = new Point(590, 8), AutoSize = true }, _method });
            var save = new Button { Text = "Record Payment", Location = new Point(750, 28), Size = new Size(150, 32), BackColor = Color.FromArgb(42, 91, 160), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            save.Click += async (s, e) => await RecordAsync(); toolbar.Controls.Add(save);
            Controls.Add(_grid); Controls.Add(toolbar); _grid.Dock = DockStyle.Fill;
            Controls.Add(UiTheme.CreatePageHeader("Manage Payment", "Process payments for completed repairs and review payment history."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }
        private async Task LoadAsync()
        {
            try
            {
                var payments = await _client.GetAsync<List<PaymentItem>>(_path + "payments");
                var requests = await _client.GetAsync<List<PaymentRequestItem>>(_path + "payments/requests");
                var operators = await _client.GetAsync<List<OperatorLookup>>(_path + "service-requests/operators");
                _grid.DataSource = payments;
                _request.DataSource = requests; _request.DisplayMember = "RequestNumber"; _request.ValueMember = "ServiceRequestId";
                _operator.DataSource = operators; _operator.DisplayMember = "FullName"; _operator.ValueMember = "UserId";
            }
            catch (Exception error) { MessageBox.Show(error.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
        private async Task RecordAsync()
        {
            decimal amount;
            if (_request.SelectedValue == null || _operator.SelectedValue == null)
            { MessageBox.Show(this, "Select a service request and active operator first.", "Payments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!decimal.TryParse(_amount.Text, out amount) || amount <= 0) { MessageBox.Show("Enter a valid payment amount."); return; }
            try
            {
                await _client.PostAsync(_path + "payments", new CreatePaymentItem
                { ServiceRequestId = (int)_request.SelectedValue, RecordedByUserId = (int)_operator.SelectedValue, Amount = amount, PaymentMethod = _method.Text, PaymentStatus = "Paid" });
                _amount.Clear(); await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(error.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    public class SalesReportsForm : Form
    {
        private readonly ApiClient _client;
        private readonly Label _summary = new Label { Dock = DockStyle.Top, Height = 64, Font = new Font("Segoe UI", 14, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(22, 8, 0, 0), ForeColor = UiTheme.Text, BackColor = Color.White };
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly DateTimePicker _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130 };
        private readonly DateTimePicker _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130 };
        public SalesReportsForm()
        {
            _client = new ApiClient(); Text = "View Sales Report"; Size = new Size(900, 600); StartPosition = FormStartPosition.CenterParent;
            _from.Value = DateTime.Today.AddMonths(-1); _to.Value = DateTime.Today;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(18, 8, 8, 4), BackColor = Color.White, WrapContents = false };
            toolbar.Controls.Add(new Label { Text = "From", AutoSize = true, Padding = new Padding(0, 7, 0, 0) }); toolbar.Controls.Add(_from);
            toolbar.Controls.Add(new Label { Text = "To", AutoSize = true, Padding = new Padding(12, 7, 0, 0) }); toolbar.Controls.Add(_to);
            var apply = new Button { Text = "Apply Dates", Size = new Size(110, 30) }; UiTheme.StylePrimary(apply); apply.Click += async (s, e) => await LoadAsync(); toolbar.Controls.Add(apply);
            Controls.Add(_grid); Controls.Add(_summary); Controls.Add(toolbar); _grid.Dock = DockStyle.Fill;
            Controls.Add(UiTheme.CreatePageHeader("View Sales Report", "Review paid sales by date range and payment method."));
            Shown += async (s, e) => await LoadAsync(); FormClosed += (s, e) => _client.Dispose();
        }
        private async Task LoadAsync()
        {
            if (_to.Value.Date < _from.Value.Date) { MessageBox.Show(this, "The end date must be on or after the start date.", "Sales Report", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                var from = Uri.EscapeDataString(_from.Value.Date.ToUniversalTime().ToString("o"));
                var to = Uri.EscapeDataString(_to.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));
                var report = await _client.GetAsync<SalesReport>(_client.CompanyPath + "reports/sales?from=" + from + "&to=" + to);
                _summary.Text = "Total Sales  " + report.TotalSales.ToString("C2") + "     Paid Transactions  " + report.TransactionCount;
                _grid.DataSource = report.ByPaymentMethod;
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Reports", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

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

    public class UserAccountEditorForm : Form
    {
        private readonly UserItem _existing;
        private readonly TextBox _fullName = new TextBox();
        private readonly TextBox _username = new TextBox();
        private readonly TextBox _password = new TextBox { UseSystemPasswordChar = true };
        private readonly TextBox _email = new TextBox();
        private readonly ComboBox _role = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _branch = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        public CreateUserData Data { get; private set; }

        public UserAccountEditorForm(List<RoleItem> roles, List<BranchItem> branches, UserItem existing = null)
        {
            _existing = existing;
            Text = existing == null ? "Create User Account" : "Edit User Account";
            Size = new Size(560, 500); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
            UiTheme.ApplyForm(this);
            SimpleServiceForm.AddField(this, "Full name", _fullName, 12);
            SimpleServiceForm.AddField(this, "Username", _username, 58);
            SimpleServiceForm.AddField(this, existing == null ? "Password (minimum 8 characters)" : "Password (use Reset password separately)", _password, 104);
            SimpleServiceForm.AddField(this, "Email", _email, 150);
            if (existing != null)
            {
                _username.Text = existing.Username;
                _username.Enabled = false;
                _password.Enabled = false;
                _fullName.Text = existing.FullName;
                _email.Text = existing.Email;
            }
            Controls.Add(new Label { Text = "Role", Location = new Point(30, 196), Size = new Size(440, 20) });
            _role.DataSource = roles; _role.DisplayMember = "RoleName"; _role.ValueMember = "RoleId"; _role.Location = new Point(30, 218); _role.Size = new Size(440, 28); UiTheme.StyleInput(_role); Controls.Add(_role);
            Controls.Add(new Label { Text = "Branch (optional)", Location = new Point(30, 258), Size = new Size(440, 20) });
            branches.Insert(0, new BranchItem { BranchId = 0, BranchName = "Unassigned" });
            _branch.DataSource = branches; _branch.DisplayMember = "BranchName"; _branch.ValueMember = "BranchId"; _branch.Location = new Point(30, 280); _branch.Size = new Size(440, 28); UiTheme.StyleInput(_branch); Controls.Add(_branch);
            if (existing != null)
            {
                _role.SelectedValue = existing.RoleId;
                _branch.SelectedValue = existing.BranchId.GetValueOrDefault();
            }
            var save = new Button { Text = "Create Account", Location = new Point(260, 355), Size = new Size(120, 36) };
            var cancel = new Button { Text = "Cancel", Location = new Point(390, 355), Size = new Size(90, 36) };
            UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
            save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
        }

        private void Save()
        {
            if (string.IsNullOrWhiteSpace(_fullName.Text) || string.IsNullOrWhiteSpace(_username.Text) ||
                (_existing == null && _password.Text.Length < 8) || _role.SelectedValue == null)
            { MessageBox.Show(this, "Enter name, username, a password of at least 8 characters for new accounts, and a role.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int branchId = _branch.SelectedValue == null ? 0 : (int)_branch.SelectedValue;
            Data = new CreateUserData { FullName = _fullName.Text.Trim(), Username = _username.Text.Trim(), Password = _password.Text, Email = _email.Text.Trim(), RoleId = (int)_role.SelectedValue, BranchId = branchId == 0 ? (int?)null : branchId, IsActive = true };
            DialogResult = DialogResult.OK; Close();
        }
    }

    public class RoleItem { public int RoleId { get; set; } public string RoleName { get; set; } }
    public class CreateUserData { public string FullName { get; set; } public string Username { get; set; } public string Password { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } public bool IsActive { get; set; } }
    public class UpdateUserData { public string FullName { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } }
    public class ResetUserPasswordData { public string Password { get; set; } }
    public class SetUserActiveData { public bool IsActive { get; set; } }

    public class ServiceTypeItem { public int ServiceTypeId { get; set; } public string ServiceName { get; set; } public string Description { get; set; } public decimal ServiceFee { get; set; } public bool IsActive { get; set; } }
    public class BranchItem { public int BranchId { get; set; } public string BranchName { get; set; } public string Address { get; set; } public string ContactNumber { get; set; } public bool IsActive { get; set; } }
    public class SubscriptionItem { public int SubscriptionId { get; set; } public string PlanName { get; set; } public decimal Price { get; set; } public DateTime StartDate { get; set; } public DateTime EndDate { get; set; } public string Status { get; set; } }
    public class TermsItem { public int TermsAndConditionId { get; set; } public string Title { get; set; } public string Content { get; set; } public int Version { get; set; } public bool IsActive { get; set; } public DateTime EffectiveDate { get; set; } }
    public class PaymentItem { public int PaymentId { get; set; } public int ServiceRequestId { get; set; } public string RequestNumber { get; set; } public decimal Amount { get; set; } public string PaymentMethod { get; set; } public string PaymentStatus { get; set; } public DateTime? PaymentDate { get; set; } public string ReferenceNumber { get; set; } }
    public class PaymentRequestItem { public int ServiceRequestId { get; set; } public string RequestNumber { get; set; } public decimal? FinalCost { get; set; } public decimal EstimatedCost { get; set; } }
    public class OperatorLookup { public int UserId { get; set; } public string FullName { get; set; } }
    public class CreatePaymentItem { public int ServiceRequestId { get; set; } public int RecordedByUserId { get; set; } public decimal Amount { get; set; } public string PaymentMethod { get; set; } public string PaymentStatus { get; set; } }
    public class SalesReport { public decimal TotalSales { get; set; } public int TransactionCount { get; set; } public List<SalesMethodRow> ByPaymentMethod { get; set; } }
    public class SalesMethodRow { public string PaymentMethod { get; set; } public int Transactions { get; set; } public decimal Amount { get; set; } }
    public class UserItem { public int UserId { get; set; } public string FullName { get; set; } public string Username { get; set; } public string Email { get; set; } public int RoleId { get; set; } public int? BranchId { get; set; } public string RoleName { get; set; } public string BranchName { get; set; } public bool IsActive { get; set; } }

    public static class InternalGridHelper
    {
        public static DataGridView CreateGrid() { return new DataGridView { ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None }; }
    }
}
