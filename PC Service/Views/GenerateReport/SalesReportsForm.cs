using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem
{
    public class SalesReportsForm : Form
    {
        private readonly ApiClient _client;
        private readonly Label _summary = new Label { Dock = DockStyle.Top, Height = 64, Font = new Font("Segoe UI", 14, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(22, 8, 0, 0), ForeColor = UiTheme.Text, BackColor = Color.White };
        private readonly DataGridView _grid = ServiceManagementForm.CreateGridForExternal();
        private readonly DateTimePicker _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130 };
        private readonly DateTimePicker _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130 };
        private readonly Panel _chart = new Panel { Dock = DockStyle.Top, Height = 250, BackColor = Color.White, Padding = new Padding(20) };
        private SalesReport _report;

        public SalesReportsForm()
        {
            _client = new ApiClient();
            Text = "View Sales Report";
            Size = new Size(1000, 760);
            MinimumSize = new Size(800, 620);
            StartPosition = FormStartPosition.CenterParent;
            _from.Value = DateTime.Today.AddMonths(-1);
            _to.Value = DateTime.Today;
            _chart.Paint += Chart_Paint;

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(18, 8, 8, 4), BackColor = Color.White, WrapContents = false };
            toolbar.Controls.Add(new Label { Text = "From", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
            toolbar.Controls.Add(_from);
            toolbar.Controls.Add(new Label { Text = "To", AutoSize = true, Padding = new Padding(12, 7, 0, 0) });
            toolbar.Controls.Add(_to);
            var apply = new Button { Text = "Apply Dates", Size = new Size(110, 30) };
            UiTheme.StylePrimary(apply);
            apply.Click += async (s, e) => await LoadAsync();
            toolbar.Controls.Add(apply);
            var export = new Button { Text = "Export PDF", Size = new Size(110, 30) };
            UiTheme.StyleSecondary(export);
            export.Click += ExportPdf_Click;
            toolbar.Controls.Add(export);

            Controls.Add(_grid);
            Controls.Add(_chart);
            Controls.Add(_summary);
            Controls.Add(toolbar);
            _grid.Dock = DockStyle.Fill;
            Controls.Add(UiTheme.CreatePageHeader("View Sales Report", "Review paid sales by date range and payment method."));
            Shown += async (s, e) => await LoadAsync();
            FormClosed += (s, e) => _client.Dispose();
        }

        private async Task LoadAsync()
        {
            if (_to.Value.Date < _from.Value.Date)
            {
                MessageBox.Show(this, "The end date must be on or after the start date.", "Sales Report", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var from = Uri.EscapeDataString(_from.Value.Date.ToUniversalTime().ToString("o"));
                var to = Uri.EscapeDataString(_to.Value.Date.AddDays(1).AddTicks(-1).ToUniversalTime().ToString("o"));
                _report = await _client.GetAsync<SalesReport>(_client.CompanyPath + "reports/sales?from=" + from + "&to=" + to);
                _summary.Text = "Total Sales  " + _report.TotalSales.ToString("C2") + "     Paid Transactions  " + _report.TransactionCount;
                _grid.DataSource = _report.ByPaymentMethod;
                _chart.Invalidate();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Reports", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Chart_Paint(object sender, PaintEventArgs e)
        {
            DrawSalesChart(e.Graphics, _chart.ClientRectangle, _report == null ? null : _report.DailySales);
        }

        private static void DrawSalesChart(Graphics graphics, Rectangle bounds, System.Collections.Generic.List<SalesTrendRow> dailySales)
        {
            graphics.Clear(Color.White);
            using (var titleFont = new Font("Segoe UI", 11F, FontStyle.Bold))
            using (var labelFont = new Font("Segoe UI", 8F))
            using (var titleBrush = new SolidBrush(UiTheme.Text))
            using (var mutedBrush = new SolidBrush(UiTheme.Muted))
            using (var barBrush = new SolidBrush(UiTheme.Blue))
            using (var gridPen = new Pen(Color.FromArgb(229, 234, 241)))
            using (var axisPen = new Pen(Color.FromArgb(165, 176, 191)))
            {
                graphics.DrawString("Daily Sales", titleFont, titleBrush, bounds.Left + 4, bounds.Top + 2);
                var data = dailySales == null ? null : dailySales.OrderBy(x => x.Date).ToList();
                if (data == null || data.Count == 0)
                {
                    graphics.DrawString("No paid sales in this date range.", labelFont, mutedBrush, bounds.Left + 4, bounds.Top + 38);
                    return;
                }

                int left = bounds.Left + 72;
                int right = bounds.Right - 18;
                int top = bounds.Top + 34;
                int bottom = bounds.Bottom - 38;
                if (right <= left || bottom <= top)
                    return;

                decimal maxAmount = data.Max(x => x.Amount);
                if (maxAmount <= 0)
                    maxAmount = 1;
                for (int tick = 0; tick <= 4; tick++)
                {
                    int y = bottom - (bottom - top) * tick / 4;
                    decimal value = maxAmount * tick / 4;
                    graphics.DrawLine(gridPen, left, y, right, y);
                    graphics.DrawString(value.ToString("C0"), labelFont, mutedBrush, bounds.Left + 2, y - 7);
                }
                graphics.DrawLine(axisPen, left, top, left, bottom);
                graphics.DrawLine(axisPen, left, bottom, right, bottom);

                float slotWidth = (float)(right - left) / data.Count;
                float barWidth = Math.Max(2F, Math.Min(28F, slotWidth * 0.65F));
                for (int index = 0; index < data.Count; index++)
                {
                    float barHeight = (float)(data[index].Amount / maxAmount * (bottom - top));
                    float x = left + index * slotWidth + (slotWidth - barWidth) / 2F;
                    graphics.FillRectangle(barBrush, x, bottom - barHeight, barWidth, barHeight);
                }

                int labelCount = Math.Min(5, data.Count);
                for (int index = 0; index < labelCount; index++)
                {
                    int dataIndex = labelCount == 1 ? 0 : (int)Math.Round(index * (data.Count - 1D) / (labelCount - 1));
                    float x = left + dataIndex * slotWidth;
                    graphics.DrawString(data[dataIndex].Date.ToString("MMM d"), labelFont, mutedBrush, x - 16, bottom + 7);
                }
            }
        }

        private void ExportPdf_Click(object sender, EventArgs e)
        {
            if (_report == null)
            {
                MessageBox.Show(this, "Load a sales report before exporting.", "Sales Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!PrinterSettings.InstalledPrinters.Cast<string>().Any(name => string.Equals(name, "Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "Microsoft Print to PDF is not installed. Enable the Windows feature or install a PDF printer, then try again.", "PDF Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            using (var dialog = new SaveFileDialog { Filter = "PDF files (*.pdf)|*.pdf", DefaultExt = "pdf", AddExtension = true, FileName = "Sales Report " + _from.Value.ToString("yyyy-MM-dd") + " to " + _to.Value.ToString("yyyy-MM-dd") + ".pdf", Title = "Export Sales Report" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    using (var document = new PrintDocument())
                    {
                        document.DocumentName = "Sales Report";
                        document.PrinterSettings.PrinterName = "Microsoft Print to PDF";
                        document.PrinterSettings.PrintToFile = true;
                        document.PrinterSettings.PrintFileName = dialog.FileName;
                        document.DefaultPageSettings.Landscape = true;
                        document.PrintPage += PrintReportPage;
                        document.Print();
                    }
                    MessageBox.Show(this, "Sales report exported to:\r\n" + dialog.FileName, "PDF Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception error)
                {
                    MessageBox.Show(this, "The sales report could not be exported.\r\n\r\n" + error.Message, "PDF Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void PrintReportPage(object sender, PrintPageEventArgs e)
        {
            var bounds = e.MarginBounds;
            using (var titleFont = new Font("Segoe UI", 20F, FontStyle.Bold))
            using (var bodyFont = new Font("Segoe UI", 10F))
            using (var headerFont = new Font("Segoe UI", 10F, FontStyle.Bold))
            using (var textBrush = new SolidBrush(Color.FromArgb(25, 40, 70)))
            using (var mutedBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (var linePen = new Pen(Color.FromArgb(220, 226, 234)))
            {
                float y = bounds.Top;
                e.Graphics.DrawString("Sales Report", titleFont, textBrush, bounds.Left, y);
                y += 38;
                e.Graphics.DrawString("Date range: " + _from.Value.ToString("d") + " - " + _to.Value.ToString("d"), bodyFont, mutedBrush, bounds.Left, y);
                y += 28;
                e.Graphics.DrawString("Total sales: " + _report.TotalSales.ToString("C2") + "     Paid transactions: " + _report.TransactionCount, headerFont, textBrush, bounds.Left, y);
                y += 32;

                var chartBounds = new Rectangle(bounds.Left, (int)y, bounds.Width, Math.Min(290, bounds.Height / 2));
                DrawSalesChart(e.Graphics, chartBounds, _report.DailySales);
                y = chartBounds.Bottom + 18;
                e.Graphics.DrawString("Sales by Payment Method", headerFont, textBrush, bounds.Left, y);
                y += 24;
                e.Graphics.DrawString("Payment Method", bodyFont, textBrush, bounds.Left, y);
                e.Graphics.DrawString("Transactions", bodyFont, textBrush, bounds.Left + bounds.Width / 2, y);
                e.Graphics.DrawString("Amount", bodyFont, textBrush, bounds.Right - 150, y);
                y += 22;
                e.Graphics.DrawLine(linePen, bounds.Left, y, bounds.Right, y);
                y += 8;

                foreach (var row in _report.ByPaymentMethod ?? new System.Collections.Generic.List<SalesMethodRow>())
                {
                    e.Graphics.DrawString(row.PaymentMethod ?? "Unspecified", bodyFont, textBrush, bounds.Left, y);
                    e.Graphics.DrawString(row.Transactions.ToString(), bodyFont, textBrush, bounds.Left + bounds.Width / 2, y);
                    e.Graphics.DrawString(row.Amount.ToString("C2"), bodyFont, textBrush, bounds.Right - 150, y);
                    y += 22;
                }
            }
            e.HasMorePages = false;
        }
    }
}
