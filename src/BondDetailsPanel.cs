using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal sealed class BondDetailsPanel : Panel
    {
        private readonly WheelViewport _viewport;
        private readonly FlowLayoutPanel _content;
        private readonly DarkScrollBar _scroll;
        private readonly WheelFilter _wheelFilter;
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private bool _updatingScroll;

        public event EventHandler CloseRequested;

        public BondDetailsPanel()
        {
            Dock = DockStyle.Right;
            Width = 380;
            BackColor = Theme.Panel;
            Visible = false;

            _viewport = new WheelViewport();
            _viewport.Dock = DockStyle.Fill;
            _viewport.BackColor = Theme.Panel;
            _viewport.Padding = new Padding(16, 12, 16, 16);
            _viewport.Margin = Padding.Empty;
            _viewport.Wheel += Viewport_Wheel;
            _viewport.Resize += delegate { UpdateScroll(); };

            _content = new FlowLayoutPanel();
            _content.FlowDirection = FlowDirection.TopDown;
            _content.WrapContents = false;
            _content.AutoSize = true;
            _content.AutoSizeMode = AutoSizeMode.GrowOnly;
            _content.BackColor = Theme.Panel;
            _content.Margin = Padding.Empty;
            _content.Width = 340;
            _content.Location = new Point(_viewport.Padding.Left, _viewport.Padding.Top);
            _content.SizeChanged += delegate { UpdateScroll(); };

            _scroll = new DarkScrollBar();
            _scroll.WheelStep = 64;
            _scroll.ValueChanged += Scroll_ValueChanged;

            Panel scrollHost = new Panel();
            scrollHost.Dock = DockStyle.Fill;
            scrollHost.BackColor = Theme.Panel;
            scrollHost.Margin = Padding.Empty;

            _viewport.Controls.Add(_content);
            scrollHost.Controls.Add(_viewport);
            scrollHost.Controls.Add(_scroll);

            _wheelFilter = new WheelFilter(this);
            Application.AddMessageFilter(_wheelFilter);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 62;
            header.BackColor = Theme.Panel2;
            header.Padding = new Padding(16, 8, 10, 8);

            ModernButton closeButton = new ModernButton();
            closeButton.Text = "\u00d7";
            closeButton.Kind = ModernButtonKind.Ghost;
            closeButton.Width = 30;
            closeButton.Height = 30;
            closeButton.Dock = DockStyle.Right;
            closeButton.Click += delegate
            {
                if (CloseRequested != null)
                {
                    CloseRequested(this, EventArgs.Empty);
                }
                else
                {
                    Close();
                }
            };

            _titleLabel = new Label();
            _titleLabel.Dock = DockStyle.Top;
            _titleLabel.Height = 26;
            _titleLabel.AutoSize = false;
            _titleLabel.Font = Theme.FontH1;
            _titleLabel.ForeColor = Theme.Text;
            _titleLabel.TextAlign = ContentAlignment.MiddleLeft;

            _subtitleLabel = new Label();
            _subtitleLabel.Dock = DockStyle.Fill;
            _subtitleLabel.AutoSize = false;
            _subtitleLabel.Font = Theme.FontSmall;
            _subtitleLabel.ForeColor = Theme.Muted;
            _subtitleLabel.TextAlign = ContentAlignment.TopLeft;

            header.Controls.Add(closeButton);
            header.Controls.Add(_titleLabel);
            header.Controls.Add(_subtitleLabel);

            Controls.Add(scrollHost);
            Controls.Add(header);
        }

        public void Close()
        {
            Visible = false;
        }

        public void ShowBond(Bond bond, BondEventArgs info)
        {
            if (bond == null || info == null)
            {
                Close();
                return;
            }

            _titleLabel.Text = Shorten(bond.ShortName, 44);
            string code = !string.IsNullOrEmpty(bond.Isin) ? bond.Isin : bond.SecId;
            _subtitleLabel.Text = code + " \u00b7 " + bond.BondTypeShort;

            _content.Controls.Clear();
            _scroll.Value = 0;

            if (info.TopRank > 0)
            {
                AddLabel(
                    "\u2605 \u0422\u041e\u041f \u2116" + info.TopRank + " \u0438\u0437 " + info.TopCount +
                    " \u00b7 " + info.SafetyLevel,
                    Theme.FontBodyBold,
                    Theme.Gold,
                    14);
            }
            else
            {
                AddLabel(
                    "\u0411\u0443\u043c\u0430\u0433\u0430 \u043d\u0435 \u0432\u043e\u0448\u043b\u0430 \u0432 \u0442\u0435\u043a\u0443\u0449\u0438\u0439 \u0442\u043e\u043f \u0438\u0437 " +
                    info.TopCount,
                    Theme.FontSmall,
                    Theme.Muted2,
                    14);
            }

            AddBlock("\u041f\u043e\u0447\u0435\u043c\u0443 \u044d\u0442\u0430 \u0431\u0443\u043c\u0430\u0433\u0430", BuildWhy(bond, info));
            AddBlock("\u0421\u043a\u043e\u043b\u044c\u043a\u043e \u043c\u043e\u0436\u043d\u043e \u0437\u0430\u0440\u0430\u0431\u043e\u0442\u0430\u0442\u044c", BuildCalculation(bond));
            AddBlock("\u0427\u0442\u043e \u043c\u043e\u0436\u0435\u0442 \u043f\u043e\u0439\u0442\u0438 \u043d\u0435 \u0442\u0430\u043a", BuildRisks(bond));
            AddLabel(
                "\u0420\u0430\u0441\u0447\u0451\u0442 \u043f\u0440\u0438\u0431\u043b\u0438\u0437\u0438\u0442\u0435\u043b\u044c\u043d\u044b\u0439: \u043d\u0435 \u0443\u0447\u0442\u0435\u043d\u044b \u043d\u0430\u043b\u043e\u0433\u0438, \u043a\u043e\u043c\u0438\u0441\u0441\u0438\u0438, \u0434\u043e\u0441\u0440\u043e\u0447\u043d\u044b\u0439 \u0432\u044b\u043a\u0443\u043f \u0438 \u0438\u043d\u0444\u043b\u044f\u0446\u0438\u044f. \u041d\u0435 \u044f\u0432\u043b\u044f\u0435\u0442\u0441\u044f \u0438\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u043e\u043d\u043d\u043e\u0439 \u0440\u0435\u043a\u043e\u043c\u0435\u043d\u0434\u0430\u0446\u0438\u0435\u0439.",
                Theme.FontSmall,
                Theme.Muted2,
                4);

            _content.PerformLayout();
            UpdateScroll();
            Visible = true;
        }

        private void UpdateScroll()
        {
            if (_updatingScroll || _viewport == null || _content == null || _scroll == null)
            {
                return;
            }

            _updatingScroll = true;
            try
            {
                int width = Math.Max(80, _viewport.ClientSize.Width - _viewport.Padding.Left - _viewport.Padding.Right);
                if (_content.Width != width)
                {
                    _content.Width = width;
                }

                int contentHeight = _content.Height + _viewport.Padding.Bottom;
                int viewHeight = Math.Max(1, _viewport.ClientSize.Height);
                _scroll.Configure(contentHeight, viewHeight, _scroll.Value);
                _scroll.Visible = contentHeight > viewHeight;
                ApplyOffset();
            }
            finally
            {
                _updatingScroll = false;
            }
        }

        private void ApplyOffset()
        {
            if (_content == null || _viewport == null || _scroll == null)
            {
                return;
            }
            _content.Location = new Point(_viewport.Padding.Left, _viewport.Padding.Top - _scroll.Value);
        }

        private void Scroll_ValueChanged(object sender, EventArgs e)
        {
            if (_updatingScroll)
            {
                return;
            }
            ApplyOffset();
        }

        private void Viewport_Wheel(object sender, MouseEventArgs e)
        {
            int steps = e.Delta / 120;
            if (steps != 0)
            {
                _scroll.Value = _scroll.Value - steps * _scroll.WheelStep;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _wheelFilter != null)
            {
                Application.RemoveMessageFilter(_wheelFilter);
            }
            base.Dispose(disposing);
        }

        private sealed class WheelViewport : Panel
        {
            public event MouseEventHandler Wheel;

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                if (Wheel != null)
                {
                    Wheel(this, e);
                }
            }
        }

        private sealed class WheelFilter : IMessageFilter
        {
            private readonly BondDetailsPanel _owner;

            public WheelFilter(BondDetailsPanel owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != 0x020A || !_owner.Visible || _owner._scroll == null || !_owner._scroll.Visible)
                {
                    return false;
                }

                Point local = _owner.PointToClient(Control.MousePosition);
                if (!_owner.ClientRectangle.Contains(local))
                {
                    return false;
                }

                int raw = unchecked((int)m.WParam.ToInt64());
                int delta = (short)((raw >> 16) & 0xffff);
                int steps = delta / 120;
                if (steps == 0)
                {
                    return false;
                }

                _owner._scroll.Value = _owner._scroll.Value - steps * _owner._scroll.WheelStep;
                return true;
            }
        }

        private string BuildWhy(Bond bond, BondEventArgs info)
        {
            StringBuilder text = new StringBuilder();

            string rating;
            if (bond.Section == BondSection.Ofz)
            {
                rating = "\u041e\u0424\u0417 \u2014 \u043a\u0440\u0435\u0434\u0438\u0442 \u0433\u043e\u0441\u0443\u0434\u0430\u0440\u0441\u0442\u0432\u0430";
            }
            else if (string.IsNullOrEmpty(bond.Rating))
            {
                rating = "\u0431\u0435\u0437 \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u0430";
            }
            else if (bond.RatingIsEstimated)
            {
                rating = "\u0440\u0430\u0441\u0447\u0451\u0442\u043d\u0430\u044f \u043e\u0446\u0435\u043d\u043a\u0430 \u2248" + bond.Rating;
            }
            else
            {
                rating = "\u043e\u0444\u0438\u0446\u0438\u0430\u043b\u044c\u043d\u044b\u0439 \u0440\u0435\u0439\u0442\u0438\u043d\u0433 \u044d\u043c\u0438\u0442\u0435\u043d\u0442\u0430 " + bond.Rating;
            }
            text.Append("\u041a\u0440\u0435\u0434\u0438\u0442\u043d\u043e\u0435 \u043a\u0430\u0447\u0435\u0441\u0442\u0432\u043e: ").Append(rating);
            if (bond.ZSpread > 0)
            {
                text.Append(", Z-\u0441\u043f\u0440\u0435\u0434 ").Append(Num(bond.ZSpread)).Append(" \u043f.\u043f");
            }
            text.AppendLine(".");

            text.Append("\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c \u0441\u0435\u0439\u0447\u0430\u0441: ").Append(Pct(bond.Yield));
            if (info.MedianYield > 0)
            {
                double diff = bond.Yield - info.MedianYield;
                text.Append(" (");

                text.Append(diff >= 0 ? "\u0432\u044b\u0448\u0435" : "\u043d\u0438\u0436\u0435");
                text.Append(" \u043c\u0435\u0434\u0438\u0430\u043d\u044b \u043f\u043e \u0432\u0430\u0448\u0435\u043c\u0443 \u0444\u0438\u043b\u044c\u0442\u0440\u0443 \u043d\u0430 ");
                text.Append(Num(Math.Abs(diff))).Append(" \u043f.\u043f.)");
            }
            text.AppendLine(".");

            if (bond.TotalReturnAnnual > 0)
            {
                text.Append("\u0414\u043e\u0445\u043e\u0434 \u0437\u0430 \u0432\u0435\u0441\u044c \u0441\u0440\u043e\u043a: ").Append(Pct(bond.TotalReturnAnnual)).Append(" \u0433\u043e\u0434\u043e\u0432\u044b\u0445");
                if (info.MedianReturn > 0)
                {
                    double diff = bond.TotalReturnAnnual - info.MedianReturn;
                    text.Append(" (").Append(diff >= 0 ? "\u0432\u044b\u0448\u0435" : "\u043d\u0438\u0436\u0435");
                    text.Append(" \u043c\u0435\u0434\u0438\u0430\u043d\u044b \u043d\u0430 ").Append(Num(Math.Abs(diff))).Append(" \u043f.\u043f.)");
                }
                text.AppendLine(".");
            }

            if (!string.IsNullOrEmpty(bond.TopReason))
            {
                text.Append("\u041e\u0442\u0431\u043e\u0440 \u0442\u0430\u043a\u0436\u0435 \u0443\u0447\u0438\u0442\u044b\u0432\u0430\u043b: ").Append(bond.TopReason).AppendLine(".");
            }
            text.Append("\u041e\u0446\u0435\u043d\u043a\u0430 \u0432 \u0431\u0430\u043b\u043b\u0430\u0445: ").Append(Num(bond.Score)).Append("/100.");

            return text.ToString();
        }

        private string BuildCalculation(Bond bond)
        {
            if (bond.TotalReturnAnnual <= 0 || bond.MaturityYears <= 0 || !bond.MatDate.HasValue)
            {
                return "\u041d\u0435\u0442 \u043a\u043e\u0440\u0440\u0435\u043a\u0442\u043d\u043e\u0439 \u0446\u0435\u043d\u044b \u0438\u043b\u0438 \u0434\u0430\u0442\u044b \u043f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u044f. "
                       + "\u041e\u0440\u0438\u0435\u043d\u0442\u0438\u0440 \u2014 \u0442\u0435\u043a\u0443\u0449\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c "
                       + Pct(bond.Yield) + " \u0433\u043e\u0434\u043e\u0432\u044b\u0445.";
            }

            string currency = string.Equals(bond.Currency, "RUB", StringComparison.OrdinalIgnoreCase)
                ? "\u20bd"
                : bond.Currency;
            double clean = bond.Price / 100.0 * bond.FaceValue;
            double accrued = Math.Max(0.0, bond.AccruedInt);
            double cost = clean + accrued;
            int period = bond.CouponPeriod > 10 ? bond.CouponPeriod : 365;
            double coupon = bond.CouponValue;
            if (coupon <= 0 && bond.CouponPercent > 0)
            {
                coupon = bond.CouponPercent / 100.0 * bond.FaceValue * period / 365.25;
            }
            double couponsTotal = coupon * bond.CouponsLeft;
            double received = couponsTotal + bond.FaceValue;
            double profit = received - cost;

            StringBuilder text = new StringBuilder();
            text.Append("\u041f\u043e\u043a\u0443\u043f\u043a\u0430 \u043e\u0434\u043d\u043e\u0439 \u0431\u0443\u043c\u0430\u0433\u0438 \u043d\u043e\u043c\u0438\u043d\u0430\u043b\u043e\u043c ")
                .Append(Money(bond.FaceValue, currency)).Append(": \u0446\u0435\u043d\u0430 ")
                .Append(Num(bond.Price)).Append("% = ").Append(Money(clean, currency))
                .Append(" + \u041d\u041a\u0414 ").Append(Money(accrued, currency))
                .Append(" = ").Append(Money(cost, currency)).AppendLine(".");

            text.Append("\u0414\u043e \u043f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u044f ")
                .Append(Num(bond.MaturityYears)).Append(" \u0433. (")
                .Append(bond.MatDate.Value.ToString("dd.MM.yyyy", Theme.Ru)).Append("). \u041a\u0443\u043f\u043e\u043d ")
                .Append(Pct(bond.CouponPercent)).Append(" \u0433\u043e\u0434\u043e\u0432\u044b\u0445, \u0432\u044b\u043f\u043b\u0430\u0442\u044b \u043a\u0430\u0436\u0434\u044b\u0435 ")
                .Append(period).Append(" \u0434\u043d\u0435\u0439.");
            if (coupon > 0)
            {
                text.Append(" \u041e\u0441\u0442\u0430\u043b\u043e\u0441\u044c ").Append(bond.CouponsLeft)
                    .Append(" \u0432\u044b\u043f\u043b\u0430\u0442 \u043f\u043e ").Append(Money(coupon, currency))
                    .Append(" = ").Append(Money(couponsTotal, currency)).Append(".");
            }
            else
            {
                text.Append(" \u041a\u0443\u043f\u043e\u043d\u043e\u0432 \u043d\u0435\u0442.");
            }
            text.AppendLine();

            text.Append("\u0412 \u043f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u0438 \u0432\u0435\u0440\u043d\u0443\u0442 ")
                .Append(Money(bond.FaceValue, currency)).Append(". \u0412\u0441\u0435\u0433\u043e \u043f\u043e\u043b\u0443\u0447\u0435\u043d\u043e ")
                .Append(Money(received, currency)).Append(", \u043f\u0440\u0438\u0431\u044b\u043b\u044c ")
                .Append(Money(profit, currency)).Append(", \u0442\u043e \u0435\u0441\u0442\u044c ")
                .Append(Pct(bond.TotalReturnPercent)).Append(" \u0437\u0430 \u0432\u0435\u0441\u044c \u0441\u0440\u043e\u043a ")
                .Append("\u2248 ").Append(Pct(bond.TotalReturnAnnual)).Append(" \u0433\u043e\u0434\u043e\u0432\u044b\u0445.");

            if (cost > 0)
            {
                text.AppendLine();
                text.Append("\u041d\u0430 1 \u043c\u043b\u043d \u20bd \u044d\u0442\u043e \u043e\u043a\u043e\u043b\u043e ")
                    .Append(Money(profit / cost * 1000000.0, currency))
                    .Append(" \u043f\u0440\u0438\u0431\u044b\u043b\u0438 \u0437\u0430 \u0441\u0440\u043e\u043a.");
            }

            return text.ToString();
        }

        private static string BuildRisks(Bond bond)
        {
            StringBuilder text = new StringBuilder();

            if (bond.Section == BondSection.Ofz)
            {
                text.Append("\u0413\u043e\u0441\u0443\u0434\u0430\u0440\u0441\u0442\u0432\u0435\u043d\u043d\u0430\u044f \u0431\u0443\u043c\u0430\u0433\u0430: \u043e\u0441\u043d\u043e\u0432\u043d\u043e\u0439 \u0440\u0438\u0441\u043a \u2014 \u0438\u0437\u043c\u0435\u043d\u0435\u043d\u0438\u0435 \u0441\u0442\u0430\u0432\u043e\u043a \u0438 \u0434\u043b\u0438\u0442\u0435\u043b\u044c\u043d\u044b\u0439 \u0441\u0440\u043e\u043a, \u0430 \u043d\u0435 \u0434\u0435\u0444\u043e\u043b\u0442 \u044d\u043c\u0438\u0442\u0435\u043d\u0442\u0430.");
            }
            else if (bond.RatingIsEstimated)
            {
                text.Append("\u0420\u0435\u0439\u0442\u0438\u043d\u0433 \u0440\u0430\u0441\u0447\u0451\u0442\u043d\u044b\u0439, \u0430 \u043d\u0435 \u0430\u0433\u0435\u043d\u0442\u0441\u043a\u0438\u0439: \u043e\u043d \u043e\u0446\u0435\u043d\u0438\u0432\u0430\u0435\u0442 \u0440\u0438\u0441\u043a \u043a\u0440\u0435\u0434\u0438\u0442\u0430 \u043e\u043f\u043e\u0441\u0440\u0435\u0434\u043e\u0432\u0430\u043d\u043d\u043e.");
            }
            else if (bond.RatingRank > 0 && bond.RatingRank < 11)
            {
                text.Append("\u0420\u0435\u0439\u0442\u0438\u043d\u0433 \u043d\u0438\u0436\u0435 \u0438\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u043e\u043d\u043d\u043e\u0433\u043e \u0443\u0440\u043e\u0432\u043d\u044f \u2014 \u0440\u0438\u0441\u043a \u043d\u0435\u0432\u044b\u043f\u043b\u0430\u0442\u044b \u0432\u044b\u0448\u0435.");
            }
            else if (string.IsNullOrEmpty(bond.Rating))
            {
                text.Append("\u041e\u0444\u0438\u0446\u0438\u0430\u043b\u044c\u043d\u043e\u0433\u043e \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u0430 \u043d\u0435\u0442, \u043e\u0446\u0435\u043d\u043a\u0430 \u043d\u0435\u043d\u0430\u0434\u0435\u0436\u043d\u0430.");
            }

            if (bond.Yield > 25 || bond.TotalReturnAnnual > 25)
            {
                if (text.Length > 0)
                {
                    text.AppendLine();
                }
                text.Append("\u041e\u0447\u0435\u043d\u044c \u0432\u044b\u0441\u043e\u043a\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c \u2014 \u043e\u0431\u044b\u0447\u043d\u043e \u044d\u0442\u043e \u043f\u043b\u0430\u0442\u0430 \u0437\u0430 \u043f\u043e\u0432\u044b\u0448\u0435\u043d\u043d\u044b\u0439 \u043a\u0440\u0435\u0434\u0438\u0442\u043d\u044b\u0439 \u0440\u0438\u0441\u043a.");
            }
            if (bond.Trades < 5)
            {
                if (text.Length > 0)
                {
                    text.AppendLine();
                }
                text.Append("\u041c\u0430\u043b\u043e \u0441\u0434\u0435\u043b\u043e\u043a: \u0431\u0443\u043c\u0430\u0433\u0443 \u043c\u043e\u0436\u0435\u0442 \u0431\u044b\u0442\u044c \u0441\u043b\u043e\u0436\u043d\u043e \u043f\u0440\u043e\u0434\u0430\u0442\u044c \u0434\u043e \u0441\u0440\u043e\u043a\u0430.");
            }
            if (bond.MaturityYears > 10)
            {
                if (text.Length > 0)
                {
                    text.AppendLine();
                }
                text.Append("\u0414\u043e\u043b\u0433\u0438\u0439 \u0441\u0440\u043e\u043a: \u0437\u0430 \u044d\u0442\u043e \u0432\u0440\u0435\u043c\u044f \u0443\u0441\u043b\u043e\u0432\u0438\u044f \u0438 \u0440\u0435\u0439\u0442\u0438\u043d\u0433 \u043c\u043e\u0433\u0443\u0442 \u0438\u0437\u043c\u0435\u043d\u0438\u0442\u044c\u0441\u044f.");
            }
            if (text.Length == 0)
            {
                text.Append("\u0421\u0443\u0449\u0435\u0441\u0442\u0432\u0435\u043d\u043d\u044b\u0445 \u043f\u0440\u0435\u0434\u0443\u043f\u0440\u0435\u0436\u0434\u0435\u043d\u0438\u0439 \u043d\u0435\u0442, \u043d\u043e \u0440\u0435\u0439\u0442\u0438\u043d\u0433 \u044d\u043c\u0438\u0442\u0435\u043d\u0442\u0430 \u043c\u043e\u0436\u0435\u0442 \u0431\u044b\u0442\u044c \u043f\u0435\u0440\u0435\u0441\u043c\u043e\u0442\u0440\u0435\u043d.");
            }

            return text.ToString();
        }

        private void AddBlock(string caption, string text)
        {
            AddLabel(caption, Theme.FontSmallBold, Theme.Accent, 4);
            AddLabel(text, Theme.FontBody, Theme.Text, 12);
        }

        private void AddLabel(string text, Font font, Color color, int spaceAfter)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.AutoSize = false;
            label.Width = Math.Max(80, _content.ClientSize.Width - _content.Padding.Left - _content.Padding.Right - 4);
            int height = TextRenderer.MeasureText(
                text,
                font,
                new Size(label.Width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            label.Height = height + 3;
            label.Margin = new Padding(0, 0, 0, spaceAfter);
            _content.Controls.Add(label);
        }

        private static string Pct(double value)
        {
            return BondAnalyzer.Pct(value);
        }

        private static string Num(double value)
        {
            return value.ToString("N2", Theme.Ru);
        }

        private static string Money(double value, string currency)
        {
            return value.ToString("N2", Theme.Ru) + " " + currency;
        }

        private static string Shorten(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            if (text.Length <= max)
            {
                return text;
            }
            return text.Substring(0, max - 1) + "\u2026";
        }
    }
}
