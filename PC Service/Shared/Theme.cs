using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PCServicesSystem
{
    /// <summary>
    /// Single source of truth for all colors, status pills, typography, spacing, and control styling.
    /// </summary>
    public static class Theme
    {
        // Core palette (modern midnight slate + electric indigo + crisp alabaster canvas)
        public static readonly Color SidebarBg = Color.FromArgb(11, 17, 32);         // #0B1120
        public static readonly Color SidebarHover = Color.FromArgb(24, 35, 56);      // #182338
        public static readonly Color SidebarDivider = Color.FromArgb(38, 52, 77);    // #26344D
        public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);    // #CBD5E1
        public static readonly Color SidebarMuted = Color.FromArgb(148, 163, 184);   // #94A3B8

        public static readonly Color Accent = Color.FromArgb(79, 70, 229);           // #4F46E5
        public static readonly Color AccentHover = Color.FromArgb(67, 56, 202);      // #4338CA
        public static readonly Color AccentPressed = Color.FromArgb(55, 48, 163);    // #3730A3
        public static readonly Color AccentLight = Color.FromArgb(14, 165, 233);     // #0EA5E9
        public static readonly Color SelectionBg = Color.FromArgb(238, 242, 255);    // #EEF2FF

        public static readonly Color PageBg = Color.FromArgb(244, 246, 250);         // #F4F6FA
        public static readonly Color CardBg = Color.White;                           // #FFFFFF
        public static readonly Color CardShadow = Color.FromArgb(232, 236, 244);     // subtle soft edge
        public static readonly Color Border = Color.FromArgb(226, 232, 240);         // #E2E8F0
        public static readonly Color InputBorder = Color.FromArgb(203, 213, 225);    // #CBD5E1
        public static readonly Color RowHover = Color.FromArgb(245, 247, 255);       // soft indigo tint
        public static readonly Color RowAlt = Color.FromArgb(250, 251, 254);         // #FAFBFE

        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);       // #0F172A
        public static readonly Color TextSecondary = Color.FromArgb(100, 116, 139);  // #64748B
        public static readonly Color TextOnDark = Color.White;

        public static readonly Color Danger = Color.FromArgb(225, 29, 72);           // #E11D48
        public static readonly Color DangerSoft = Color.FromArgb(255, 241, 242);     // #FFF1F2
        public static readonly Color DangerBorder = Color.FromArgb(254, 205, 211);   // #FECDD3
        public static readonly Color Success = Color.FromArgb(16, 185, 129);         // #10B981
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);         // #F59E0B

        // Status pill colors
        public static readonly Color PillPendingBg = Color.FromArgb(254, 243, 199);    // #FEF3C7
        public static readonly Color PillPendingFg = Color.FromArgb(146, 64, 14);      // #92400E
        public static readonly Color PillProgressBg = Color.FromArgb(219, 234, 254);   // #DBEAFE
        public static readonly Color PillProgressFg = Color.FromArgb(30, 64, 175);     // #1E40AF
        public static readonly Color PillReadyBg = Color.FromArgb(224, 231, 255);      // #E0E7FF
        public static readonly Color PillReadyFg = Color.FromArgb(55, 48, 163);        // #3730A3
        public static readonly Color PillCompletedBg = Color.FromArgb(220, 252, 231);  // #DCFCE7
        public static readonly Color PillCompletedFg = Color.FromArgb(22, 101, 52);    // #166534
        public static readonly Color PillCancelledBg = Color.FromArgb(241, 245, 249);  // #F1F5F9
        public static readonly Color PillCancelledFg = Color.FromArgb(71, 85, 105);    // #475569
        public static readonly Color PillDangerBg = Color.FromArgb(254, 226, 226);     // #FEE2E2
        public static readonly Color PillDangerFg = Color.FromArgb(153, 27, 27);       // #991B1B

        // Chart palette (modern vibrant indigo, sky, emerald, amber, rose, violet)
        public static readonly Color[] ChartPalette =
        {
            Color.FromArgb(79, 70, 229),   // #4F46E5 Indigo
            Color.FromArgb(14, 165, 233),  // #0EA5E9 Sky
            Color.FromArgb(16, 185, 129),  // #10B981 Emerald
            Color.FromArgb(245, 158, 11),  // #F59E0B Amber
            Color.FromArgb(244, 63, 94),   // #F43F5E Rose
            Color.FromArgb(139, 92, 246)   // #8B5CF6 Violet
        };

        // Avatar palette (high contrast text on soft backgrounds)
        private static readonly Color[] AvatarBgs =
        {
            Color.FromArgb(224, 231, 255),
            Color.FromArgb(209, 250, 229),
            Color.FromArgb(254, 243, 199),
            Color.FromArgb(224, 242, 254),
            Color.FromArgb(243, 232, 255)
        };
        private static readonly Color[] AvatarFgs =
        {
            Color.FromArgb(55, 48, 163),
            Color.FromArgb(6, 95, 70),
            Color.FromArgb(146, 64, 14),
            Color.FromArgb(7, 89, 133),
            Color.FromArgb(107, 33, 168)
        };

        // Spacing scale (4 / 8 / 12 / 16 / 24 px)
        public const int Space1 = 4;
        public const int Space2 = 8;
        public const int Space3 = 12;
        public const int Space4 = 16;
        public const int Space6 = 24;
        public const int Radius = 10;
        public const int SidebarWidth = 224;

        // Typography (Segoe UI)
        public const string FontFamilyName = "Segoe UI";
        public static Font PageTitleFont { get { return new Font(FontFamilyName, 19F, FontStyle.Bold); } }
        public static Font SectionTitleFont { get { return new Font(FontFamilyName, 12F, FontStyle.Bold); } }
        public static Font StatValueFont { get { return new Font(FontFamilyName, 22F, FontStyle.Bold); } }
        public static Font BodyFont { get { return new Font(FontFamilyName, 10F, FontStyle.Regular); } }
        public static Font BodyBoldFont { get { return new Font(FontFamilyName, 10F, FontStyle.Bold); } }
        public static Font BodyItalicFont { get { return new Font(FontFamilyName, 9.5F, FontStyle.Italic); } }
        public static Font TableHeaderFont { get { return new Font(FontFamilyName, 9F, FontStyle.Bold); } }
        public static Font SmallFont { get { return new Font(FontFamilyName, 9F, FontStyle.Regular); } }
        public static Font SmallBoldFont { get { return new Font(FontFamilyName, 8.5F, FontStyle.Bold); } }

        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            return new Font(FontFamilyName, size, style);
        }

        public static void GetStatusPillColors(string status, out Color back, out Color fore)
        {
            var v = (status ?? string.Empty).Trim().ToLowerInvariant();
            if (v == "ready for pickup" || v == "ready")
            {
                back = PillReadyBg; fore = PillReadyFg;
            }
            else if (v == "new")
            {
                back = PillProgressBg; fore = PillProgressFg;
            }
            else if (v == "returning")
            {
                back = PillCompletedBg; fore = PillCompletedFg;
            }
            else if (v == "inactive" || v == "cancelled" || v == "closed")
            {
                back = PillCancelledBg; fore = PillCancelledFg;
            }
            else if (Regex.IsMatch(v, "complete|paid|active|approved|resolved|done|released|enrolled|gold|platinum|available"))
            {
                back = PillCompletedBg; fore = PillCompletedFg;
            }
            else if (Regex.IsMatch(v, "progress|assign|diagnos|repair|ongoing|processing|silver|technician"))
            {
                back = PillProgressBg; fore = PillProgressFg;
            }
            else if (Regex.IsMatch(v, "pending|open|hold|wait|partial|bronze|standard|submitted|expiring|under review"))
            {
                back = PillPendingBg; fore = PillPendingFg;
            }
            else if (Regex.IsMatch(v, "low|out of|overdue|unpaid|urgent|high|fail|damaged|missing"))
            {
                back = PillDangerBg; fore = PillDangerFg;
            }
            else
            {
                back = PillCancelledBg; fore = PillCancelledFg;
            }
        }

        public static string FormatCompactCurrency(decimal value)
        {
            decimal abs = Math.Abs(value);
            string sym = CultureInfo.CurrentCulture.NumberFormat.CurrencySymbol;
            string sign = value < 0 ? "-" : "";
            if (abs >= 1000000000m) return sign + sym + (abs / 1000000000m).ToString("0.#", CultureInfo.CurrentCulture) + "B";
            if (abs >= 1000000m) return sign + sym + (abs / 1000000m).ToString("0.#", CultureInfo.CurrentCulture) + "M";
            if (abs >= 10000m) return sign + sym + (abs / 1000m).ToString("0.#", CultureInfo.CurrentCulture) + "K";
            return value.ToString("C2", CultureInfo.CurrentCulture);
        }

        public static void GetAvatarColors(string name, out Color back, out Color fore)
        {
            int hash = 0;
            if (!string.IsNullOrEmpty(name))
            {
                foreach (char c in name) hash = (hash * 31) + c;
            }
            int idx = Math.Abs(hash) % AvatarBgs.Length;
            back = AvatarBgs[idx];
            fore = AvatarFgs[idx];
        }

        public static GraphicsPath RoundedRect(Rectangle rect, int radius = Radius)
        {
            int d = Math.Max(2, radius * 2);
            var path = new GraphicsPath();
            if (rect.Width < d || rect.Height < d)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void ApplyPrimaryButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Accent;
            button.ForeColor = TextOnDark;
            button.Font = Font(9.5F, FontStyle.Bold);
            button.Padding = new Padding(Space3, 0, Space3, 0);
            button.Height = Math.Max(36, button.Height);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = AccentHover;
            button.FlatAppearance.MouseDownBackColor = AccentPressed;
            AttachRoundedRegion(button, Radius);
        }

        public static void ApplyOutlineButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = InputBorder;
            button.BackColor = CardBg;
            button.ForeColor = TextPrimary;
            button.Font = Font(9.5F, FontStyle.Regular);
            button.Padding = new Padding(Space3, 0, Space3, 0);
            button.Height = Math.Max(36, button.Height);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = RowHover;
            button.FlatAppearance.MouseDownBackColor = Border;
            AttachRoundedRegion(button, 8);
        }

        public static void ApplyDangerOutlineButton(Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = DangerBorder;
            button.BackColor = DangerSoft;
            button.ForeColor = Danger;
            button.Font = Font(9.5F, FontStyle.Bold);
            button.Padding = new Padding(Space3, 0, Space3, 0);
            button.Height = Math.Max(36, button.Height);
            button.Cursor = Cursors.Hand;
            button.FlatAppearance.MouseOverBackColor = PillDangerBg;
            button.FlatAppearance.MouseDownBackColor = DangerBorder;
            AttachRoundedRegion(button, 8);
        }

        public static void ApplyInput(Control input)
        {
            input.BackColor = CardBg;
            input.ForeColor = TextPrimary;
            input.Font = BodyFont;
            var tb = input as TextBox;
            if (tb != null) tb.BorderStyle = BorderStyle.FixedSingle;
            var cb = input as ComboBox;
            if (cb != null) cb.FlatStyle = FlatStyle.Flat;
        }

        public static void EnableDoubleBuffer(Control control)
        {
            typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(control, true, null);
        }

        public static void AttachRoundedRegion(Control control, int radius)
        {
            EventHandler update = (s, e) =>
            {
                if (control.Width <= 0 || control.Height <= 0) return;
                using (var path = RoundedRect(new Rectangle(0, 0, control.Width, control.Height), radius))
                    control.Region = new Region(path);
            };
            control.SizeChanged += update;
            control.HandleCreated += update;
        }

        /// <summary>
        /// Validates currency input: non-negative, at most 2 decimal places, and within a safe upper bound.
        /// </summary>
        public static bool ValidateMoney(string raw, out decimal amount, out string error, decimal maxAmount = 10000000m)
        {
            amount = 0m;
            error = null;
            var trimmed = (raw ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                error = "Please enter an amount.";
                return false;
            }
            if (!decimal.TryParse(trimmed, NumberStyles.Currency, CultureInfo.CurrentCulture, out amount) &&
                !decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out amount))
            {
                error = "Enter a valid monetary amount.";
                return false;
            }
            if (amount < 0m)
            {
                error = "Amount cannot be negative.";
                return false;
            }
            if (amount > maxAmount)
            {
                error = "Amount cannot exceed " + maxAmount.ToString("C2", CultureInfo.CurrentCulture) + ".";
                return false;
            }
            if (decimal.Round(amount, 2) != amount)
            {
                error = "Amount cannot have more than 2 decimal places.";
                return false;
            }
            return true;
        }
    }
}
