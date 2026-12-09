using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal enum DarkScrollBarOrientation
    {
        Vertical,
        Horizontal
    }

    internal sealed class DarkScrollBar : Control
    {
        private DarkScrollBarOrientation _orientation;
        private int _totalSize;
        private int _pageSize = 1;
        private int _maxValue;
        private int _value;
        private bool _dragging;
        private bool _hover;
        private int _dragOffset;

        public event EventHandler ValueChanged;

        public DarkScrollBar()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Panel;
            Dock = DockStyle.Right;
            Width = 12;
            TabStop = false;
            Cursor = Cursors.Default;
            WheelStep = 0;
            _orientation = DarkScrollBarOrientation.Vertical;
        }

        public DarkScrollBarOrientation Orientation
        {
            get { return _orientation; }
            set
            {
                if (_orientation == value)
                {
                    return;
                }
                _orientation = value;
                if (_orientation == DarkScrollBarOrientation.Vertical)
                {
                    Dock = DockStyle.Right;
                    Width = 12;
                }
                else
                {
                    Dock = DockStyle.Bottom;
                    Height = 12;
                }
                Invalidate();
            }
        }

        public int Value
        {
            get { return _value; }
            set { SetValue(value, true); }
        }

        public int Maximum
        {
            get { return _maxValue; }
        }

        // Шаг колеса мыши. 0 = автоматически (1/3 страницы).
        public int WheelStep { get; set; }

        public void Configure(int totalSize, int pageSize, int value)
        {
            _totalSize = Math.Max(0, totalSize);
            _pageSize = Math.Max(1, pageSize);
            _maxValue = Math.Max(0, _totalSize - _pageSize);
            SetValue(value, false);
            Invalidate();
        }

        private void SetValue(int value, bool raiseEvent)
        {
            if (value < 0)
            {
                value = 0;
            }
            if (value > _maxValue)
            {
                value = _maxValue;
            }
            if (value == _value)
            {
                return;
            }

            _value = value;
            Invalidate();
            if (raiseEvent && ValueChanged != null)
            {
                ValueChanged(this, EventArgs.Empty);
            }
        }

        private bool IsVertical
        {
            get { return _orientation == DarkScrollBarOrientation.Vertical; }
        }

        private int PrimaryLength
        {
            get { return IsVertical ? Height : Width; }
        }

        private int TrackStart
        {
            get { return 2; }
        }

        private int TrackEnd
        {
            get { return Math.Max(TrackStart + 1, PrimaryLength - 2); }
        }

        private int ThumbLength
        {
            get
            {
                int span = TrackEnd - TrackStart;
                if (_totalSize <= 0 || _pageSize >= _totalSize)
                {
                    return span;
                }
                int length = span * _pageSize / _totalSize;
                if (length < 18)
                {
                    length = 18;
                }
                return Math.Min(span, length);
            }
        }

        private int ThumbStart
        {
            get
            {
                int available = TrackEnd - TrackStart - ThumbLength;
                if (available <= 0 || _maxValue <= 0)
                {
                    return TrackStart;
                }
                return TrackStart + available * _value / _maxValue;
            }
        }

        private Rectangle ThumbRectangle
        {
            get
            {
                return IsVertical
                    ? new Rectangle(2, ThumbStart, Width - 4, ThumbLength)
                    : new Rectangle(ThumbStart, 2, ThumbLength, Height - 4);
            }
        }

        private int PositionFromMouse(MouseEventArgs e)
        {
            return IsVertical ? e.Y : e.X;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            Rectangle thumb = ThumbRectangle;
            int thumbStart = IsVertical ? thumb.Top : thumb.Left;
            int thumbEnd = IsVertical ? thumb.Bottom : thumb.Right;
            int pos = PositionFromMouse(e);

            if (pos >= thumbStart && pos <= thumbEnd)
            {
                _dragging = true;
                _dragOffset = pos - thumbStart;
                Capture = true;
                Cursor = Cursors.Hand;
                return;
            }

            if (pos < thumbStart)
            {
                SetValue(_value - _pageSize, true);
            }
            else
            {
                SetValue(_value + _pageSize, true);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (!_dragging)
            {
                return;
            }

            int length = ThumbLength;
            int start = PositionFromMouse(e) - _dragOffset;
            if (start < TrackStart)
            {
                start = TrackStart;
            }
            int maxStart = TrackEnd - length;
            if (start > maxStart)
            {
                start = maxStart;
            }

            int available = maxStart - TrackStart;
            int newValue = available <= 0 || _maxValue <= 0
                ? 0
                : (start - TrackStart) * _maxValue / available;
            SetValue(newValue, true);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
            Cursor = _hover ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            if (!_dragging)
            {
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int steps = e.Delta / 120;
            if (steps != 0)
            {
                int step = WheelStep > 0 ? WheelStep : Math.Max(1, _pageSize / 3);
                SetValue(_value - steps * step, true);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            int delta = 0;
            Keys decrease = IsVertical ? Keys.Up : Keys.Left;
            Keys increase = IsVertical ? Keys.Down : Keys.Right;

            if (e.KeyCode == Keys.Home)
            {
                SetValue(0, true);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.End)
            {
                SetValue(_maxValue, true);
                e.Handled = true;
                return;
            }

            if (e.KeyCode == decrease)
            {
                delta = -1;
            }
            else if (e.KeyCode == increase)
            {
                delta = 1;
            }
            else if (e.KeyCode == Keys.PageUp)
            {
                delta = -_pageSize;
            }
            else if (e.KeyCode == Keys.PageDown)
            {
                delta = _pageSize;
            }

            if (delta != 0)
            {
                SetValue(_value + delta, true);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = IsVertical
                ? new Rectangle(3, TrackStart, Math.Max(1, Width - 6), TrackEnd - TrackStart)
                : new Rectangle(TrackStart, 3, TrackEnd - TrackStart, Math.Max(1, Height - 6));
            using (GraphicsPath path = Theme.RoundedPath(track, 4))
            using (SolidBrush brush = new SolidBrush(Theme.Panel2))
            using (Pen pen = new Pen(Theme.BorderSoft))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            Rectangle thumb = ThumbRectangle;
            bool active = _dragging || _hover;
            using (GraphicsPath path = Theme.RoundedPath(thumb, 4))
            using (SolidBrush brush = new SolidBrush(active ? Theme.Panel3 : Theme.Border))
            using (Pen pen = new Pen(active ? Theme.AccentHover : Theme.Muted2))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            using (Pen grip = new Pen(active ? Theme.AccentHover : Theme.Muted2))
            {
                if (IsVertical)
                {
                    int cy = thumb.Top + thumb.Height / 2;
                    g.DrawLine(grip, 4, cy - 2, Width - 4, cy - 2);
                    g.DrawLine(grip, 4, cy, Width - 4, cy);
                    g.DrawLine(grip, 4, cy + 2, Width - 4, cy + 2);
                }
                else
                {
                    int cx = thumb.Left + thumb.Width / 2;
                    g.DrawLine(grip, cx - 2, 4, cx - 2, Height - 4);
                    g.DrawLine(grip, cx, 4, cx, Height - 4);
                    g.DrawLine(grip, cx + 2, 4, cx + 2, Height - 4);
                }
            }
        }
    }
}
