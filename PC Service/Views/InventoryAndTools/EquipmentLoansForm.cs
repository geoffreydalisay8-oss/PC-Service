using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class EquipmentLoansForm : Form
    {
        private sealed class EquipmentOption
        {
            public InventoryItem Item { get; set; }
            public override string ToString() { return Item.ItemName + " (available: " + Item.AvailableQuantity + ")"; }
        }

        private sealed class ServiceRequestOption
        {
            public int ServiceRequestId { get; set; }
            public string RequestNumber { get; set; }
            public string CustomerName { get; set; }
            public override string ToString()
            {
                return ServiceRequestId == 0 ? "Not linked to a repair" : RequestNumber + " - " + CustomerName;
            }
        }

        private sealed class CloseEquipmentLoanDialog : Form
        {
            private readonly ComboBox _status = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            private readonly TextBox _remarks = new TextBox();
            public CloseEquipmentLoanData Data { get; private set; }

            public CloseEquipmentLoanDialog()
            {
                Text = "Return Equipment"; Size = new Size(500, 255); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
                UiTheme.ApplyForm(this);
                Controls.Add(new Label { Text = "Condition", Location = new Point(30, 18), Size = new Size(420, 20) });
                _status.Items.AddRange(new object[] { "Returned", "Damaged", "Missing" });
                _status.SelectedIndex = 0; _status.Location = new Point(30, 40); _status.Size = new Size(420, 28); UiTheme.StyleInput(_status); Controls.Add(_status);
                SimpleServiceForm.AddField(this, "Remarks", _remarks, 82);
                var save = new Button { Text = "Save", Location = new Point(250, 155), Size = new Size(90, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(355, 155), Size = new Size(95, 36) };
                UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
                save.Click += (s, e) => { Data = new CloseEquipmentLoanData { Status = _status.Text, Remarks = _remarks.Text.Trim() }; DialogResult = DialogResult.OK; Close(); };
                cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            }
        }

        private sealed class CheckoutEquipmentDialog : Form
        {
            private readonly ComboBox _equipment = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            private readonly ComboBox _technician = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            private readonly ComboBox _request = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            private readonly TextBox _quantity = new TextBox { Text = "1" };
            private readonly TextBox _remarks = new TextBox();
            private readonly List<ServiceRequestOption> _requests;
            private readonly List<TechnicianAssignmentItem> _assignments;
            public CheckoutEquipmentData Data { get; private set; }

            public CheckoutEquipmentDialog(List<InventoryItem> items, List<TechnicianItem> technicians,
                List<ServiceRequestOption> requests, List<TechnicianAssignmentItem> assignments)
            {
                _requests = requests;
                _assignments = assignments;
                Text = "Check Out Equipment"; Size = new Size(540, 430); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
                UiTheme.ApplyForm(this);
                Controls.Add(new Label { Text = "Equipment", Location = new Point(30, 14), Size = new Size(440, 20) });
                _equipment.Items.AddRange(items.Where(item => item.IsActive && item.AvailableQuantity > 0).Select(item => new EquipmentOption { Item = item }).Cast<object>().ToArray());
                if (_equipment.Items.Count > 0) _equipment.SelectedIndex = 0;
                _equipment.Location = new Point(30, 36); _equipment.Size = new Size(440, 28); UiTheme.StyleInput(_equipment); Controls.Add(_equipment);
                Controls.Add(new Label { Text = "Technician", Location = new Point(30, 72), Size = new Size(440, 20) });
                _technician.DataSource = technicians; _technician.DisplayMember = "FullName"; _technician.ValueMember = "UserId";
                _technician.Location = new Point(30, 94); _technician.Size = new Size(440, 28); UiTheme.StyleInput(_technician); Controls.Add(_technician);
                Controls.Add(new Label { Text = "Assigned repair (optional)", Location = new Point(30, 130), Size = new Size(440, 20) });
                _request.Location = new Point(30, 152); _request.Size = new Size(440, 28); UiTheme.StyleInput(_request); Controls.Add(_request);
                SimpleServiceForm.AddField(this, "Quantity", _quantity, 188);
                SimpleServiceForm.AddField(this, "Remarks", _remarks, 234);
                _technician.SelectedIndexChanged += (s, e) => UpdateRequests();
                UpdateRequests();
                var save = new Button { Text = "Check Out", Location = new Point(260, 326), Size = new Size(100, 36) };
                var cancel = new Button { Text = "Cancel", Location = new Point(370, 326), Size = new Size(100, 36) };
                UiTheme.StylePrimary(save); UiTheme.StyleSecondary(cancel);
                save.Click += (s, e) => Save(); cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(save); Controls.Add(cancel); AcceptButton = save; CancelButton = cancel;
            }

            private void UpdateRequests()
            {
                var selectedTech = _technician.SelectedValue == null ? 0 : Convert.ToInt32(_technician.SelectedValue);
                var assignedIds = new HashSet<int>(_assignments.Where(item => item.TechnicianId == selectedTech).Select(item => item.ServiceRequestId));
                var options = new List<ServiceRequestOption> { new ServiceRequestOption { ServiceRequestId = 0, RequestNumber = "", CustomerName = "" } };
                options.AddRange(_requests.Where(item => assignedIds.Contains(item.ServiceRequestId)));
                _request.DataSource = options;
                _request.SelectedIndex = 0;
            }

            private void Save()
            {
                int quantity;
                var equipment = _equipment.SelectedItem as EquipmentOption;
                if (equipment == null || _technician.SelectedValue == null || !int.TryParse(_quantity.Text, out quantity) || quantity <= 0 || quantity > equipment.Item.AvailableQuantity)
                {
                    MessageBox.Show(this, "Choose available equipment and a technician, and enter a quantity within the available amount.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var request = _request.SelectedItem as ServiceRequestOption;
                Data = new CheckoutEquipmentData
                {
                    InventoryItemId = equipment.Item.InventoryItemId,
                    BorrowerUserId = Convert.ToInt32(_technician.SelectedValue),
                    ServiceRequestId = request == null || request.ServiceRequestId == 0 ? (int?)null : request.ServiceRequestId,
                    Quantity = quantity,
                    Remarks = _remarks.Text.Trim()
                };
                DialogResult = DialogResult.OK; Close();
            }
        }

        private readonly ApiClient _client = new ApiClient();
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(14, 7, 0, 0), ForeColor = UiTheme.Muted };
        private List<InventoryItem> _equipment = new List<InventoryItem>();
        private List<TechnicianItem> _technicians = new List<TechnicianItem>();
        private List<ServiceRequestOption> _requests = new List<ServiceRequestOption>();
        private List<TechnicianAssignmentItem> _assignments = new List<TechnicianAssignmentItem>();
        private List<EquipmentLoanItem> _loans = new List<EquipmentLoanItem>();

        public EquipmentLoansForm()
        {
            Text = "Equipment Checkouts"; Size = new Size(1100, 650); StartPosition = FormStartPosition.CenterParent;
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(12, 8, 8, 4), BackColor = Color.White };
            var checkout = new Button { Text = "Check Out", Size = new Size(105, 34) };
            var close = new Button { Text = "Update Return / Condition", Size = new Size(190, 34) };
            var refresh = new Button { Text = "Refresh", Size = new Size(95, 34) };
            UiTheme.StylePrimary(checkout); UiTheme.StyleSecondary(close); UiTheme.StyleSecondary(refresh);
            checkout.Click += async (s, e) => await CheckoutAsync();
            close.Click += async (s, e) => await CloseLoanAsync();
            refresh.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.AddRange(new Control[] { checkout, close, refresh });
            _grid.DataBindingComplete += (s, e) => ShapeColumns();
            Controls.Add(_grid); Controls.Add(_status); Controls.Add(toolbar);
            Controls.Add(UiTheme.CreatePageHeader("Equipment checkouts", "Track who has each tool, the linked repair, and whether it was returned, damaged, or missing."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            try
            {
                var path = _client.CompanyPath;
                var itemsTask = _client.GetAsync<List<InventoryItem>>(path + "inventory-items");
                var techniciansTask = _client.GetAsync<List<TechnicianItem>>(path + "technician-assignments/technicians");
                var requestsTask = _client.GetAsync<List<ServiceRequestDetailItem>>(path + "service-requests?status=All");
                var assignmentsTask = _client.GetAsync<List<TechnicianAssignmentItem>>(path + "technician-assignments");
                var loansTask = _client.GetAsync<List<EquipmentLoanItem>>(path + "equipment-loans");
                await Task.WhenAll(itemsTask, techniciansTask, requestsTask, assignmentsTask, loansTask);
                _equipment = itemsTask.Result.Where(item => string.Equals(item.ItemType, "Equipment", StringComparison.OrdinalIgnoreCase)).ToList();
                _technicians = techniciansTask.Result;
                _requests = requestsTask.Result.Select(item => new ServiceRequestOption { ServiceRequestId = item.ServiceRequestId, RequestNumber = item.RequestNumber, CustomerName = item.CustomerName }).ToList();
                _assignments = assignmentsTask.Result;
                _loans = loansTask.Result;
                _grid.DataSource = null; _grid.DataSource = _loans;
                _status.Text = _loans.Count + " checkout record(s)  |  " + _loans.Count(item => item.Status == "Borrowed") + " currently borrowed";
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Equipment Checkouts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ShapeColumns()
        {
            foreach (var name in new[] { "EquipmentLoanId", "InventoryItemId", "BorrowerUserId", "ServiceRequestId" })
                if (_grid.Columns[name] != null) _grid.Columns[name].Visible = false;
            SetColumn("ItemName", "Equipment"); SetColumn("BorrowerName", "Borrowed by");
            SetColumn("RequestNumber", "Repair request"); SetColumn("Quantity", "Qty");
            SetColumn("Status", "Condition / status"); SetColumn("CheckedOutAt", "Checked out");
            SetColumn("ClosedAt", "Closed"); SetColumn("Remarks", "Remarks");
        }

        private void SetColumn(string name, string header)
        {
            if (_grid.Columns[name] != null) _grid.Columns[name].HeaderText = header;
        }

        private async Task CheckoutAsync()
        {
            using (var dialog = new CheckoutEquipmentDialog(_equipment, _technicians, _requests, _assignments))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PostAsync(_client.CompanyPath + "equipment-loans/checkout", dialog.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Equipment Checkouts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private async Task CloseLoanAsync()
        {
            var loan = _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as EquipmentLoanItem;
            if (loan == null) { MessageBox.Show(this, "Select a checkout record first.", "Equipment Checkouts", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (loan.Status != "Borrowed") { MessageBox.Show(this, "Only currently borrowed equipment can be closed.", "Equipment Checkouts", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            using (var dialog = new CloseEquipmentLoanDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    await _client.PutAsync(_client.CompanyPath + "equipment-loans/" + loan.EquipmentLoanId + "/close", dialog.Data);
                    await LoadAsync();
                }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Equipment Checkouts", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
