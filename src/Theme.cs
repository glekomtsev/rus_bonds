using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(9, 13, 18);
        public static readonly Color Bg2 = Color.FromArgb(12, 17, 24);
        public static readonly Color Panel = Color.FromArgb(17, 23, 31);
        public static readonly Color Panel2 = Color.FromArgb(22, 30, 40);
        public static readonly Color Panel3 = Color.FromArgb(29, 39, 52);
        public static readonly Color Border = Color.FromArgb(40, 52, 67);
        public static readonly Color BorderSoft = Color.FromArgb(29, 39, 51);
        public static readonly Color Text = Color.FromArgb(226, 235, 246);
        public static readonly Color Muted = Color.FromArgb(139, 155, 176);
        public static readonly Color Muted2 = Color.FromArgb(101, 117, 137);
        public static readonly Color Accent = Color.FromArgb(76, 141, 255);
        public static readonly Color AccentHover = Color.FromArgb(103, 162, 255);
        public static readonly Color AccentDark = Color.FromArgb(54, 110, 214);
        public static readonly Color Green = Color.FromArgb(90, 220, 150);
        public static readonly Color Red = Color.FromArgb(255, 105, 120);
        public static readonly Color Gold = Color.FromArgb(246, 199, 80);
        public static readonly Color Orange = Color.FromArgb(255, 165, 80);
        public static readonly Color Cyan = Color.FromArgb(80, 210, 230);

        public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public static readonly Font FontTitle = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font FontH1 = new Font("Segoe UI Semibold", 13.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontH2 = new Font("Segoe UI Semibold", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBody = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontBodyBold = new Font("Segoe UI Semibold", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontSmall = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontSmallBold = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontGrid = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontGridBold = new Font("Segoe UI Semibold", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontGridHeader = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontScore = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font FontMono = new Font("Consolas", 9f, FontStyle.Regular, GraphicsUnit.Point);

        public static GraphicsPath RoundedPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle rect, int radius, Color color)
        {
            using (GraphicsPath path = RoundedPath(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRoundedBorder(Graphics g, Rectangle rect, int radius, Color color, float width)
        {
            using (GraphicsPath path = RoundedPath(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void SetDoubleBuffered(Control control)
        {
            try
            {
                PropertyInfo property = typeof(Control).GetProperty(
                    "DoubleBuffered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (property != null)
                {
                    property.SetValue(control, true, null);
                }
            }
            catch
            {
            }
        }

        public static string FormatDate(DateTime? date)
        {
            return date.HasValue ? date.Value.ToString("dd.MM.yyyy", Ru) : "\u2014";
        }

        public static string FormatDateTime(DateTime? date)
        {
            return date.HasValue ? date.Value.ToString("dd.MM.yyyy HH:mm", Ru) : "\u2014";
        }

        public static string FormatPrice(double value)
        {
            if (value <= 0)
            {
                return "\u2014";
            }
            return value.ToString(value < 10 ? "N3" : "N2", Ru);
        }

        public static string FormatPercent(double value, int digits)
        {
            if (value <= 0)
            {
                return "\u2014";
            }
            return value.ToString("N" + digits.ToString(CultureInfo.InvariantCulture), Ru) + "%";
        }

        public static string FormatNumber(double value, int digits)
        {
            return value.ToString("N" + digits.ToString(CultureInfo.InvariantCulture), Ru);
        }

        public static string FormatChange(double value)
        {
            string sign = value > 0 ? "+" : string.Empty;
            return sign + value.ToString("N2", Ru) + "%";
        }

        public static string FormatDurationYears(double years)
        {
            if (years <= 0)
            {
                return "\u2014";
            }
            if (years < 1.0)
            {
                return years.ToString("N2", Ru) + " \u0433.";
            }
            return years.ToString("N1", Ru) + " \u0433.";
        }

        public static string FormatCompactMoney(double value)
        {
            if (value <= 0)
            {
                return "\u2014";
            }
            if (value >= 1000000000.0)
            {
                return (value / 1000000000.0).ToString("N2", Ru) + " \u043c\u043b\u0440\u0434";
            }
            if (value >= 1000000.0)
            {
                return (value / 1000000.0).ToString("N1", Ru) + " \u043c\u043b\u043d";
            }
            if (value >= 1000.0)
            {
                return (value / 1000.0).ToString("N1", Ru) + " \u0442\u044b\u0441";
            }
            return value.ToString("N0", Ru);
        }

        public static string FormatMoney(double value, string currency)
        {
            if (value <= 0)
            {
                return "\u2014";
            }
            string suffix = currency == "RUB" ? "\u00a0\u20bd" : " " + currency;
            return value.ToString("N2", Ru) + suffix;
        }

        public static string NormalizeCurrency(string faceUnit)
        {
            if (string.IsNullOrEmpty(faceUnit))
            {
                return "RUB";
            }
            string value = faceUnit.Trim().ToUpperInvariant();
            if (value == "SUR" || value == "RUB" || value == "RUR")
            {
                return "RUB";
            }
            return value;
        }

        public static string ShortBondType(string fullType)
        {
            if (string.IsNullOrEmpty(fullType))
            {
                return "\u041f\u0440\u043e\u0447.";
            }
            string value = fullType.ToLowerInvariant();
            if (value.IndexOf("\u043f\u043b\u0430\u0432\u0430\u044e\u0449", StringComparison.Ordinal) >= 0)
            {
                return "\u0424\u043b\u043e\u0430\u0442\u0435\u0440";
            }
            if (value.IndexOf("\u0430\u043c\u043e\u0440\u0442\u0438\u0437", StringComparison.Ordinal) >= 0)
            {
                return "\u0410\u043c\u043e\u0440\u0442\u0438\u0437.";
            }
            if (value.IndexOf("\u0438\u043d\u0434\u0435\u043a\u0441\u0438\u0440", StringComparison.Ordinal) >= 0 ||
                value.IndexOf("\u043b\u0438\u043d\u043a\u0435\u0440", StringComparison.Ordinal) >= 0)
            {
                return "\u041b\u0438\u043d\u043a\u0435\u0440";
            }
            if (value.IndexOf("\u0434\u0438\u0441\u043a\u043e\u043d\u0442", StringComparison.Ordinal) >= 0)
            {
                return "\u0414\u0438\u0441\u043a\u043e\u043d\u0442";
            }
            if (value.IndexOf("\u0444\u0438\u043a\u0441\u0438\u0440\u043e\u0432\u0430\u043d", StringComparison.Ordinal) >= 0)
            {
                return "\u0424\u0438\u043a\u0441.";
            }
            return "\u041f\u0440\u043e\u0447.";
        }

        public static bool TryParseDouble(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string cleaned = text.Trim()
                .Replace(" ", string.Empty)
                .Replace("\u00a0", string.Empty)
                .Replace("%", string.Empty)
                .Replace("\u20bd", string.Empty)
                .Replace("$", string.Empty);
            if (cleaned.Length == 0)
            {
                return false;
            }
            if (double.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }
            if (double.TryParse(cleaned, NumberStyles.Any, Ru, out value))
            {
                return true;
            }
            cleaned = cleaned.Replace(',', '.');
            return double.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        public static void TryEnableDarkTitleBar(IntPtr handle)
        {
            try
            {
                int enabled = 1;
                if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static void TryEnableDarkScrollbars(IntPtr handle)
        {
            try
            {
                SetWindowTheme(handle, "DarkMode_Explorer", null);
            }
            catch
            {
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);
    }
}
