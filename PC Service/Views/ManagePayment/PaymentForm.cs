using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{

    public class PaymentForm : Form
    {
        private readonly ApiClient _client;
        private readonly string _path;
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly ComboBox _request = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox _operator = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _amount = new TextBox();
        private readonly ComboBox _method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label _requestSummary = new Label();

        public PaymentForm()
        {
            _client = new ApiClient(); _path = _client.CompanyPath;
            Text = "Manage Payment"; Size = new Size(1100, 700); StartPosition = FormStartPosition.CenterParent;
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = UiTheme.Surface, Padding = new Padding(16, 10, 16, 10) };
            _request.Location = new Point(16, 34); _request.Size = new Size(250, 34);
            _operator.Location = new Point(280, 34); _operator.Size = new Size(180, 34);
            _amount.Location = new Point(474, 34); _amount.Size = new Size(130, 34);
            _method.Location = new Point(618, 34); _method.Size = new Size(140, 34);
            _method.Items.AddRange(new object[] { "Cash", "Card", "Bank Transfer", "E-Wallet" }); _method.SelectedIndex = 0;
            UiTheme.StyleInput(_request);
            UiTheme.StyleInput(_operator);
            UiTheme.StyleInput(_amount);
            UiTheme.StyleInput(_method);
            toolbar.Controls.AddRange(new Control[]
            {
                new Label { Text = "Completed Repair", Location = new Point(16, 10), AutoSize = true, ForeColor = UiTheme.Muted }, _request,
                new Label { Text = "Operator", Location = new Point(280, 10), AutoSize = true, ForeColor = UiTheme.Muted }, _operator,
                new Label { Text = "Amount Received", Location = new Point(474, 10), AutoSize = true, ForeColor = UiTheme.Muted }, _amount,
                new Label { Text = "Payment Method", Location = new Point(618, 10), AutoSize = true, ForeColor = UiTheme.Muted }, _method
            });
            var save = new Button { Text = "Mark as Paid", Location = new Point(764, 33), Size = new Size(150, 36) };
            UiTheme.StylePrimary(save);
            save.Click += async (s, e) => await RecordAsync(); toolbar.Controls.Add(save);
            var summary = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = UiTheme.BlueSoft, Padding = new Padding(18, 8, 18, 8) };
            _requestSummary.Dock = DockStyle.Fill;
            _requestSummary.ForeColor = UiTheme.Text;
            _requestSummary.Font = UiTheme.Face(9.5F);
            _requestSummary.TextAlign = ContentAlignment.MiddleLeft;
            _requestSummary.Text = "Select a completed repair with an unpaid balance to review its payment details.";
            summary.Controls.Add(_requestSummary);
            Controls.Add(_grid); Controls.Add(summary); Controls.Add(toolbar); _grid.Dock = DockStyle.Fill;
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
                _request.DataSource = requests; _request.DisplayMember = "DisplayName"; _request.ValueMember = "ServiceRequestId";
                _request.SelectedIndexChanged -= RequestSelectedChanged;
                _request.SelectedIndexChanged += RequestSelectedChanged;
                RequestSelectedChanged(null, EventArgs.Empty);
                _operator.DataSource = operators; _operator.DisplayMember = "FullName"; _operator.ValueMember = "UserId";
                if (CurrentSession.UserId > 0)
                {
                    _operator.SelectedValue = CurrentSession.UserId;
                    _operator.Enabled = false;
                }
            }
            catch (Exception error) { MessageBox.Show(error.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
        private void RequestSelectedChanged(object sender, EventArgs e)
        {
            var request = _request.SelectedItem as PaymentRequestItem;
            if (request == null)
            {
                _amount.Clear();
                _requestSummary.Text = "No completed repairs with unpaid balances are available.";
                return;
            }

            _amount.Text = request.BalanceDue.ToString("0.00", CultureInfo.CurrentCulture);
            _requestSummary.Text = "Customer: " + request.CustomerName + "     |     Request: " + request.RequestNumber +
                "\r\nRepair cost: " + request.TotalCost.ToString("C2") + "     |     Amount due: " + request.BalanceDue.ToString("C2");
        }
        private async Task RecordAsync()
        {
            decimal amount;
            if (_request.SelectedValue == null || _operator.SelectedValue == null)
            { MessageBox.Show(this, "Select a service request and active operator first.", "Payments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!decimal.TryParse(_amount.Text, NumberStyles.Currency, CultureInfo.CurrentCulture, out amount) &&
                !decimal.TryParse(_amount.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out amount))
            { MessageBox.Show(this, "Enter a valid amount received.", "Payments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var selectedRequest = _request.SelectedItem as PaymentRequestItem;
            if (selectedRequest == null)
            { MessageBox.Show(this, "Select a completed repair first.", "Payments", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (amount != selectedRequest.BalanceDue)
            { MessageBox.Show(this, "To mark the request as paid, the amount received must equal the amount due (" + selectedRequest.BalanceDue.ToString("C2") + ").", "Manage Payment", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                await _client.PostAsync(_path + "payments", new CreatePaymentItem
                { ServiceRequestId = (int)_request.SelectedValue, RecordedByUserId = (int)_operator.SelectedValue, Amount = amount, PaymentMethod = _method.Text, PaymentStatus = "Paid" });
                MessageBox.Show(this, "The completed repair has been marked as paid.", "Manage Payment", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _amount.Clear(); await LoadAsync();
            }
            catch (Exception error) { MessageBox.Show(error.Message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

}
