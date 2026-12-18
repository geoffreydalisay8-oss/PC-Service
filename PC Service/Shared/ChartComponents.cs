using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PCServicesSystem.Views.Components
{
    public enum ChartKind
    {
        Bar,
        HorizontalBar,
        LineArea,
        Donut
    }

    public sealed class ChartDatum
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public decimal Value { get; set; }
        public string ValueFormatted { get; set; }
        public Color? Color { get; set; }
    }

    /// <summary>
    /// Interactive, clickable GDI+ chart card supporting Bar, Horizontal Bar, Line/Area, and Donut charts.
    /// </summary>
    public sealed class InteractiveChartPanel : Panel
    {
        private sealed class HitRegion
        {
            public ChartDatum Datum;
            public RectangleF Rect;
            public float StartAngle;
            public float SweepAngle;
            public RectangleF PieBounds;
            public bool IsPie;
        }

        private static readonly Color[] SeriesColors = Theme.ChartPalette;

        public void ExportAsPng(IWin32Window owner)
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = "PNG image (*.png)|*.png",
                FileName = (Title ?? "chart").ToLowerInvariant().Replace(" ", "-") + "-" + DateTime.Today.ToString("yyyyMMdd") + ".png"
            })
            {
                if (dlg.ShowDialog(owner) != DialogResult.OK) return;
                using (var bmp = new Bitmap(Math.Max(1, Width), Math.Max(1, Height)))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                }
                ToastNotification.Show(owner as Form, "Chart exported to PNG.");
            }
        }

        private readonly ToolTip _tip = new ToolTip();
        private readonly List<HitRegion> _hits = new List<HitRegion>();
        private List<ChartDatum> _data = new List<ChartDatum>();
        private int _hoverIndex = -1;

        public string Title { get; set; }
        public string Subtitle { get; set; }
        public ChartKind Kind { get; set; }
        public bool FormatAsCurrency { get; set; }
        public bool ShowAnalysisOnClick { get; set; } = true;
        public event EventHandler<ChartDatum> SegmentClicked;

        public InteractiveChartPanel(string title, string subtitle, ChartKind kind, bool formatAsCurrency = true)
        {
            Title = title;
            Subtitle = subtitle;
            Kind = kind;
            FormatAsCurrency = formatAsCurrency;
            DoubleBuffered = true;
            BackColor = Theme.CardBg;
            MinimumSize = new Size(320, 220);

            MouseMove += OnChartMouseMove;
            MouseLeave += (s, e) => { if (_hoverIndex != -1) { _hoverIndex = -1; Cursor = Cursors.Default; _tip.SetToolTip(this, ""); Invalidate(); } };
            MouseClick += OnChartMouseClick;
        }

        public void SetData(IEnumerable<ChartDatum> data)
        {
            _data = data == null ? new List<ChartDatum>() : data.ToList();
            _hoverIndex = -1;
            Invalidate();
        }

        private string FormatVal(ChartDatum d)
        {
            if (!string.IsNullOrEmpty(d.ValueFormatted)) return d.ValueFormatted;
            return FormatAsCurrency ? "₱" + d.Value.ToString("#,##0.00", CultureInfo.CurrentCulture) : d.Value.ToString("N0", CultureInfo.CurrentCulture);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                var h = _hits[i];
                if (!h.IsPie)
                {
                    if (h.Rect.Contains(p)) return i;
                }
                else
                {
                    float cx = h.PieBounds.X + h.PieBounds.Width / 2F;
                    float cy = h.PieBounds.Y + h.PieBounds.Height / 2F;
                    float dx = p.X - cx, dy = p.Y - cy;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float outerR = h.PieBounds.Width / 2F;
                    float innerR = outerR * 0.45F;
                    if (dist >= innerR && dist <= outerR)
                    {
                        float angle = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                        if (angle < 0) angle += 360F;
                        float rel = (angle - h.StartAngle + 360F) % 360F;
                        if (rel <= h.SweepAngle) return i;
                    }
                }
            }
            return -1;
        }

        private void OnChartMouseMove(object sender, MouseEventArgs e)
        {
            int idx = HitTest(e.Location);
            if (_data.Count > 0) Cursor = Cursors.Hand;
            else Cursor = Cursors.Default;

            if (idx == _hoverIndex) return;
            _hoverIndex = idx;
            if (idx >= 0 && idx < _hits.Count)
            {
                var d = _hits[idx].Datum;
                _tip.SetToolTip(this, d.Label + ": " + FormatVal(d) + " (click for descriptive & analysis)");
            }
            else if (_data.Count > 0 && ShowAnalysisOnClick)
            {
                _tip.SetToolTip(this, "Click chart for descriptive & analysis");
            }
            else
            {
                _tip.SetToolTip(this, "");
            }
            Invalidate();
        }

        private void OnChartMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int idx = HitTest(e.Location);
            ChartDatum selected = (idx >= 0 && idx < _hits.Count) ? _hits[idx].Datum : null;
            if (selected != null)
            {
                var handler = SegmentClicked;
                if (handler != null) handler(this, selected);
            }

            if (ShowAnalysisOnClick && _data.Count > 0)
            {
                using (var dlg = new ChartAnalysisDialog(this, Title, Subtitle, Kind, FormatAsCurrency, _data, selected))
                    dlg.ShowDialog(FindForm());
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _hits.Clear();

            var cardRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundedRect(cardRect, Theme.Radius))
            using (var bg = new SolidBrush(Theme.CardBg))
            using (var border = new Pen(Theme.Border))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            using (var tFont = Theme.SectionTitleFont)
            using (var sFont = Theme.SmallFont)
            using (var ovFont = Theme.SmallBoldFont)
            using (var tBrush = new SolidBrush(Theme.TextPrimary))
            using (var mBrush = new SolidBrush(Theme.TextSecondary))
            using (var accBrush = new SolidBrush(Theme.Accent))
            {
                decimal overall = _data.Count == 0
                    ? 0m
                    : (Title != null && Title.IndexOf("Cumulative", StringComparison.OrdinalIgnoreCase) >= 0
                        ? _data.Max(x => x.Value)
                        : _data.Sum(x => x.Value));
                string overallText = "Overall: " + (FormatAsCurrency ? "₱" + overall.ToString("#,##0.00", CultureInfo.CurrentCulture) : overall.ToString("N0", CultureInfo.CurrentCulture));
                var titleSize = g.MeasureString(Title ?? "", tFont);
                var ovSize = g.MeasureString(overallText, ovFont);
                bool stackOverall = (titleSize.Width + ovSize.Width + Theme.Space4 * 3) > Width;

                var noWrap = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                float titleMaxW = stackOverall ? (Width - Theme.Space4 * 2) : (Width - ovSize.Width - Theme.Space4 * 2 - 8);
                g.DrawString(Title ?? "", tFont, tBrush, new RectangleF(Theme.Space4, Theme.Space3, Math.Max(40F, titleMaxW), 22), noWrap);

                if (stackOverall)
                {
                    g.DrawString(overallText, ovFont, accBrush, Theme.Space4, 34);
                }
                else
                {
                    if (!string.IsNullOrEmpty(Subtitle))
                        g.DrawString(Subtitle, sFont, mBrush, new RectangleF(Theme.Space4, 34, Width - Theme.Space4 * 2, 18), noWrap);
                    g.DrawString(overallText, ovFont, accBrush, Width - ovSize.Width - Theme.Space4, Theme.Space3 + 2);
                }

                if (_data.Count == 0 || _data.All(x => x.Value <= 0))
                {
                    g.DrawString("No data in selected range.", sFont, mBrush, Theme.Space4, 72);
                    return;
                }
            }

            var plot = new RectangleF(Theme.Space4, 58, Width - Theme.Space4 * 2, Height - 74);
            if (plot.Width < 60 || plot.Height < 60) return;

            switch (Kind)
            {
                case ChartKind.Bar: PaintVerticalBars(g, plot); break;
                case ChartKind.HorizontalBar: PaintHorizontalBars(g, plot); break;
                case ChartKind.LineArea: PaintLineArea(g, plot); break;
                case ChartKind.Donut: PaintDonut(g, plot); break;
            }
        }

        private void PaintVerticalBars(Graphics g, RectangleF plot)
        {
            float left = plot.Left + 56, right = plot.Right - 8, top = plot.Top + 6, bottom = plot.Bottom - 22;
            decimal max = Math.Max(1m, _data.Max(x => x.Value));
            using (var gridPen = new Pen(Theme.Border))
            using (var lblFont = Theme.Font(8F))
            using (var muted = new SolidBrush(Theme.TextSecondary))
            {
                for (int i = 0; i <= 3; i++)
                {
                    float y = bottom - (bottom - top) * i / 3F;
                    g.DrawLine(gridPen, left, y, right, y);
                    string tick = FormatAsCurrency ? "₱" + (max * i / 3).ToString("#,##0", CultureInfo.CurrentCulture) : Math.Round(max * i / 3).ToString("N0");
                    g.DrawString(tick, lblFont, muted, plot.Left, y - 6);
                }

                float slot = (right - left) / _data.Count;
                float barW = Math.Max(8F, Math.Min(32F, slot * 0.6F));
                for (int i = 0; i < _data.Count; i++)
                {
                    var d = _data[i];
                    float h = Math.Max(2F, (float)(d.Value / max) * (bottom - top));
                    float x = left + i * slot + (slot - barW) / 2F;
                    var r = new RectangleF(x, bottom - h, barW, h);
                    var col = d.Color ?? SeriesColors[i % SeriesColors.Length];
                    if (i == _hoverIndex) col = Theme.AccentHover;
                    using (var b = new SolidBrush(col)) g.FillRectangle(b, r);
                    _hits.Add(new HitRegion { Datum = d, Rect = new RectangleF(x - 2, top, barW + 4, bottom - top) });

                    if (_data.Count <= 8 || i % Math.Max(1, _data.Count / 6) == 0)
                        g.DrawString(d.Label, lblFont, muted, x - 4, bottom + 4);
                }
            }
        }

        private void PaintHorizontalBars(Graphics g, RectangleF plot)
        {
            var items = _data.Take(6).ToList();
            decimal max = Math.Max(1m, items.Max(x => x.Value));
            float rowH = Math.Min(28F, plot.Height / Math.Max(1, items.Count));
            float labelW = Math.Min(110F, plot.Width * 0.34F);
            float valW = 68F;
            float barAreaW = Math.Max(40F, plot.Width - labelW - valW - 12);

            using (var font = Theme.Font(8.5F))
            using (var textBrush = new SolidBrush(Theme.TextPrimary))
            using (var mutedBrush = new SolidBrush(Theme.TextSecondary))
            using (var trackBrush = new SolidBrush(Theme.PageBg))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var d = items[i];
                    float y = plot.Top + i * rowH;
                    var lblRect = new RectangleF(plot.Left, y + 3, labelW - 6, rowH - 4);
                    g.DrawString(d.Label, font, textBrush, lblRect, new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });

                    var track = new RectangleF(plot.Left + labelW, y + 6, barAreaW, rowH - 12);
                    g.FillRectangle(trackBrush, track);

                    float bw = Math.Max(4F, (float)(d.Value / max) * barAreaW);
                    var bar = new RectangleF(track.Left, track.Top, bw, track.Height);
                    var col = d.Color ?? SeriesColors[i % SeriesColors.Length];
                    if (i == _hoverIndex) col = Theme.AccentHover;
                    using (var b = new SolidBrush(col)) g.FillRectangle(b, bar);

                    g.DrawString(FormatVal(d), font, mutedBrush, track.Right + 6, y + 3);
                    _hits.Add(new HitRegion { Datum = d, Rect = new RectangleF(plot.Left, y, plot.Width, rowH) });
                }
            }
        }

        private void PaintLineArea(Graphics g, RectangleF plot)
        {
            float left = plot.Left + 56, right = plot.Right - 10, top = plot.Top + 8, bottom = plot.Bottom - 22;
            decimal max = Math.Max(1m, _data.Max(x => x.Value));
            var pts = new PointF[_data.Count];
            for (int i = 0; i < _data.Count; i++)
            {
                float x = _data.Count == 1 ? (left + right) / 2F : left + (right - left) * i / (_data.Count - 1F);
                float y = bottom - (float)(_data[i].Value / max) * (bottom - top);
                pts[i] = new PointF(x, y);
            }

            using (var gridPen = new Pen(Theme.Border))
            using (var lblFont = Theme.Font(8F))
            using (var muted = new SolidBrush(Theme.TextSecondary))
            {
                for (int i = 0; i <= 3; i++)
                {
                    float y = bottom - (bottom - top) * i / 3F;
                    g.DrawLine(gridPen, left, y, right, y);
                    string tick = FormatAsCurrency ? "₱" + (max * i / 3).ToString("#,##0", CultureInfo.CurrentCulture) : Math.Round(max * i / 3).ToString("N0");
                    g.DrawString(tick, lblFont, muted, plot.Left, y - 6);
                }

                if (pts.Length >= 2)
                {
                    var areaPts = new List<PointF> { new PointF(pts[0].X, bottom) };
                    areaPts.AddRange(pts);
                    areaPts.Add(new PointF(pts[pts.Length - 1].X, bottom));
                    using (var fill = new SolidBrush(Color.FromArgb(32, Theme.Accent)))
                        g.FillPolygon(fill, areaPts.ToArray());
                    using (var linePen = new Pen(Theme.Accent, 2F))
                        g.DrawLines(linePen, pts);
                }

                for (int i = 0; i < pts.Length; i++)
                {
                    float r = i == _hoverIndex ? 5.5F : 3.5F;
                    using (var dot = new SolidBrush(i == _hoverIndex ? Theme.AccentHover : Theme.Accent))
                        g.FillEllipse(dot, pts[i].X - r, pts[i].Y - r, r * 2, r * 2);
                    _hits.Add(new HitRegion { Datum = _data[i], Rect = new RectangleF(pts[i].X - 10, top, 20, bottom - top) });

                    if (pts.Length <= 6 || i == 0 || i == pts.Length - 1 || i == pts.Length / 2)
                        g.DrawString(_data[i].Label, lblFont, muted, pts[i].X - 16, bottom + 4);
                }
            }
        }

        private void PaintDonut(Graphics g, RectangleF plot)
        {
            float size = Math.Min(plot.Height - 8, plot.Width * 0.45F);
            var pieRect = new RectangleF(plot.Left + 8, plot.Top + (plot.Height - size) / 2F, size, size);
            decimal total = Math.Max(1m, _data.Sum(x => x.Value));
            float start = -90F;

            for (int i = 0; i < _data.Count; i++)
            {
                var d = _data[i];
                float sweep = Math.Max(2F, (float)(d.Value / total) * 360F);
                var col = d.Color ?? SeriesColors[i % SeriesColors.Length];
                var drawRect = i == _hoverIndex
                    ? new RectangleF(pieRect.X - 3, pieRect.Y - 3, pieRect.Width + 6, pieRect.Height + 6)
                    : pieRect;
                using (var b = new SolidBrush(col)) g.FillPie(b, drawRect.X, drawRect.Y, drawRect.Width, drawRect.Height, start, sweep);
                _hits.Add(new HitRegion
                {
                    Datum = d,
                    PieBounds = pieRect,
                    StartAngle = (start + 360F) % 360F,
                    SweepAngle = sweep,
                    IsPie = true
                });
                start += sweep;
            }

            float hole = size * 0.54F;
            var holeRect = new RectangleF(pieRect.X + (size - hole) / 2F, pieRect.Y + (size - hole) / 2F, hole, hole);
            using (var bg = new SolidBrush(Theme.CardBg)) g.FillEllipse(bg, holeRect);
            string centerVal = FormatAsCurrency ? total.ToString("C0", CultureInfo.CurrentCulture) : total.ToString("N0", CultureInfo.CurrentCulture);
            using (var cFont = Theme.SmallBoldFont)
            using (var cBrush = new SolidBrush(Theme.TextPrimary))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("Overall\n" + centerVal, cFont, cBrush, holeRect, sf);

            // Legend on right
            float lx = pieRect.Right + 18;
            float ly = plot.Top + 6;
            using (var font = Theme.Font(8.5F))
            using (var textBrush = new SolidBrush(Theme.TextPrimary))
            using (var muted = new SolidBrush(Theme.TextSecondary))
            {
                for (int i = 0; i < Math.Min(6, _data.Count); i++)
                {
                    var d = _data[i];
                    var col = d.Color ?? SeriesColors[i % SeriesColors.Length];
                    using (var sw = new SolidBrush(col)) g.FillRectangle(sw, lx, ly + 4, 10, 10);
                    g.DrawString(d.Label + " (" + FormatVal(d) + ")", font, i == _hoverIndex ? textBrush : muted, lx + 16, ly);
                    _hits.Add(new HitRegion { Datum = d, Rect = new RectangleF(lx, ly, plot.Right - lx, 20) });
                    ly += 22;
                }
            }
        }
    }

    /// <summary>Shared CSV and PDF report export utility.</summary>
    public static class ReportExporter
    {
        public static void ExportGridToCsv(IWin32Window owner, DataGridView grid, string defaultPrefix)
        {
            if (grid.Rows.Count == 0)
            {
                MessageBox.Show(owner, "No rows available to export.", "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = defaultPrefix + "-" + DateTime.Today.ToString("yyyyMMdd") + ".csv"
            })
            {
                if (dlg.ShowDialog(owner) != DialogResult.OK) return;
                var sb = new StringBuilder();
                var cols = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                sb.AppendLine(string.Join(",", cols.Select(c => "\"" + c.HeaderText + "\"")));
                foreach (DataGridViewRow row in grid.Rows)
                    sb.AppendLine(string.Join(",", cols.Select(c => "\"" + Convert.ToString(row.Cells[c.Index].FormattedValue).Replace("\"", "\"\"") + "\"")));
                File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show(owner, "CSV exported to:\r\n" + dlg.FileName, "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public static void ExportReportToPdf(IWin32Window owner, string title, string subtitle, string summaryLine, DataGridView grid)
        {
            using (var doc = new PrintDocument())
            {
                doc.DocumentName = title;
                int rowIndex = 0;
                doc.PrintPage += (s, e) =>
                {
                    float left = 48, y = 44, maxW = e.MarginBounds.Width > 0 ? e.MarginBounds.Width : 700;
                    using (var h1 = Theme.Font(15F, FontStyle.Bold))
                    using (var sub = Theme.Font(9.5F))
                    using (var bold = Theme.Font(9.5F, FontStyle.Bold))
                    using (var body = Theme.Font(9F))
                    {
                        if (rowIndex == 0)
                        {
                            e.Graphics.DrawString("PC SERVICES SYSTEM — " + title.ToUpperInvariant(), h1, Brushes.Black, left, y); y += 28;
                            e.Graphics.DrawString(subtitle, sub, Brushes.DimGray, left, y); y += 22;
                            e.Graphics.DrawString(summaryLine, bold, Brushes.Black, left, y); y += 26;
                            e.Graphics.DrawLine(Pens.Gray, left, y, left + maxW, y); y += 12;
                        }

                        var cols = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                        if (cols.Count > 0)
                        {
                            float colW = maxW / cols.Count;
                            for (int c = 0; c < cols.Count; c++)
                                e.Graphics.DrawString(cols[c].HeaderText, bold, Brushes.Black, new RectangleF(left + c * colW, y, colW - 6, 20));
                            y += 22;
                            e.Graphics.DrawLine(Pens.LightGray, left, y, left + maxW, y); y += 6;

                            while (rowIndex < grid.Rows.Count)
                            {
                                if (y > e.MarginBounds.Bottom - 24) { e.HasMorePages = true; return; }
                                var row = grid.Rows[rowIndex];
                                for (int c = 0; c < cols.Count; c++)
                                {
                                    var txt = Convert.ToString(row.Cells[cols[c].Index].FormattedValue);
                                    e.Graphics.DrawString(txt, body, Brushes.Black, new RectangleF(left + c * colW, y, colW - 6, 20));
                                }
                                y += 20;
                                rowIndex++;
                            }
                        }
                        e.HasMorePages = false;
                    }
                };

                bool hasPdfPrinter = PrinterSettings.InstalledPrinters.Cast<string>()
                    .Any(n => string.Equals(n, "Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase));

                if (hasPdfPrinter)
                {
                    using (var save = new SaveFileDialog
                    {
                        Filter = "PDF file (*.pdf)|*.pdf",
                        FileName = title.ToLowerInvariant().Replace(" ", "-") + "-" + DateTime.Today.ToString("yyyyMMdd") + ".pdf"
                    })
                    {
                        if (save.ShowDialog(owner) != DialogResult.OK) return;
                        doc.PrinterSettings.PrinterName = "Microsoft Print to PDF";
                        doc.PrinterSettings.PrintToFile = true;
                        doc.PrinterSettings.PrintFileName = save.FileName;
                        doc.Print();
                        MessageBox.Show(owner, "PDF saved to:\r\n" + save.FileName, "Generate PDF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                else
                {
                    using (var preview = new PrintPreviewDialog { Document = doc, Width = 860, Height = 640 })
                        preview.ShowDialog(owner);
                }
            }
        }
    }

    /// <summary>
    /// Modal dialog displayed when a user clicks any graph, providing Descriptive statistics,
    /// Analytical insights, and a ranked breakdown table.
    /// </summary>
    public sealed class ChartAnalysisDialog : Form
    {
        public ChartAnalysisDialog(
            InteractiveChartPanel sourceChart,
            string title,
            string subtitle,
            ChartKind kind,
            bool formatAsCurrency,
            IList<ChartDatum> data,
            ChartDatum selected)
        {
            var items = (data ?? new List<ChartDatum>()).ToList();
            bool isCumulative = !string.IsNullOrEmpty(title) &&
                title.IndexOf("Cumulative", StringComparison.OrdinalIgnoreCase) >= 0;

            Text = (string.IsNullOrWhiteSpace(title) ? "Chart" : title) + " — Analytics";
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(960, (int)(wa.Width * 0.90)), Math.Min(700, (int)(wa.Height * 0.90)));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;
            Padding = new Padding(Theme.Space4);

            Func<decimal, string> fmt = v => formatAsCurrency
                ? "₱" + v.ToString("#,##0.00", CultureInfo.CurrentCulture)
                : v.ToString("N0", CultureInfo.CurrentCulture);

            Func<decimal, string> fmtAvg = v => formatAsCurrency
                ? "₱" + v.ToString("#,##0.00", CultureInfo.CurrentCulture)
                : v.ToString("N1", CultureInfo.CurrentCulture);

            decimal total = items.Count == 0 ? 0m : (isCumulative ? items.Max(x => x.Value) : items.Sum(x => x.Value));
            decimal sumForShare = items.Sum(x => x.Value);
            decimal avg = items.Count == 0 ? 0m : items.Average(x => x.Value);
            var orderedDesc = items.OrderByDescending(x => x.Value).ToList();
            var highest = orderedDesc.FirstOrDefault();
            var lowest = orderedDesc.LastOrDefault();

            var sortedVals = items.Select(x => x.Value).OrderBy(x => x).ToList();
            decimal median = 0m;
            if (sortedVals.Count > 0)
            {
                int mid = sortedVals.Count / 2;
                median = sortedVals.Count % 2 == 1
                    ? sortedVals[mid]
                    : (sortedVals[mid - 1] + sortedVals[mid]) / 2m;
            }

            SuspendLayout();

            // Header (opaque background, explicit non-overlapping layout)
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = selected != null ? 104 : 68,
                BackColor = Theme.PageBg,
                Padding = new Padding(0, 0, 0, Theme.Space2)
            };
            var lblTitle = new Label
            {
                Text = string.IsNullOrWhiteSpace(title) ? "Chart Analysis" : title,
                AutoSize = true,
                Location = new Point(0, 0),
                Font = Theme.PageTitleFont,
                ForeColor = Theme.TextPrimary,
                BackColor = Theme.PageBg,
                UseMnemonic = false
            };
            var lblSub = new Label
            {
                Text = string.IsNullOrWhiteSpace(subtitle) ? "Analytical breakdown" : subtitle,
                AutoSize = true,
                Location = new Point(2, 34),
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                BackColor = Theme.PageBg,
                UseMnemonic = false
            };
            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(lblSub);

            if (selected != null)
            {
                int selRank = orderedDesc.FindIndex(x => ReferenceEquals(x, selected) || string.Equals(x.Label, selected.Label, StringComparison.OrdinalIgnoreCase)) + 1;
                decimal selShare = sumForShare > 0 ? (selected.Value / sumForShare) * 100m : 0m;
                decimal diffPct = avg > 0 ? ((selected.Value - avg) / avg) * 100m : 0m;
                string vsAvgText = Math.Round(diffPct, 1) == 0m ? "No change" : (diffPct > 0 ? "+" + diffPct.ToString("N1") + "% above avg" : diffPct.ToString("N1") + "% below avg");

                var selBanner = new Label
                {
                    AutoSize = true,
                    Location = new Point(0, 64),
                    BackColor = Color.FromArgb(235, 244, 255),
                    ForeColor = Theme.Accent,
                    Font = Theme.SmallBoldFont,
                    UseMnemonic = false,
                    Padding = new Padding(Theme.Space3, 5, Theme.Space3, 5),
                    Text = string.Format(
                        "Selected: {0}  |  Value: {1}  |  Share: {2:N1}%  |  Rank #{3} of {4} ({5})",
                        selected.Label, fmt(selected.Value), selShare, Math.Max(1, selRank), items.Count, vsAvgText)
                };
                headerPanel.Controls.Add(selBanner);
            }

            // KPI Summary Row
            var stats = new StatCardRow();
            stats.AddCard(isCumulative ? "Peak cumulative" : "Overall total", fmt(total), Theme.Accent);
            stats.AddCard("Average", fmtAvg(avg), Theme.PillProgressFg);
            stats.AddCard("Highest", highest == null ? "—" : fmt(highest.Value), Theme.Success);
            stats.AddCard("Lowest", lowest == null ? "—" : fmt(lowest.Value), Theme.Warning);

            // Single-paragraph Description card (text generated by DashboardController)
            string descriptionParagraph = PCServicesSystem.Controllers.DashboardController.BuildChartDescription(
                title, kind == ChartKind.LineArea, formatAsCurrency, items);
            var descCard = CreateInsightCard("Description", Theme.Accent, descriptionParagraph);
            descCard.Dock = DockStyle.Top;
            descCard.Height = 112;

            // Breakdown Grid (Dock=Fill directly on Form — no nested AutoScroll ghosting)
            var gridCard = new SurfaceCard
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Theme.Space3)
            };
            var gridTitle = new Label
            {
                Text = "Detailed Breakdown",
                Dock = DockStyle.Top,
                Height = 30,
                UseMnemonic = false,
                BackColor = Theme.PageBg,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextPrimary,
                Padding = new Padding(0, 6, 0, 0)
            };
            var grid = new StyledGrid();
            grid.RowTemplate.Height = 36;
            var emptyLbl = new Label
            {
                Text = "No data in this period",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.TextSecondary,
                Font = Theme.BodyFont,
                UseMnemonic = false,
                Visible = items.Count == 0
            };
            var rows = orderedDesc.Select((d, idx) =>
            {
                decimal share = sumForShare > 0 ? (d.Value / sumForShare) * 100m : 0m;
                decimal delta = avg > 0 ? ((d.Value - avg) / avg) * 100m : 0m;
                string vsAvg = Math.Round(delta, 1) == 0m ? "No change" : ((delta > 0 ? "+" : "") + delta.ToString("N1") + "%");
                return new
                {
                    Rank = "#" + (idx + 1),
                    Category = d.Label,
                    Value = fmt(d.Value),
                    Share = share.ToString("N1") + "%",
                    VsAverage = vsAvg
                };
            }).ToList();

            grid.DataSource = rows;
            grid.Visible = rows.Count > 0;
            if (grid.Columns["VsAverage"] != null) grid.Columns["VsAverage"].HeaderText = "vs. Average";

            grid.DataBindingComplete += (s, e) =>
            {
                if (selected == null) return;
                for (int i = 0; i < grid.Rows.Count; i++)
                {
                    var cat = Convert.ToString(grid.Rows[i].Cells["Category"].Value);
                    if (string.Equals(cat, selected.Label, StringComparison.OrdinalIgnoreCase))
                    {
                        grid.ClearSelection();
                        grid.Rows[i].Selected = true;
                        grid.CurrentCell = grid.Rows[i].Cells[0];
                        break;
                    }
                }
            };

            if (rows.Count > 0)
                gridCard.Controls.Add(grid);
            else
                gridCard.Controls.Add(emptyLbl);

            // Footer with Close button only
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, Theme.Space2, 0, 0),
                BackColor = Theme.PageBg
            };
            var btnClose = new Button { Text = "Close", Width = 100 };
            Theme.ApplyPrimaryButton(btnClose);
            btnClose.Click += (s, e) => Close();
            footer.Controls.Add(btnClose);

            var spacer = new Panel { Dock = DockStyle.Top, Height = Theme.Space2, BackColor = Theme.PageBg };

            Controls.Add(gridCard);
            Controls.Add(footer);
            Controls.Add(gridTitle);
            Controls.Add(spacer);
            Controls.Add(descCard);
            Controls.Add(stats);
            Controls.Add(headerPanel);
            ResumeLayout(true);
        }

        private static Panel CreateInsightCard(string heading, Color accent, string bodyText)
        {
            var card = new SurfaceCard
            {
                Dock = DockStyle.Top,
                Height = 112,
                Padding = new Padding(Theme.Space4)
            };
            var titleLbl = new Label
            {
                Text = heading,
                Dock = DockStyle.Top,
                Height = 24,
                Font = Theme.SectionTitleFont,
                ForeColor = accent,
                UseMnemonic = false
            };
            var body = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.CardBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.BodyFont,
                UseMnemonic = false,
                Padding = new Padding(0, 4, 0, 0),
                Text = bodyText ?? string.Empty
            };
            card.Controls.Add(body);
            card.Controls.Add(titleLbl);
            return card;
        }

        private static string BuildDescriptiveText(
            string title,
            ChartKind kind,
            List<ChartDatum> items,
            decimal total,
            decimal sumForShare,
            decimal avg,
            decimal median,
            ChartDatum highest,
            ChartDatum lowest,
            ChartDatum selected,
            bool isCumulative,
            Func<decimal, string> fmt,
            Func<decimal, string> fmtAvg)
        {
            if (items.Count == 0) return "No data available for this selection.";

            var sb = new StringBuilder();
            string itemWord = kind == ChartKind.LineArea ? "days" : "items";
            sb.AppendFormat("• Total: {0} across {1} {2}.\r\n", fmt(total), items.Count, itemWord);
            sb.AppendFormat("• Average: {0} per {1}.\r\n", fmtAvg(avg), kind == ChartKind.LineArea ? "day" : "item");

            if (highest != null)
            {
                decimal topShare = sumForShare > 0 ? (highest.Value / sumForShare) * 100m : 0m;
                sb.AppendFormat("• Highest: {0} — {1} ({2:N1}% of total).\r\n", highest.Label, fmt(highest.Value), topShare);
            }
            if (lowest != null && items.Count > 1)
            {
                decimal lowShare = sumForShare > 0 ? (lowest.Value / sumForShare) * 100m : 0m;
                sb.AppendFormat("• Lowest: {0} — {1} ({2:N1}% of total).\r\n", lowest.Label, fmt(lowest.Value), lowShare);
            }
            if (selected != null)
            {
                decimal selShare = sumForShare > 0 ? (selected.Value / sumForShare) * 100m : 0m;
                sb.AppendFormat("• Selected: {0} — {1} ({2:N1}% of total).", selected.Label, fmt(selected.Value), selShare);
            }
            return sb.ToString().TrimEnd();
        }

        private static string BuildAnalysisText(
            string title,
            ChartKind kind,
            List<ChartDatum> items,
            decimal sumForShare,
            decimal avg,
            ChartDatum highest,
            ChartDatum lowest,
            Func<decimal, string> fmt)
        {
            if (items.Count == 0) return "No insights yet — add data or widen your filter.";

            var sb = new StringBuilder();
            string lowerTitle = (title ?? "").ToLowerInvariant();
            decimal topShare = (highest != null && sumForShare > 0) ? (highest.Value / sumForShare) * 100m : 0m;

            if (kind == ChartKind.LineArea && items.Count >= 4)
            {
                int half = items.Count / 2;
                decimal firstHalfAvg = items.Take(half).Average(x => x.Value);
                decimal secondHalfAvg = items.Skip(half).Average(x => x.Value);
                decimal changePct = firstHalfAvg > 0 ? ((secondHalfAvg - firstHalfAvg) / firstHalfAvg) * 100m : 0m;
                string direction = changePct > 5m ? "going up" : changePct < -5m ? "going down" : "staying steady";
                sb.AppendFormat("• Trend: Results are {0} ({1}{2:N1}% vs. earlier days).\r\n",
                    direction, changePct >= 0 ? "+" : "", changePct);
                if (highest != null && lowest != null)
                    sb.AppendFormat("• Gap: Best day ({0}) was {1} higher than the lowest day ({2}).\r\n",
                        highest.Label, fmt(highest.Value - lowest.Value), lowest.Label);
            }
            else if (highest != null)
            {
                if (topShare >= 50m)
                    sb.AppendFormat("• Main driver: \"{0}\" makes up most of the chart ({1:N1}%).\r\n", highest.Label, topShare);
                else if (items.Count >= 2)
                    sb.AppendFormat("• Balanced: Spread across {0} groups, led by \"{1}\" ({2:N1}%).\r\n", items.Count, highest.Label, topShare);
            }

            // Simple, practical recommendation
            if (lowerTitle.Contains("payment"))
                sb.Append("• What to do: Keep your top payment method fast and ready, and keep other options available as backup.");
            else if (lowerTitle.Contains("status") || lowerTitle.Contains("pipeline"))
                sb.Append("• What to do: Check open statuses with high counts (like Pending or Waiting for Parts) so repairs do not get delayed.");
            else if (lowerTitle.Contains("technician") || lowerTitle.Contains("workload"))
            {
                if (highest != null && avg > 0 && highest.Value > avg * 1.5m)
                    sb.AppendFormat("• What to do: \"{0}\" has much more work than others — assign new tickets to other technicians to balance the load.", highest.Label);
                else
                    sb.Append("• What to do: Work is well balanced across your technicians.");
            }
            else if (lowerTitle.Contains("returning") || lowerTitle.Contains("retention"))
            {
                var ret = items.FirstOrDefault(x => x.Label != null && x.Label.IndexOf("Returning", StringComparison.OrdinalIgnoreCase) >= 0);
                decimal retPct = (ret != null && sumForShare > 0) ? (ret.Value / sumForShare) * 100m : 0m;
                if (retPct >= 40m)
                    sb.AppendFormat("• What to do: Good repeat rate ({0:N1}% returning). Keep rewarding loyal customers.", retPct);
                else
                    sb.AppendFormat("• What to do: Only {0:N1}% are returning. Follow up after repairs and offer loyalty rewards to bring customers back.", retPct);
            }
            else if (lowerTitle.Contains("loyalty"))
                sb.Append("• What to do: Remind Bronze members about loyalty points and perks so they return and move up to higher tiers.");
            else if (lowerTitle.Contains("branch"))
                sb.Append("• What to do: Check what works best at your top branch and apply it to help slower branches grow.");
            else
                sb.Append("• What to do: Check what drove your best days and consider running promos during slower periods.");

            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Popup dialog opened when clicking any Dashboard KPI card.
    /// Displays the KPI value, a plain-English explanation of what the analytics mean,
    /// an interactive graph, and a detailed breakdown table.
    /// </summary>
    public sealed class KpiAnalyticsDialog : Form
    {
        public KpiAnalyticsDialog(
            string kpiTitle,
            string kpiValue,
            Color accent,
            string meaningDescription,
            string chartTitle,
            string chartSubtitle,
            ChartKind chartKind,
            bool formatAsCurrency,
            IEnumerable<ChartDatum> chartData,
            IEnumerable<object> detailRows = null)
        {
            var items = (chartData ?? Enumerable.Empty<ChartDatum>()).ToList();

            Text = kpiTitle + " — KPI Analytics";
            Size = new Size(820, 680);
            MinimumSize = new Size(700, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;
            Padding = new Padding(Theme.Space4);

            // Top header with KPI Title + Value Pill
            var headerPanel = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = kpiTitle,
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = Theme.PageTitleFont,
                ForeColor = Theme.TextPrimary,
                Padding = new Padding(0, 8, 0, 0)
            };
            var valuePill = new Label
            {
                Text = "  " + (kpiValue ?? "0") + "  ",
                Dock = DockStyle.Right,
                AutoSize = true,
                Font = Theme.StatValueFont,
                ForeColor = accent,
                BackColor = Theme.CardBg,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(12, 6, 12, 6)
            };
            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(valuePill);

            // Plain-English "What This Means" Card
            var meaningCard = new SurfaceCard
            {
                Dock = DockStyle.Top,
                Height = 112,
                Padding = new Padding(Theme.Space3)
            };
            var lblMeaningHeading = new Label
            {
                Text = "What this means",
                Dock = DockStyle.Top,
                Height = 22,
                Font = Theme.SectionTitleFont,
                ForeColor = accent
            };
            var txtMeaning = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.CardBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.BodyFont,
                ScrollBars = ScrollBars.Vertical,
                TabStop = false,
                Text = string.IsNullOrWhiteSpace(meaningDescription)
                    ? "This KPI tracks current performance for your selected scope."
                    : meaningDescription
            };
            meaningCard.Controls.Add(txtMeaning);
            meaningCard.Controls.Add(lblMeaningHeading);

            var spacer1 = new Panel { Dock = DockStyle.Top, Height = Theme.Space2, BackColor = Color.Transparent };

            // Embedded Interactive Graph
            var chart = new InteractiveChartPanel(chartTitle, chartSubtitle, chartKind, formatAsCurrency)
            {
                Dock = DockStyle.Top,
                Height = 230
            };
            chart.SetData(items);

            var spacer2 = new Panel { Dock = DockStyle.Top, Height = Theme.Space2, BackColor = Color.Transparent };

            // Breakdown Table
            var gridCard = new SurfaceCard();
            var gridTitle = new Label
            {
                Text = "Detailed Breakdown",
                Dock = DockStyle.Top,
                Height = 26,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextPrimary
            };
            var grid = new StyledGrid();

            if (detailRows != null)
            {
                grid.DataSource = detailRows.ToList();
            }
            else
            {
                Func<decimal, string> fmt = v => formatAsCurrency
                    ? v.ToString("C2", CultureInfo.CurrentCulture)
                    : v.ToString("N0", CultureInfo.CurrentCulture);
                decimal total = items.Sum(x => x.Value);
                var autoRows = items
                    .OrderByDescending(x => x.Value)
                    .Select((d, idx) => new
                    {
                        Rank = "#" + (idx + 1),
                        Category = d.Label,
                        Value = fmt(d.Value),
                        Share = (total > 0 ? (d.Value / total) * 100m : 0m).ToString("N1") + "%"
                    }).ToList();
                grid.DataSource = autoRows;
            }

            gridCard.Controls.Add(grid);
            gridCard.Controls.Add(gridTitle);

            // Footer
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, Theme.Space2, 0, 0),
                BackColor = Color.Transparent
            };
            var btnClose = new Button { Text = "Close", Width = 100 };
            Theme.ApplyPrimaryButton(btnClose);
            btnClose.Click += (s, e) => Close();

            var btnExport = new Button { Text = "Export PNG", Width = 120 };
            Theme.ApplyOutlineButton(btnExport);
            btnExport.Click += (s, e) => chart.ExportAsPng(this);

            footer.Controls.Add(btnClose);
            footer.Controls.Add(btnExport);

            Controls.Add(gridCard);
            Controls.Add(footer);
            Controls.Add(spacer2);
            Controls.Add(chart);
            Controls.Add(spacer1);
            Controls.Add(meaningCard);
            Controls.Add(headerPanel);
        }
    }

    /// <summary>
    /// Strict View-only KPI drill-down dialog. Receives all aggregated metrics, charts, rows,
    /// and the single-paragraph Description from DashboardController / API.
    /// </summary>
    public sealed class KpiDrilldownDialog : Form
    {
        private readonly Func<Task<KpiDrilldownDto>> _loader;
        private readonly Action<string, int> _onRowDoubleClick;
        private readonly Func<KpiDrilldownDto, Task> _onCreateRetention;
        private KpiDrilldownDto _currentDto;
        private readonly Button _btnRetention;
        private readonly Label _lblTitle;
        private readonly Label _lblMeta;
        private readonly Panel _contentHost;
        private readonly Label _lblLoading;

        public KpiDrilldownDialog(
            string initialTitle,
            string initialMeta,
            Func<Task<KpiDrilldownDto>> loader,
            Action<string, int> onRowDoubleClick = null,
            Func<KpiDrilldownDto, Task> onCreateRetention = null)
        {
            _loader = loader;
            _onRowDoubleClick = onRowDoubleClick;
            _onCreateRetention = onCreateRetention;

            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Text = initialTitle;
            Size = new Size(Math.Min(960, (int)(wa.Width * 0.90)), Math.Min(700, (int)(wa.Height * 0.90)));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.PageBg;
            Font = Theme.BodyFont;

            // Header Dock=Top (~90px)
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 88,
                BackColor = Theme.CardBg,
                Padding = new Padding(Theme.Space6, Theme.Space3, Theme.Space6, Theme.Space3)
            };
            header.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            _lblTitle = new Label
            {
                Text = initialTitle,
                Dock = DockStyle.Top,
                Height = 34,
                Font = Theme.PageTitleFont,
                ForeColor = Theme.TextPrimary,
                UseMnemonic = false
            };
            _lblMeta = new Label
            {
                Text = initialMeta ?? string.Empty,
                Dock = DockStyle.Top,
                Height = 24,
                Font = Theme.SmallFont,
                ForeColor = Theme.TextSecondary,
                UseMnemonic = false
            };
            header.Controls.Add(_lblMeta);
            header.Controls.Add(_lblTitle);

            // Footer Dock=Bottom (~56px) with Close button only
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Theme.CardBg,
                Padding = new Padding(Theme.Space6, Theme.Space2, Theme.Space6, Theme.Space2)
            };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };
            _btnRetention = new Button
            {
                Text = "+ Create retention action",
                Width = 196,
                Dock = DockStyle.Left,
                Visible = _onCreateRetention != null,
                Enabled = false
            };
            Theme.ApplyOutlineButton(_btnRetention);
            _btnRetention.Click += async (s, e) =>
            {
                if (_onCreateRetention != null && _currentDto != null)
                    await _onCreateRetention(_currentDto);
            };
            footer.Controls.Add(_btnRetention);

            var btnClose = new Button { Text = "Close", Width = 104, Dock = DockStyle.Right };
            Theme.ApplyPrimaryButton(btnClose);
            btnClose.Click += (s, e) => Close();
            footer.Controls.Add(btnClose);
            CancelButton = btnClose;

            // Content Dock=Fill with AutoScroll=true
            _contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.PageBg,
                Padding = new Padding(Theme.Space6, Theme.Space4, Theme.Space6, Theme.Space4)
            };

            _lblLoading = new Label
            {
                Text = "Loading analytics...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextSecondary,
                UseMnemonic = false
            };
            _contentHost.Controls.Add(_lblLoading);

            Controls.Add(_contentHost);
            Controls.Add(footer);
            Controls.Add(header);

            Shown += async (s, e) => await LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                var dto = await _loader();
                if (IsDisposed || Disposing) return;
                RenderDto(dto);
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                _lblLoading.Text = "Unable to load analytics: " + ex.Message;
                _lblLoading.ForeColor = Theme.Danger;
            }
        }

        private void RenderDto(KpiDrilldownDto dto)
        {
            _currentDto = dto;
            if (_btnRetention != null) _btnRetention.Enabled = dto != null;
            _lblTitle.Text = dto.KpiTitle ?? Text;
            Text = _lblTitle.Text;
            _lblMeta.Text = string.Format("{0}   \u2022   {1}", dto.PeriodLabel ?? "", dto.BranchLabel ?? "All branches");

            _contentHost.SuspendLayout();
            _contentHost.Controls.Clear();

            // 1. Summary row
            var summaryRow = new StatCardRow();
            var palette = new[] { Theme.Accent, Theme.Success, Theme.PillProgressFg, Theme.Warning, Theme.AccentLight };
            int idx = 0;
            foreach (var m in dto.SummaryMetrics ?? new List<KpiMetricDto>())
            {
                var tile = summaryRow.AddCard(m.Label, m.Value, palette[idx % palette.Length]);
                if (!string.IsNullOrWhiteSpace(m.ChangeText))
                    tile.SetChange(m.ChangeText, m.ChangeDirection);
                idx++;
            }

            // 2. Charts row (1, 2, or 3 charts side-by-side)
            var charts = new List<KpiChartBlockDto>();
            if (dto.PrimaryChart != null) charts.Add(dto.PrimaryChart);
            if (dto.SecondaryChart != null) charts.Add(dto.SecondaryChart);
            if (dto.TertiaryChart != null) charts.Add(dto.TertiaryChart);

            Control chartContainer = null;
            if (charts.Count > 0)
            {
                var tbl = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 235,
                    ColumnCount = charts.Count,
                    RowCount = 1,
                    BackColor = Theme.PageBg,
                    Padding = new Padding(0, 0, 0, Theme.Space3)
                };
                float pct = 100F / charts.Count;
                for (int i = 0; i < charts.Count; i++)
                {
                    tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));
                    var cb = charts[i];
                    var panel = new InteractiveChartPanel(cb.Title, cb.Subtitle, ParseChartKind(cb.Kind), cb.FormatAsCurrency)
                    {
                        Dock = DockStyle.Fill,
                        Margin = new Padding(i == 0 ? 0 : Theme.Space2, 0, i == charts.Count - 1 ? 0 : Theme.Space2, 0)
                    };
                    panel.SetData((cb.Points ?? new List<KpiChartPointDto>()).Select(p => new ChartDatum
                    {
                        Key = p.Key,
                        Label = p.Label,
                        Value = p.Value
                    }));
                    tbl.Controls.Add(panel, i, 0);
                }
                chartContainer = tbl;
            }

            // 3. Single-paragraph "Description" card (non-italic normal font)
            var descCard = new SurfaceCard
            {
                Dock = DockStyle.Top,
                Height = 112,
                Padding = new Padding(Theme.Space4)
            };
            var lblDescTitle = new Label
            {
                Text = "Description",
                Dock = DockStyle.Top,
                Height = 22,
                Font = Theme.SectionTitleFont,
                ForeColor = Theme.TextPrimary,
                UseMnemonic = false
            };
            var txtDesc = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.CardBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.BodyFont,
                UseMnemonic = false,
                Padding = new Padding(0, 4, 0, 0),
                Text = string.IsNullOrWhiteSpace(dto.Description) ? "No data in this period." : dto.Description
            };
            descCard.Controls.Add(txtDesc);
            descCard.Controls.Add(lblDescTitle);

            var descSpacer = new Panel { Dock = DockStyle.Top, Height = Theme.Space3, BackColor = Theme.PageBg };

            // 4. Optional "Not ordered in N days" filter bar (Customers KPI)
            FlowLayoutPanel inactivityBar = null;
            CheckBox chkInactive = null;
            NumericUpDown numDays = null;
            if (dto.SupportsInactivityFilter)
            {
                inactivityBar = new FlowLayoutPanel
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    BackColor = Theme.PageBg,
                    Padding = new Padding(0, Theme.Space1, 0, Theme.Space1)
                };
                chkInactive = new CheckBox
                {
                    Text = "Not ordered in",
                    AutoSize = true,
                    UseMnemonic = false,
                    ForeColor = Theme.TextPrimary,
                    Font = Theme.BodyFont,
                    Padding = new Padding(0, 3, 4, 0)
                };
                numDays = new NumericUpDown
                {
                    Minimum = 1,
                    Maximum = 365,
                    Value = 30,
                    Width = 64
                };
                var lblDays = new Label
                {
                    Text = "days",
                    AutoSize = true,
                    UseMnemonic = false,
                    ForeColor = Theme.TextSecondary,
                    Padding = new Padding(4, 5, 0, 0)
                };
                inactivityBar.Controls.Add(chkInactive);
                inactivityBar.Controls.Add(numDays);
                inactivityBar.Controls.Add(lblDays);
            }

            // 5. Breakdown Table (ReadOnly, FullRowSelect, no row headers, Fill columns, 36px rows)
            var tableCard = new SurfaceCard
            {
                Dock = DockStyle.Top,
                Height = 260,
                Padding = new Padding(Theme.Space3)
            };
            var grid = new StyledGrid();
            grid.RowTemplate.Height = 36;
            grid.ShowCellToolTips = true;

            var emptyLbl = new Label
            {
                Text = "No data in this period",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.BodyFont,
                ForeColor = Theme.TextSecondary,
                UseMnemonic = false
            };

            var allRows = dto.Rows ?? new List<KpiTableRowDto>();
            var cols = dto.Columns ?? new List<string>();

            Action bindGrid = () =>
            {
                IEnumerable<KpiTableRowDto> filtered = allRows;
                if (chkInactive != null && chkInactive.Checked && numDays != null)
                {
                    int minDays = (int)numDays.Value;
                    filtered = filtered.Where(r => r.DaysSinceLastOrder >= minDays);
                }
                var list = filtered.ToList();

                var dt = new System.Data.DataTable();
                dt.Columns.Add("_EntityId", typeof(int));
                for (int c = 0; c < cols.Count; c++)
                    dt.Columns.Add(cols[c], typeof(string));

                foreach (var r in list)
                {
                    var vals = new object[cols.Count + 1];
                    vals[0] = r.EntityId;
                    string[] raw = { r.Col1, r.Col2, r.Col3, r.Col4, r.Col5, r.Col6, r.Col7, r.Col8 };
                    for (int c = 0; c < cols.Count; c++)
                        vals[c + 1] = c < raw.Length ? (raw[c] ?? string.Empty) : string.Empty;
                    dt.Rows.Add(vals);
                }

                grid.DataSource = dt;
                if (grid.Columns["_EntityId"] != null) grid.Columns["_EntityId"].Visible = false;
                grid.Visible = list.Count > 0;
                emptyLbl.Visible = list.Count == 0;
            };

            if (chkInactive != null) chkInactive.CheckedChanged += (s, e) => bindGrid();
            if (numDays != null) numDays.ValueChanged += (s, e) => { if (chkInactive != null && chkInactive.Checked) bindGrid(); };

            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0 || _onRowDoubleClick == null) return;
                var val = grid.Rows[e.RowIndex].Cells["_EntityId"]?.Value;
                if (val != null && int.TryParse(val.ToString(), out int entityId) && entityId > 0)
                    _onRowDoubleClick(dto.RowActionType ?? "receipt", entityId);
            };

            bindGrid();

            tableCard.Controls.Add(emptyLbl);
            tableCard.Controls.Add(grid);

            // Add in Dock=Top reverse order so they stack top-to-bottom cleanly inside AutoScroll host
            _contentHost.Controls.Add(tableCard);
            if (inactivityBar != null) _contentHost.Controls.Add(inactivityBar);
            _contentHost.Controls.Add(descSpacer);
            _contentHost.Controls.Add(descCard);
            if (chartContainer != null) _contentHost.Controls.Add(chartContainer);
            _contentHost.Controls.Add(summaryRow);

            _contentHost.ResumeLayout(true);
        }

        private static ChartKind ParseChartKind(string kind)
        {
            if (string.Equals(kind, "LineArea", StringComparison.OrdinalIgnoreCase)) return ChartKind.LineArea;
            if (string.Equals(kind, "Donut", StringComparison.OrdinalIgnoreCase)) return ChartKind.Donut;
            if (string.Equals(kind, "HorizontalBar", StringComparison.OrdinalIgnoreCase)) return ChartKind.HorizontalBar;
            return ChartKind.Bar;
        }
    }
}
