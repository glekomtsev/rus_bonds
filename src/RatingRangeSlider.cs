using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal sealed class RatingRangeSlider : Control
    {
        private int _lowerIndex;
        private int _upperIndex;
        private int _dragging = -1;
        private int _activeThumb = 1;

        public event EventHandler RangeChanged;

        public RatingRangeSlider()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            BackColor = Theme.Panel;
            Cursor = Cursors.Hand;
            _lowerIndex = 0;
            _upperIndex = MaxIndex;
        }

        public int LowerIndex
        {
            get { return _lowerIndex; }
            set { SetThumb(0, value); }
        }

        public int UpperIndex
        {
            get { return _upperIndex; }
            set { SetThumb(1, value); }
        }

        public string LowerRating
        {
            get { return RatingScale.FilterLevels[_lowerIndex]; }
        }

        public string UpperRating
        {
            get { return RatingScale.FilterLevels[_upperIndex]; }
        }

        public int LowerRank
        {
            get { return RatingScale.Rank(LowerRating); }
        }

        public int UpperRank
        {
            get { return RatingScale.Rank(UpperRating); }
        }

        public string RangeText
        {
            get { return LowerRating + " \u2014 " + UpperRating; }
        }

        public void Reset()
        {
            _lowerIndex = 0;
            _upperIndex = MaxIndex;
            _activeThumb = 1;
            Invalidate();
            OnRangeChanged();
        }

        public bool Includes(int rank)
        {
            return rank >= LowerRank && rank <= UpperRank;
        }

        private int MaxIndex
        {
            get { return RatingScale.FilterLevels.Length - 1; }
        }

        private int TrackLeft
        {
            get { return 8; }
        }

        private int TrackRight
        {
            get { return Math.Max(TrackLeft + 1, Width - 8); }
        }

        private int XForIndex(int index)
        {
            int span = TrackRight - TrackLeft;
            if (MaxIndex == 0)
            {
                return TrackLeft;
            }
            return TrackLeft + span * index / MaxIndex;
        }

        private int IndexForX(int x)
        {
            int span = TrackRight - TrackLeft;
            if (span <= 0 || MaxIndex == 0)
            {
                return 0;
            }
            double ratio = (x - TrackLeft) / (double)span;
            int value = (int)Math.Round(ratio * MaxIndex);
            if (value < 0)
            {
                return 0;
            }
            if (value > MaxIndex)
            {
                return MaxIndex;
            }
            return value;
        }

        private void SetThumb(int thumb, int value)
        {
            if (value < 0)
            {
                value = 0;
            }
            if (value > MaxIndex)
            {
                value = MaxIndex;
            }

            if (thumb == 0)
            {
                if (value > _upperIndex)
                {
                    value = _upperIndex;
                }
                if (value == _lowerIndex)
                {
                    return;
                }
                _lowerIndex = value;
            }
            else
            {
                if (value < _lowerIndex)
                {
                    value = _lowerIndex;
                }
                if (value == _upperIndex)
                {
                    return;
                }
                _upperIndex = value;
            }

            _activeThumb = thumb;
            Invalidate();
            OnRangeChanged();
        }

        private void OnRangeChanged()
        {
            if (RangeChanged != null)
            {
                RangeChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            int lowerX = XForIndex(_lowerIndex);
            int upperX = XForIndex(_upperIndex);
            int toLower = Math.Abs(e.X - lowerX);
            int toUpper = Math.Abs(e.X - upperX);
            _activeThumb = toLower <= toUpper ? 0 : 1;
            _dragging = _activeThumb;
            Capture = true;
            SetThumb(_dragging, IndexForX(e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging >= 0)
            {
                SetThumb(_dragging, IndexForX(e.X));
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = -1;
            Capture = false;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            int delta = 0;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
            {
                delta = -1;
            }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
            {
                delta = 1;
            }
            else if (e.KeyCode == Keys.Home)
            {
                SetThumb(_activeThumb, 0);
                e.Handled = true;
                return;
            }
            else if (e.KeyCode == Keys.End)
            {
                SetThumb(_activeThumb, MaxIndex);
                e.Handled = true;
                return;
            }

            if (delta != 0)
            {
                int current = _activeThumb == 0 ? _lowerIndex : _upperIndex;
                SetThumb(_activeThumb, current + delta);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int y = Math.Max(8, Height - 10);
            int lowerX = XForIndex(_lowerIndex);
            int upperX = XForIndex(_upperIndex);

            using (Pen track = new Pen(Theme.Panel3, 4f))
            {
                track.StartCap = LineCap.Round;
                track.EndCap = LineCap.Round;
                g.DrawLine(track, TrackLeft, y, TrackRight, y);
            }

            if (upperX > lowerX)
            {
                using (Pen selected = new Pen(Theme.Accent, 4f))
                {
                    selected.StartCap = LineCap.Round;
                    selected.EndCap = LineCap.Round;
                    g.DrawLine(selected, lowerX, y, upperX, y);
                }
            }

            for (int i = 0; i <= MaxIndex; i++)
            {
                int x = XForIndex(i);
                bool major = IsMajor(RatingScale.FilterLevels[i]);
                bool inside = i >= _lowerIndex && i <= _upperIndex;
                using (Pen tick = new Pen(inside ? Theme.AccentHover : Theme.Muted2))
                {
                    g.DrawLine(tick, x, y + (major ? 4 : 6), x, y + 8);
                }
            }

            DrawThumb(g, lowerX, y, _activeThumb == 0 || _dragging == 0, false);
            DrawThumb(g, upperX, y, _activeThumb == 1 || _dragging == 1, true);
        }

        private static bool IsMajor(string rating)
        {
            return rating == "D" ||
                   rating == "CCC-" ||
                   rating == "B-" ||
                   rating == "BB-" ||
                   rating == "BBB-" ||
                   rating == "A-" ||
                   rating == "AA-" ||
                   rating == "AAA";
        }

        private void DrawThumb(Graphics g, int x, int y, bool active, bool upper)
        {
            Rectangle rect = new Rectangle(x - 5, y - 7, 10, 14);
            Color fill = upper ? (active ? Theme.AccentHover : Theme.Accent) : (active ? Theme.Panel3 : Theme.Panel2);
            Color border = upper ? Theme.AccentHover : Theme.Accent;

            using (GraphicsPath path = Theme.RoundedPath(rect, 4))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1.5f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            using (Pen grip = new Pen(upper ? Theme.Text : Theme.AccentHover, 1f))
            {
                g.DrawLine(grip, x - 2, y - 3, x + 2, y - 3);
                g.DrawLine(grip, x - 2, y, x + 2, y);
                g.DrawLine(grip, x - 2, y + 3, x + 2, y + 3);
            }
        }
    }
}
