using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal enum ModernButtonKind
    {
        Primary,
        Secondary,
        Ghost,
        Danger
    }

    internal sealed class ModernButton : Button
    {
        private bool _hover;
        private bool _pressed;
        private ModernButtonKind _kind;

        public ModernButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Font = Theme.FontBodyBold;
            Height = 34;
            _kind = ModernButtonKind.Secondary;
            CornerRadius = 8;
        }

        public ModernButtonKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public int CornerRadius { get; set; }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color back;
            Color fore;
            Color border = Color.Transparent;

            if (!Enabled)
            {
                back = Theme.Panel2;
                fore = Theme.Muted2;
            }
            else
            {
                switch (_kind)
                {
                    case ModernButtonKind.Primary:
                        back = _pressed ? Theme.AccentDark : (_hover ? Theme.AccentHover : Theme.Accent);
                        fore = Color.White;
                        break;
                    case ModernButtonKind.Danger:
                        back = _pressed ? Color.FromArgb(190, 65, 80) : (_hover ? Color.FromArgb(235, 90, 105) : Color.FromArgb(215, 75, 90));
                        fore = Color.White;
                        break;
                    case ModernButtonKind.Ghost:
                        back = _hover ? Theme.Panel2 : Theme.Panel;
                        fore = _hover ? Theme.Text : Theme.Muted;
                        border = _hover ? Theme.Border : Color.Transparent;
                        break;
                    default:
                        back = _pressed ? Theme.Panel3 : (_hover ? Theme.Panel3 : Theme.Panel2);
                        fore = Theme.Text;
                        border = _hover ? Theme.Border : Theme.BorderSoft;
                        break;
                }
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedPath(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(back))
            {
                g.FillPath(brush, path);
                if (border != Color.Transparent)
                {
                    using (Pen pen = new Pen(border))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class TabButton : Control
    {
        private bool _hover;
        private bool _selected;
        private string _title;
        private int _count;

        public TabButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
            Font = Theme.FontH2;
            _title = string.Empty;
            Height = 40;
        }

        public string Title
        {
            get { return _title; }
            set { _title = value ?? string.Empty; Invalidate(); }
        }

        public int Count
        {
            get { return _count; }
            set { _count = value; Invalidate(); }
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color back = _selected ? Theme.Panel2 : (_hover ? Theme.Panel : Theme.Bg);
            Color fore = _selected ? Theme.Text : Theme.Muted;
            Color border = _selected ? Theme.Border : Color.Transparent;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedPath(rect, 9))
            using (SolidBrush brush = new SolidBrush(back))
            {
                g.FillPath(brush, path);
                if (border != Color.Transparent)
                {
                    using (Pen pen = new Pen(border))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            string countText = _count.ToString("N0", Theme.Ru);
            int countWidth = Math.Max(34, TextRenderer.MeasureText(countText, Theme.FontSmallBold).Width + 16);
            Rectangle badge = new Rectangle(Width - countWidth - 10, (Height - 20) / 2, countWidth, 20);
            Color badgeBack = _selected ? Color.FromArgb(44, 76, 141, 255) : Theme.Panel3;
            Color badgeFore = _selected ? Theme.Accent : Theme.Muted;
            using (GraphicsPath badgePath = Theme.RoundedPath(badge, 10))
            using (SolidBrush badgeBrush = new SolidBrush(badgeBack))
            {
                g.FillPath(badgeBrush, badgePath);
            }
            TextRenderer.DrawText(
                g,
                countText,
                Theme.FontSmallBold,
                badge,
                badgeFore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            Rectangle titleRect = new Rectangle(14, 0, Width - countWidth - 30, Height);
            TextRenderer.DrawText(
                g,
                _title,
                Font,
                titleRect,
                fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (_selected)
            {
                using (SolidBrush accent = new SolidBrush(Theme.Accent))
                {
                    g.FillRectangle(accent, 14, Height - 3, Math.Max(0, Width - 28), 3);
                }
            }
        }
    }

    internal sealed class CueTextBox : TextBox
    {
        private const int EmSetCueBanner = 0x1501;
        private string _cue;

        public CueTextBox()
        {
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = Theme.Panel2;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            _cue = string.Empty;
        }

        public string Cue
        {
            get { return _cue; }
            set
            {
                _cue = value ?? string.Empty;
                UpdateCue();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateCue();
        }

        private void UpdateCue()
        {
            if (IsHandleCreated)
            {
                SendMessage(Handle, EmSetCueBanner, new IntPtr(1), _cue);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
    }

    internal sealed class DarkComboBox : ComboBox
    {
        public DarkComboBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Panel2;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            ItemHeight = 24;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            int index = e.Index;
            if (index < 0)
            {
                index = SelectedIndex;
            }
            if (index < 0 || index >= Items.Count)
            {
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color back = selected ? Theme.Panel3 : Theme.Panel2;
            Color fore = selected ? Theme.Text : Theme.Muted;

            using (SolidBrush brush = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            string text = Convert.ToString(Items[index]);
            Rectangle textRect = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                text,
                Font,
                textRect,
                fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            const int WmPaint = 0x000F;
            if (m.Msg != WmPaint || Width <= 0 || Height <= 0)
            {
                return;
            }

            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush parent = new SolidBrush(Theme.Panel))
                {
                    g.FillRectangle(parent, ClientRectangle);
                }

                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                Color borderColor = Focused ? Theme.Accent : Theme.Border;
                using (GraphicsPath path = Theme.RoundedPath(rect, 5))
                using (SolidBrush back = new SolidBrush(Theme.Panel2))
                {
                    g.FillPath(back, path);
                    using (Pen border = new Pen(borderColor))
                    {
                        g.DrawPath(border, path);
                    }
                }

                string text = SelectedIndex >= 0 && SelectedIndex < Items.Count
                    ? Convert.ToString(Items[SelectedIndex])
                    : string.Empty;
                Rectangle textRect = new Rectangle(8, 0, Math.Max(0, Width - 30), Height);
                TextRenderer.DrawText(
                    g,
                    text,
                    Font,
                    textRect,
                    Enabled ? Theme.Text : Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                int cx = Width - 12;
                int cy = Height / 2;
                using (Pen arrow = new Pen(Theme.Muted, 1.4f))
                {
                    g.DrawLine(arrow, cx - 4, cy - 2, cx, cy + 2);
                    g.DrawLine(arrow, cx, cy + 2, cx + 4, cy - 2);
                }
            }
        }
    }

    // Наследуем Control, а не CheckBox: в CheckBox система рисует собственный
    // нативный глиф/рамку фокуса поверх UserPaint, из-за чего галочка
    // выглядела как наложение двух разных чекбоксов.
    internal sealed class DarkCheckBox : Control
    {
        private bool _checked;
        private bool _hover;

        public DarkCheckBox()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            AutoSize = false;
            Height = 28;
            Cursor = Cursors.Hand;
            Font = Theme.FontSmallBold;
            ForeColor = Theme.Muted;
            BackColor = Theme.Panel;
            TabStop = true;
        }

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value)
                {
                    return;
                }
                _checked = value;
                Invalidate();
                if (CheckedChanged != null)
                {
                    CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public void SetAutoWidth()
        {
            Width = TextRenderer.MeasureText(Text, Font).Width + 30;
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush background = new SolidBrush(BackColor))
            {
                g.FillRectangle(background, ClientRectangle);
            }

            Rectangle box = new Rectangle(1, (Height - 15) / 2, 15, 15);
            Color fill = Checked ? Theme.Accent : (_hover ? Theme.Panel3 : Theme.Panel2);
            Color border = Checked ? Theme.AccentHover : (_hover ? Theme.Border : Theme.BorderSoft);

            using (GraphicsPath path = Theme.RoundedPath(box, 3))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            if (Checked)
            {
                using (Pen mark = new Pen(Color.White, 2f))
                {
                    g.DrawLines(
                        mark,
                        new Point[]
                        {
                            new Point(box.X + 3, box.Y + 8),
                            new Point(box.X + 6, box.Y + 11),
                            new Point(box.X + 12, box.Y + 4)
                        });
                }
            }

            Rectangle textRect = new Rectangle(box.Right + 6, 0, Math.Max(1, Width - box.Right - 6), Height);
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                textRect,
                Checked ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal class RoundedPanel : Panel
    {
        private Color _fillColor;
        private Color _borderColor;
        private int _cornerRadius;

        public RoundedPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            _fillColor = Theme.Panel;
            _borderColor = Theme.BorderSoft;
            _cornerRadius = 12;
            BackColor = _fillColor;
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set
            {
                _fillColor = value;
                BackColor = value;
                Invalidate();
            }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set
            {
                _borderColor = value;
                Invalidate();
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                _cornerRadius = value;
                UpdateRegion();
                Invalidate();
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            using (GraphicsPath path = Theme.RoundedPath(new Rectangle(0, 0, Width, Height), _cornerRadius))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null)
                {
                    old.Dispose();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush brush = new SolidBrush(_fillColor))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }
            if (_borderColor != Color.Transparent)
            {
                Theme.DrawRoundedBorder(
                    e.Graphics,
                    new Rectangle(0, 0, Width - 1, Height - 1),
                    _cornerRadius,
                    _borderColor,
                    1f);
            }
        }
    }

    internal sealed class HeaderPanel : Panel
    {
        public HeaderPanel()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle rect = ClientRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            using (LinearGradientBrush brush = new LinearGradientBrush(
                rect,
                Color.FromArgb(18, 26, 38),
                Theme.Bg,
                LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, rect);
            }

            using (SolidBrush glow = new SolidBrush(Color.FromArgb(10, 76, 141, 255)))
            {
                e.Graphics.FillRectangle(glow, 0, 0, Math.Min(320, rect.Width), rect.Height);
            }
        }
    }

    internal sealed class LogoBox : Control
    {
        public LogoBox()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Size = new Size(46, 46);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedPath(rect, 12))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                rect,
                Color.FromArgb(86, 151, 255),
                Color.FromArgb(48, 101, 205),
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(brush, path);
            }

            using (Font font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                TextRenderer.DrawText(
                    g,
                    "\u20bd",
                    font,
                    new Rectangle(0, -2, Width, Height),
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            using (Pen pen = new Pen(Color.FromArgb(220, 90, 220, 150), 2f))
            {
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(10, Height - 10),
                    new PointF(18, Height - 15),
                    new PointF(25, Height - 12),
                    new PointF(36, Height - 20)
                });
            }
        }
    }
}
