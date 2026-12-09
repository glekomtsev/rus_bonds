using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal sealed class CouponChart : Control
    {
        private double[] _values;
        private double _average;

        public CouponChart()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Theme.Panel;
            Font = Theme.FontSmall;
            _values = new double[12];
            _average = 0;
        }

        public void SetData(double[] values, double average)
        {
            _values = new double[12];
            if (values != null)
            {
                for (int i = 0; i < _values.Length && i < values.Length; i++)
                {
                    _values[i] = values[i];
                }
            }
            _average = average;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush background = new SolidBrush(Theme.Panel))
            {
                g.FillRectangle(background, ClientRectangle);
            }

            int width = ClientSize.Width;
            int height = ClientSize.Height;
            if (width < 80 || height < 60)
            {
                return;
            }

            double maxValue = 0;
            bool any = false;
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] > maxValue)
                {
                    maxValue = _values[i];
                }
                if (_values[i] > 0.0001)
                {
                    any = true;
                }
            }

            if (!any)
            {
                TextRenderer.DrawText(
                    g,
                    "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445 \u0434\u043b\u044f \u0440\u0430\u0441\u0447\u0451\u0442\u0430",
                    Theme.FontSmall,
                    ClientRectangle,
                    Theme.Muted2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            // Запас по высоте, чтобы подпись суммы помещалась над столбцом.
            // На маленьком окне график ниже, поэтому запас увеличиваем.
            bool compact = height < 80;
            double headroom = compact ? 1.8 : 1.35;
            double scaleMax = Math.Max(maxValue * headroom, Math.Max(_average * headroom, 1.0));
            int left = 8;
            int right = 8;
            int top = compact ? 16 : 20;
            int bottom = compact ? 26 : 30;
            int plotWidth = Math.Max(1, width - left - right);
            int plotHeight = Math.Max(1, height - top - bottom);

            using (Pen grid = new Pen(Theme.BorderSoft, 1f))
            {
                for (int line = 0; line <= 2; line++)
                {
                    int y = top + plotHeight - (plotHeight * line) / 2;
                    g.DrawLine(grid, left, y, left + plotWidth, y);
                }
            }

            double gap = 8.0;
            double barWidth = (plotWidth - gap * 11.0) / 12.0;
            if (barWidth < 10)
            {
                gap = 2.0;
                barWidth = (plotWidth - gap * 11.0) / 12.0;
            }
            if (barWidth < 2)
            {
                barWidth = 2;
            }

            int todayMonth = DateTime.Today.Month;
            double minValue = double.MaxValue;
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] > 0.0001 && _values[i] < minValue)
                {
                    minValue = _values[i];
                }
            }

            for (int i = 0; i < 12; i++)
            {
                double value = _values[i];
                double x = left + i * (barWidth + gap);
                double barHeight = value <= 0 ? 0 : (value / scaleMax) * plotHeight;
                if (value > 0 && barHeight < 2)
                {
                    barHeight = 2;
                }

                Color color = Theme.Accent;
                if (value <= 0.0001)
                {
                    color = Theme.Red;
                }
                else if (value >= maxValue - 0.0001)
                {
                    color = Theme.Gold;
                }
                else if (value <= minValue + 0.0001)
                {
                    color = Theme.Orange;
                }

                if (value <= 0.0001)
                {
                    using (Pen pen = new Pen(Theme.Red, 2f))
                    {
                        int y = top + plotHeight - 2;
                        g.DrawLine(pen, (float)x, y, (float)(x + barWidth), y);
                    }
                }
                else
                {
                    Rectangle bar = new Rectangle(
                        (int)Math.Round(x),
                        (int)Math.Round(top + plotHeight - barHeight),
                        Math.Max(1, (int)Math.Round(barWidth)),
                        Math.Max(1, (int)Math.Round(barHeight)));
                    Theme.FillRounded(g, bar, Math.Min(4, bar.Width / 2), color);
                }

                string valueText = value > 0.0001 ? FormatCompact(value) : "\u2014";
                // Подпись ставим над столбцом с зазором. Высота 24 px нужна
                // для масштаба 144 DPI: шрифт 8.25 pt занимает ~23 px.
                int barTop = (int)Math.Round(top + plotHeight - barHeight);
                Rectangle valueRect = new Rectangle(
                    (int)Math.Round(x) - 6,
                    Math.Max(0, barTop - 26),
                    Math.Max(1, (int)Math.Round(barWidth) + 12),
                    24);
                TextRenderer.DrawText(
                    g,
                    valueText,
                    Theme.FontSmall,
                    valueRect,
                    value > 0.0001 ? Theme.Text : Theme.Muted2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                Rectangle monthRect = new Rectangle(
                    (int)Math.Round(x),
                    top + plotHeight + 2,
                    Math.Max(1, (int)Math.Round(barWidth)),
                    24);
                bool current = (i + 1) == todayMonth;
                TextRenderer.DrawText(
                    g,
                    CouponPlanner.MonthNameTitle(i + 1),
                    current ? Theme.FontSmallBold : Theme.FontSmall,
                    monthRect,
                    current ? Theme.Accent : Theme.Muted2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            if (_average > 0.0001)
            {
                int y = top + plotHeight - (int)Math.Round((_average / scaleMax) * plotHeight);
                using (Pen averagePen = new Pen(Color.FromArgb(140, Theme.Accent), 1f))
                {
                    averagePen.DashStyle = DashStyle.Dash;
                    g.DrawLine(averagePen, left, y, left + plotWidth, y);
                }
            }
        }

        private static string FormatCompact(double value)
        {
            // До 100 000 ₽ показываем точную сумму, чтобы разница между
            // месяцами была видна без округления до «тыс.»
            if (value >= 1000000.0)
            {
                return (value / 1000000.0).ToString("N2", Theme.Ru) + " \u043c\u043b\u043d";
            }
            if (value >= 100000.0)
            {
                return (value / 1000.0).ToString("N0", Theme.Ru) + " \u0442\u044b\u0441";
            }
            return value.ToString("N0", Theme.Ru);
        }
    }

    internal sealed class CouponPlannerPanel : UserControl
    {
        private readonly List<Bond> _bonds;
        private CouponPlan _plan;
        private readonly Timer _timer;
        private TableLayoutPanel _root;

        private readonly RoundedPanel _headerCard;
        private readonly Panel _inputPanel;
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly CueTextBox _budgetBox;
        private readonly ModernButton _calculateButton;

        private readonly Label _spentValue;
        private readonly Label _leftValue;
        private readonly Label _annualValue;
        private readonly Label _averageValue;
        private readonly Label _rangeValue;

        private readonly RoundedPanel _chartCard;
        private readonly CouponChart _chart;
        private readonly Label _coverageLabel;

        private readonly RoundedPanel _tableCard;
        private readonly DataGridView _grid;
        private readonly Label _emptyLabel;
        private readonly Label _footerLabel;
        private readonly ModernButton _exportButton;

        private readonly List<GridRowInfo> _rowInfos;

        private readonly DarkScrollBar _verticalScroll;
        private readonly DarkScrollBar _horizontalScroll;
        private bool _updatingScroll;

        private sealed class GridRowInfo
        {
            public CouponPlanItem Item;
            public CouponAlternative Alternative;
            public Bond Bond;
        }

        public event EventHandler<BondEventArgs> OpenBondRequested;
        public event EventHandler PlanChanged;

        public CouponPlannerPanel()
        {
            _bonds = new List<Bond>();
            _plan = null;
            _rowInfos = new List<GridRowInfo>();

            DoubleBuffered = true;
            BackColor = Theme.Bg;
            Padding = new Padding(16, 6, 16, 8);
            AutoScaleMode = AutoScaleMode.None;

            _timer = new Timer();
            _timer.Interval = 300;
            _timer.Tick += Timer_Tick;

            _headerCard = new RoundedPanel();
            _inputPanel = new Panel();
            _titleLabel = new Label();
            _subtitleLabel = new Label();
            _budgetBox = new CueTextBox();
            _calculateButton = new ModernButton();

            _spentValue = new Label();
            _leftValue = new Label();
            _annualValue = new Label();
            _averageValue = new Label();
            _rangeValue = new Label();

            _chartCard = new RoundedPanel();
            _chart = new CouponChart();
            _coverageLabel = new Label();

            _tableCard = new RoundedPanel();
            _grid = new DataGridView();
            _emptyLabel = new Label();
            _footerLabel = new Label();
            _exportButton = new ModernButton();

            _verticalScroll = new DarkScrollBar();
            _horizontalScroll = new DarkScrollBar();
            _horizontalScroll.Orientation = DarkScrollBarOrientation.Horizontal;
            _horizontalScroll.Dock = DockStyle.None;
            _horizontalScroll.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            _horizontalScroll.WheelStep = 60;

            BuildUi();
            _grid.Scroll += delegate { UpdateVerticalScrollBar(); UpdateHorizontalScrollBar(); };
            _grid.Resize += delegate { UpdateVerticalScrollBar(); UpdateHorizontalScrollBar(); };
            _verticalScroll.ValueChanged += VerticalScroll_ValueChanged;
            _horizontalScroll.ValueChanged += HorizontalScroll_ValueChanged;
            _verticalScroll.VisibleChanged += delegate { LayoutHorizontalScroll(); };
            UpdateEmptyState("\u0414\u0430\u043d\u043d\u044b\u0435 \u041e\u0424\u0417 \u0437\u0430\u0433\u0440\u0443\u0436\u0430\u044e\u0442\u0441\u044f...");
        }

        public int SelectedCount
        {
            get { return _plan == null ? 0 : _plan.Items.Count; }
        }

        public void SetBonds(List<Bond> bonds)
        {
            _bonds.Clear();
            if (bonds != null)
            {
                _bonds.AddRange(bonds);
            }
            Recalculate();
        }

        public void EnsureCalculated()
        {
            if (_plan == null)
            {
                Recalculate();
            }
        }

        public void FocusBudget()
        {
            _budgetBox.Focus();
            _budgetBox.SelectAll();
        }

        /// <summary>
        /// На обычном окне оставляем достаточно места между блоками, чтобы
        /// заголовки и суммы не обрезались. На маленьком окне блоки слегка
        /// уплотняются, но таблица всё равно остаётся видимой.
        /// </summary>
        private void ApplyLayoutMetrics()
        {
            if (_root == null || _root.RowStyles.Count < 4)
            {
                return;
            }

            bool compact = _root.ClientSize.Height < 700;
            float headerHeight = compact ? 78f : 100f;
            float summaryHeight = compact ? 86f : 92f;
            float chartHeight = compact ? 104f : 136f;
            int gap = compact ? 5 : 10;

            _root.RowStyles[0].Height = headerHeight;
            _root.RowStyles[1].Height = summaryHeight;
            _root.RowStyles[2].Height = chartHeight;
            _root.Padding = compact
                ? new Padding(16, 6, 16, 8)
                : new Padding(18, 10, 18, 12);

            _headerCard.Margin = new Padding(0, 0, 0, gap);
            _chartCard.Margin = new Padding(0, 0, 0, gap);
            Control summary = _root.GetControlFromPosition(0, 1);
            if (summary != null)
            {
                summary.Margin = new Padding(0, 0, 0, gap);
            }
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Bg;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.Margin = Padding.Empty;
            root.Padding = Padding.Empty;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 136f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            BuildHeader(root);
            BuildSummary(root);
            BuildChart(root);
            BuildTable(root);

            Controls.Add(root);
            _root = root;
            ApplyLayoutMetrics();
            _root.Resize += delegate { ApplyLayoutMetrics(); };

            _budgetBox.TextChanged += delegate
            {
                _timer.Stop();
                _timer.Start();
            };
            _budgetBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    _timer.Stop();
                    Recalculate();
                }
            };
            _calculateButton.Click += delegate
            {
                _timer.Stop();
                Recalculate();
            };
            _exportButton.Click += delegate { ExportCsv(); };
        }

        private void BuildHeader(TableLayoutPanel root)
        {
            _headerCard.Dock = DockStyle.Fill;
            _headerCard.Margin = new Padding(0, 0, 0, 6);
            _headerCard.FillColor = Theme.Panel;
            _headerCard.BorderColor = Theme.BorderSoft;
            _headerCard.CornerRadius = 10;
            _headerCard.Padding = new Padding(14, 12, 14, 10);

            _titleLabel.Text = "\u0415\u0436\u0435\u043c\u0435\u0441\u044f\u0447\u043d\u044b\u0439 \u043a\u0443\u043f\u043e\u043d\u043d\u044b\u0439 \u043f\u043e\u0440\u0442\u0444\u0435\u043b\u044c";
            _titleLabel.ForeColor = Theme.Text;
            _titleLabel.Font = Theme.FontH1;
            _titleLabel.BackColor = Color.Transparent;
            _titleLabel.AutoSize = false;
            _titleLabel.TextAlign = ContentAlignment.MiddleLeft;

            _subtitleLabel.Text = "6 \u041e\u0424\u0417 \u00b7 \u0432\u044b\u043f\u043b\u0430\u0442\u044b \u0432 \u043a\u0430\u0436\u0434\u043e\u043c \u043c\u0435\u0441\u044f\u0446\u0435 \u00b7 \u043c\u0430\u043a\u0441\u0438\u043c\u0430\u043b\u044c\u043d\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c";
            _subtitleLabel.ForeColor = Theme.Muted;
            _subtitleLabel.Font = Theme.FontSmall;
            _subtitleLabel.BackColor = Color.Transparent;
            _subtitleLabel.AutoSize = false;
            _subtitleLabel.TextAlign = ContentAlignment.MiddleLeft;

            _inputPanel.BackColor = Color.Transparent;

            Label inputCaption = new Label();
            inputCaption.Text = "\u0421\u0443\u043c\u043c\u0430 \u0438\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u0439, \u20bd";
            inputCaption.ForeColor = Theme.Muted;
            inputCaption.Font = Theme.FontSmall;
            inputCaption.BackColor = Color.Transparent;
            inputCaption.AutoSize = false;
            inputCaption.Location = new Point(0, 0);
            inputCaption.Size = new Size(210, 24);
            inputCaption.TextAlign = ContentAlignment.MiddleLeft;

            _budgetBox.Cue = "\u043d\u0430\u043f\u0440\u0438\u043c\u0435\u0440, 500 000";
            _budgetBox.Text = "500 000";
            _budgetBox.Location = new Point(0, 26);
            _budgetBox.Size = new Size(210, 30);

            _calculateButton.Text = "\u0420\u0430\u0441\u0441\u0447\u0438\u0442\u0430\u0442\u044c";
            _calculateButton.Kind = ModernButtonKind.Primary;
            _calculateButton.Location = new Point(220, 24);
            _calculateButton.Size = new Size(140, 32);

            _inputPanel.Controls.Add(inputCaption);
            _inputPanel.Controls.Add(_budgetBox);
            _inputPanel.Controls.Add(_calculateButton);

            _headerCard.Controls.Add(_titleLabel);
            _headerCard.Controls.Add(_subtitleLabel);
            _headerCard.Controls.Add(_inputPanel);
            _titleLabel.BringToFront();
            _subtitleLabel.BringToFront();

            _headerCard.Resize += delegate { LayoutHeader(); };

            root.Controls.Add(_headerCard, 0, 0);
            LayoutHeader();
        }

        private void LayoutHeader()
        {
            int width = _headerCard.ClientSize.Width;
            int height = _headerCard.ClientSize.Height;
            bool compact = height < 85;
            int inputWidth = 370;

            _inputPanel.Size = new Size(inputWidth, compact ? 58 : 64);
            _inputPanel.Location = new Point(Math.Max(320, width - inputWidth - 14), 12);
            int titleWidth = Math.Max(220, width - inputWidth - 48);
            _titleLabel.Location = new Point(14, 8);
            _titleLabel.Size = new Size(titleWidth, 40);
            _subtitleLabel.Location = new Point(14, compact ? 46 : 50);
            _subtitleLabel.Size = new Size(titleWidth, 24);
        }

        private void BuildSummary(TableLayoutPanel root)
        {
            TableLayoutPanel summary = new TableLayoutPanel();
            summary.Dock = DockStyle.Fill;
            summary.BackColor = Theme.Bg;
            summary.Margin = new Padding(0, 0, 0, 6);
            summary.ColumnCount = 5;
            summary.RowCount = 1;
            summary.Padding = Padding.Empty;
            for (int i = 0; i < 5; i++)
            {
                summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            }
            summary.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _spentValue.Text = "\u2014";
            _leftValue.Text = "\u2014";
            _annualValue.Text = "\u2014";
            _averageValue.Text = "\u2014";
            _rangeValue.Text = "\u2014";

            AddMetricCard(summary, 0, "\u0412\u043b\u043e\u0436\u0435\u043d\u043e", _spentValue, Theme.Text, false);
            AddMetricCard(summary, 1, "\u041e\u0441\u0442\u0430\u0442\u043e\u043a", _leftValue, Theme.Muted, false);
            AddMetricCard(summary, 2, "\u041a\u0443\u043f\u043e\u043d \u0437\u0430 \u0433\u043e\u0434", _annualValue, Theme.Green, false);
            AddMetricCard(summary, 3, "\u0421\u0440\u0435\u0434\u043d\u0438\u0439 \u0432 \u043c\u0435\u0441\u044f\u0446", _averageValue, Theme.Accent, false);
            AddMetricCard(summary, 4, "\u041c\u0438\u043d / \u043c\u0430\u043a\u0441", _rangeValue, Theme.Text, true);

            root.Controls.Add(summary, 0, 1);
        }

        private static void AddMetricCard(
            TableLayoutPanel host,
            int column,
            string caption,
            Label value,
            Color valueColor,
            bool smallValue)
        {
            RoundedPanel card = new RoundedPanel();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, column == 4 ? 0 : 6, 0);
            card.FillColor = Theme.Panel;
            card.BorderColor = Theme.BorderSoft;
            card.CornerRadius = 10;
            card.Padding = new Padding(10, 10, 10, 8);

            Label captionLabel = new Label();
            captionLabel.Text = caption;
            captionLabel.Dock = DockStyle.Top;
            captionLabel.Height = 24;
            captionLabel.ForeColor = Theme.Muted2;
            captionLabel.Font = Theme.FontSmall;
            captionLabel.BackColor = Color.Transparent;
            captionLabel.TextAlign = ContentAlignment.MiddleLeft;
            captionLabel.AutoSize = false;

            value.Dock = DockStyle.Fill;
            // Отступ сверху отделяет подпись от цифр даже при 144 DPI.
            value.Margin = new Padding(0, 8, 0, 0);
            value.ForeColor = valueColor;
            value.Font = smallValue ? Theme.FontBodyBold : Theme.FontH2;
            value.BackColor = Color.Transparent;
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.AutoSize = false;
            value.AutoEllipsis = true;

            card.Controls.Add(value);
            card.Controls.Add(captionLabel);
            captionLabel.BringToFront();
            host.Controls.Add(card, column, 0);
        }

        private void BuildChart(TableLayoutPanel root)
        {
            _chartCard.Dock = DockStyle.Fill;
            _chartCard.Margin = new Padding(0, 0, 0, 6);
            _chartCard.FillColor = Theme.Panel;
            _chartCard.BorderColor = Theme.BorderSoft;
            _chartCard.CornerRadius = 10;
            _chartCard.Padding = new Padding(8, 32, 8, 6);

            Label caption = new Label();
            caption.Text = "\u0412\u044b\u043f\u043b\u0430\u0442\u044b \u043a\u0443\u043f\u043e\u043d\u043e\u0432 \u043f\u043e \u043c\u0435\u0441\u044f\u0446\u0430\u043c";
            caption.ForeColor = Theme.Text;
            caption.Font = Theme.FontSmallBold;
            caption.BackColor = Color.Transparent;
            caption.AutoSize = false;
            caption.Location = new Point(12, 6);
            caption.Size = new Size(360, 24);
            caption.TextAlign = ContentAlignment.MiddleLeft;

            _coverageLabel.Text = "\u2014";
            _coverageLabel.ForeColor = Theme.Muted2;
            _coverageLabel.Font = Theme.FontSmallBold;
            _coverageLabel.BackColor = Color.Transparent;
            _coverageLabel.AutoSize = false;
            _coverageLabel.TextAlign = ContentAlignment.MiddleRight;

            _chart.Dock = DockStyle.Fill;

            _chartCard.Controls.Add(caption);
            _chartCard.Controls.Add(_coverageLabel);
            _chartCard.Controls.Add(_chart);
            caption.BringToFront();
            _coverageLabel.BringToFront();
            _chartCard.Resize += delegate
            {
                _coverageLabel.Location = new Point(Math.Max(370, _chartCard.ClientSize.Width - 274), 6);
                _coverageLabel.Size = new Size(260, 24);
            };

            root.Controls.Add(_chartCard, 0, 2);
        }

        private void BuildTable(TableLayoutPanel root)
        {
            Panel tableWrap = new Panel();
            tableWrap.Dock = DockStyle.Fill;
            tableWrap.BackColor = Theme.Bg;
            tableWrap.Margin = Padding.Empty;

            _tableCard.Dock = DockStyle.Fill;
            _tableCard.FillColor = Theme.Panel;
            _tableCard.BorderColor = Theme.BorderSoft;
            _tableCard.CornerRadius = 10;
            // Зарезервировать место под собственную горизонтальную полосу прокрутки.
            _tableCard.Padding = new Padding(1, 1, 1, 13);

            ConfigureGrid();

            _emptyLabel.Dock = DockStyle.Fill;
            _emptyLabel.BackColor = Theme.Panel;
            _emptyLabel.ForeColor = Theme.Muted;
            _emptyLabel.Font = Theme.FontH2;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.AutoSize = false;

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 30;
            footer.BackColor = Theme.Bg;
            footer.Padding = new Padding(10, 0, 8, 0);

            _footerLabel.Dock = DockStyle.Fill;
            _footerLabel.ForeColor = Theme.Muted;
            _footerLabel.Font = Theme.FontSmall;
            _footerLabel.TextAlign = ContentAlignment.MiddleLeft;
            _footerLabel.AutoSize = false;
            _footerLabel.Text = string.Empty;

            _exportButton.Text = "\u042d\u043a\u0441\u043f\u043e\u0440\u0442 CSV";
            _exportButton.Kind = ModernButtonKind.Ghost;
            _exportButton.Dock = DockStyle.Right;
            _exportButton.Width = 126;
            _exportButton.Height = 26;

            footer.Controls.Add(_footerLabel);
            footer.Controls.Add(_exportButton);

            _tableCard.Controls.Add(_grid);
            _tableCard.Controls.Add(_emptyLabel);
            _tableCard.Controls.Add(_horizontalScroll);
            _tableCard.Controls.Add(_verticalScroll);

            tableWrap.Controls.Add(_tableCard);
            tableWrap.Controls.Add(footer);

            root.Controls.Add(tableWrap, 0, 3);
        }

        private void ConfigureGrid()
        {
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Theme.Panel;
            _grid.BorderStyle = BorderStyle.None;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.GridColor = Color.FromArgb(24, 32, 42);
            _grid.RowHeadersVisible = false;
            _grid.ColumnHeadersVisible = true;
            _grid.ColumnHeadersHeight = 34;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _grid.EnableHeadersVisualStyles = false;
            _grid.AutoGenerateColumns = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.AllowUserToOrderColumns = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.RowTemplate.Height = 30;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _grid.ScrollBars = ScrollBars.None;
            _grid.Font = Theme.FontGrid;
            _grid.DefaultCellStyle.BackColor = Theme.Panel;
            _grid.DefaultCellStyle.ForeColor = Theme.Text;
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 52, 84);
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            _grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(19, 26, 35);
            _grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 52, 84);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel2;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.Font = Theme.FontGridHeader;
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _grid.RowHeadersWidth = 4;
            _grid.EditMode = DataGridViewEditMode.EditProgrammatically;
            _grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            _grid.StandardTab = true;
            _grid.TabStop = true;

            Theme.SetDoubleBuffered(_grid);

            AddColumn("months", "\u041c\u0435\u0441\u044f\u0446\u044b", 200, DataGridViewContentAlignment.MiddleLeft);
            AddColumn("name", "\u0411\u0443\u043c\u0430\u0433\u0430", 200, DataGridViewContentAlignment.MiddleLeft);
            AddColumn("isin", "ISIN", 70, DataGridViewContentAlignment.MiddleLeft);
            AddColumn("price", "\u0426\u0435\u043d\u0430, %", 110, DataGridViewContentAlignment.MiddleRight);
            AddColumn("lot", "\u041b\u043e\u0442, \u20bd", 130, DataGridViewContentAlignment.MiddleRight);
            AddColumn("coupon", "\u041a\u0443\u043f\u043e\u043d, \u20bd", 130, DataGridViewContentAlignment.MiddleRight);
            AddColumn("yield", "\u0414\u043e\u0445\u043e\u0434\u043d., %", 120, DataGridViewContentAlignment.MiddleRight);
            AddColumn("delta", "\u0394 \u043a \u0432\u044b\u0431\u0440., \u043f.\u043f.", 132, DataGridViewContentAlignment.MiddleRight);
            AddColumn("qty", "\u041a\u043e\u043b-\u0432\u043e", 110, DataGridViewContentAlignment.MiddleRight);
            AddColumn("cost", "\u0421\u0442\u043e\u0438\u043c\u043e\u0441\u0442\u044c, \u20bd", 160, DataGridViewContentAlignment.MiddleRight);
            AddColumn("annual", "\u041a\u0443\u043f\u043e\u043d/\u0433\u043e\u0434, \u20bd", 160, DataGridViewContentAlignment.MiddleRight);
            AddColumn("share", "\u0414\u043e\u043b\u044f", 110, DataGridViewContentAlignment.MiddleRight);
            AddColumn("score", "\u0411\u0430\u043b\u043b", 90, DataGridViewContentAlignment.MiddleRight);
            AddColumn("reason", "\u041f\u043e\u0447\u0435\u043c\u0443 \u044d\u0442\u0430 / \u043f\u043e\u0447\u0435\u043c\u0443 \u043d\u0435\u0442", 360, DataGridViewContentAlignment.MiddleLeft);

            _grid.Columns["months"].DefaultCellStyle.ForeColor = Theme.Cyan;
            _grid.Columns["name"].DefaultCellStyle.Font = Theme.FontGridBold;
            _grid.Columns["qty"].DefaultCellStyle.Font = Theme.FontGridBold;
            _grid.Columns["qty"].DefaultCellStyle.ForeColor = Theme.Accent;
            _grid.Columns["cost"].DefaultCellStyle.Font = Theme.FontGridBold;

            // Поясняем, что "Балл" — справочная оценка и не участвует в подборе.
            _grid.Columns["score"].HeaderCell.ToolTipText =
                "\u0411\u0430\u043b\u043b \u0431\u0443\u043c\u0430\u0433\u0438 (\u0441\u043f\u0440\u0430\u0432\u043e\u0447\u043d\u043e). \u041d\u0430 \u043f\u043e\u0434\u0431\u043e\u0440 \u0432 \u043f\u043b\u0430\u043d\u0435 \u043d\u0435 \u0432\u043b\u0438\u044f\u0435\u0442.";
            _grid.Columns["score"].DefaultCellStyle.ForeColor = Theme.Muted;

            _grid.CellFormatting += Grid_CellFormatting;
            _grid.CellToolTipTextNeeded += Grid_CellToolTipTextNeeded;
            _grid.CellDoubleClick += Grid_CellDoubleClick;
            _grid.HandleCreated += delegate { Theme.TryEnableDarkScrollbars(_grid.Handle); };
        }

        private void AddColumn(string name, string header, int width, DataGridViewContentAlignment alignment)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = name;
            column.HeaderText = header;
            column.Width = width;
            column.MinimumWidth = 70;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.DefaultCellStyle.Alignment = alignment;
            column.HeaderCell.Style.Alignment = alignment;
            _grid.Columns.Add(column);
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            _timer.Stop();
            Recalculate();
        }

        private void Recalculate()
        {
            double budget;
            bool budgetValid = Theme.TryParseDouble(_budgetBox.Text, out budget) && budget > 0;

            if (_bonds.Count == 0)
            {
                _plan = null;
                ClearGrid();
                UpdateEmptyState("\u0414\u0430\u043d\u043d\u044b\u0435 \u041e\u0424\u0417 \u0437\u0430\u0433\u0440\u0443\u0436\u0430\u044e\u0442\u0441\u044f...");
                SetEmptySummary();
                _chart.SetData(null, 0);
                _coverageLabel.Text = "\u2014";
                _coverageLabel.ForeColor = Theme.Muted2;
                _footerLabel.Text = string.Empty;
                OnPlanChanged();
                return;
            }

            if (!budgetValid)
            {
                _plan = null;
                ClearGrid();
                UpdateEmptyState("\u0412\u0432\u0435\u0434\u0438\u0442\u0435 \u0441\u0443\u043c\u043c\u0443 \u0438\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u0439");
                SetEmptySummary();
                _chart.SetData(null, 0);
                _coverageLabel.Text = "\u041d\u0435\u0442 \u0441\u0443\u043c\u043c\u044b";
                _coverageLabel.ForeColor = Theme.Orange;
                _footerLabel.Text = "\u0412\u0432\u0435\u0434\u0438\u0442\u0435 \u0441\u0443\u043c\u043c\u0443, \u0447\u0442\u043e\u0431\u044b \u0440\u0430\u0441\u0441\u0447\u0438\u0442\u0430\u0442\u044c \u043f\u043e\u0440\u0442\u0444\u0435\u043b\u044c.";
                _footerLabel.ForeColor = Theme.Muted;
                OnPlanChanged();
                return;
            }

            _plan = CouponPlanner.BuildPlan(_bonds, budget);
            FillGrid();
            UpdateSummary();
            _chart.SetData(_plan.Monthly, _plan.AverageMonthly);
            UpdateCoverage();
            UpdateFooter();
            OnPlanChanged();
        }

        private void FillGrid()
        {
            _rowInfos.Clear();
            _grid.Rows.Clear();

            if (_plan == null || _plan.Items.Count == 0)
            {
                UpdateEmptyState("\u041d\u0435\u0442 \u043f\u043e\u0434\u0445\u043e\u0434\u044f\u0449\u0438\u0445 \u041e\u0424\u0417 \u0434\u043b\u044f \u0440\u0430\u0441\u0447\u0451\u0442\u0430");
                UpdateScrollBars();
                return;
            }

            _emptyLabel.Visible = false;
            _grid.Visible = true;

            for (int i = 0; i < _plan.Items.Count; i++)
            {
                CouponPlanItem item = _plan.Items[i];
                AddPlanRow(item);
                if (item.Alternatives != null)
                {
                    for (int a = 0; a < item.Alternatives.Count; a++)
                    {
                        AddAlternativeRow(item, item.Alternatives[a]);
                    }
                }
            }

            UpdateScrollBars();
        }

        private void AddPlanRow(CouponPlanItem item)
        {
            int index = _grid.Rows.Add();
            DataGridViewRow row = _grid.Rows[index];
            row.Tag = item;
            row.Cells["months"].Value = item.MonthsText;
            row.Cells["name"].Value = item.Bond.ShortName;
            row.Cells["isin"].Value = item.Bond.Isin;
            row.Cells["price"].Value = item.Bond.Price;
            row.Cells["lot"].Value = item.LotPrice;
            row.Cells["coupon"].Value = item.CouponPerLot;
            row.Cells["yield"].Value = item.Yield > 0 ? item.Yield : item.Bond.Yield;
            row.Cells["qty"].Value = item.Quantity;
            row.Cells["cost"].Value = item.Cost;
            row.Cells["annual"].Value = item.AnnualCoupon;
            row.Cells["share"].Value = item.SharePercent;
            row.Cells["score"].Value = item.Bond.Score;
            row.Cells["reason"].Value = item.Reason;

            GridRowInfo info = new GridRowInfo();
            info.Item = item;
            info.Bond = item.Bond;
            _rowInfos.Add(info);
        }

        private void AddAlternativeRow(CouponPlanItem owner, CouponAlternative alternative)
        {
            int index = _grid.Rows.Add();
            DataGridViewRow row = _grid.Rows[index];
            row.Tag = alternative;
            row.Cells["months"].Value = alternative.MonthsText;
            row.Cells["name"].Value = "\u21b3 " + alternative.Bond.ShortName;
            row.Cells["isin"].Value = alternative.Bond.Isin;
            row.Cells["price"].Value = alternative.Price;
            row.Cells["lot"].Value = alternative.LotPrice;
            row.Cells["coupon"].Value = alternative.CouponPerLot;
            row.Cells["yield"].Value = alternative.Yield;
            row.Cells["delta"].Value = alternative.YieldDelta;
            row.Cells["reason"].Value = alternative.Reason;

            // Альтернативы — вспомогательные строки: показываем их приглушённо,
            // чтобы визуально не путать с бумагами, уже входящими в портфель.
            row.DefaultCellStyle.ForeColor = Theme.Muted;
            row.DefaultCellStyle.BackColor = Theme.Bg2;
            row.DefaultCellStyle.SelectionBackColor = Color.FromArgb(28, 44, 66);
            row.Cells["name"].Style.Font = Theme.FontGrid;
            row.Cells["name"].Style.ForeColor = Theme.Muted;
            row.Cells["delta"].Style.Font = Theme.FontGrid;
            row.Cells["reason"].Style.ForeColor = Theme.Muted;

            GridRowInfo info = new GridRowInfo();
            info.Item = owner;
            info.Alternative = alternative;
            info.Bond = alternative.Bond;
            _rowInfos.Add(info);
        }

        private void ClearGrid()
        {
            _rowInfos.Clear();
            _grid.Rows.Clear();
            UpdateScrollBars();
        }

        private void UpdateEmptyState(string message)
        {
            _emptyLabel.Text = message;
            _emptyLabel.Visible = true;
            _emptyLabel.BringToFront();
            _grid.Visible = false;
            UpdateScrollBars();
        }

        private void SetEmptySummary()
        {
            _spentValue.Text = "\u2014";
            _leftValue.Text = "\u2014";
            _annualValue.Text = "\u2014";
            _averageValue.Text = "\u2014";
            _rangeValue.Text = "\u2014";
        }

        private void UpdateSummary()
        {
            if (_plan == null)
            {
                SetEmptySummary();
                return;
            }

            _spentValue.Text = FormatMoney0(_plan.Spent);
            _leftValue.Text = FormatMoney0(_plan.Leftover);
            _annualValue.Text = FormatMoney0(_plan.AnnualIncome);
            _averageValue.Text = FormatMoney0(_plan.AverageMonthly);
            _rangeValue.Text = FormatMoney0(_plan.MinMonthly) + " / " + FormatMoney0(_plan.MaxMonthly);
        }

        private void UpdateCoverage()
        {
            if (_plan == null)
            {
                _coverageLabel.Text = "\u2014";
                _coverageLabel.ForeColor = Theme.Muted2;
                return;
            }

            int covered = 0;
            for (int i = 0; i < _plan.Monthly.Length; i++)
            {
                if (_plan.Monthly[i] > 0.0001)
                {
                    covered++;
                }
            }

            if (_plan.Complete)
            {
                _coverageLabel.Text = "\u2713 12/12 \u043c\u0435\u0441\u044f\u0446\u0435\u0432 \u043f\u043e\u043a\u0440\u044b\u0442\u043e";
                _coverageLabel.ForeColor = Theme.Green;
            }
            else
            {
                _coverageLabel.Text = "\u26a0 " + covered.ToString(CultureInfo.InvariantCulture) +
                                      "/12 \u043c\u0435\u0441\u044f\u0446\u0435\u0432 \u043f\u043e\u043a\u0440\u044b\u0442\u043e";
                _coverageLabel.ForeColor = Theme.Orange;
            }
        }

        private void UpdateFooter()
        {
            if (_plan == null)
            {
                _footerLabel.Text = string.Empty;
                _footerLabel.ForeColor = Theme.Muted;
                return;
            }

            int lots = 0;
            for (int i = 0; i < _plan.Items.Count; i++)
            {
                lots += _plan.Items[i].Quantity;
            }

            string totals = string.Format(
                Theme.Ru,
                "\u0418\u0442\u043e\u0433\u043e: {0} \u0431\u0443\u043c\u0430\u0433 \u00b7 {1:N0} \u043b\u043e\u0442. \u00b7 {2} \u00b7 \u043a\u0443\u043f\u043e\u043d \u0437\u0430 \u0433\u043e\u0434 {3}",
                _plan.Items.Count,
                lots,
                FormatMoney0(_plan.Spent),
                FormatMoney0(_plan.AnnualIncome));

            int alternatives = 0;
            for (int i = 0; i < _plan.Items.Count; i++)
            {
                if (_plan.Items[i].Alternatives != null)
                {
                    alternatives += _plan.Items[i].Alternatives.Count;
                }
            }
            if (alternatives > 0)
            {
                totals += "  \u00b7  \u21b3 \u2014 \u0430\u043b\u044c\u0442\u0435\u0440\u043d\u0430\u0442\u0438\u0432\u044b \u043f\u043e \u0442\u0435\u043c \u0436\u0435 \u043c\u0435\u0441\u044f\u0446\u0430\u043c";
            }

            if (!string.IsNullOrEmpty(_plan.Warning))
            {
                _footerLabel.Text = "\u26a0 " + _plan.Warning + "  \u00b7  " + totals;
                _footerLabel.ForeColor = Theme.Orange;
            }
            else
            {
                _footerLabel.Text = totals;
                _footerLabel.ForeColor = Theme.Muted;
            }
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            string name = _grid.Columns[e.ColumnIndex].Name;
            object value = e.Value;
            if (value == null || value == DBNull.Value)
            {
                e.Value = "\u2014";
                e.FormattingApplied = true;
                return;
            }

            if (name == "price")
            {
                e.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("N2", Theme.Ru);
                e.FormattingApplied = true;
            }
            else if (name == "lot" || name == "coupon" || name == "cost" || name == "annual")
            {
                double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (name == "coupon")
                {
                    e.Value = number.ToString("N2", Theme.Ru) + " \u20bd";
                }
                else
                {
                    e.Value = number > 0 ? number.ToString("N0", Theme.Ru) + " \u20bd" : "\u2014";
                }
                e.FormattingApplied = true;
            }
            else if (name == "yield")
            {
                double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                e.Value = number > 0 ? number.ToString("N2", Theme.Ru) + "%" : "\u2014";
                e.FormattingApplied = true;
            }
            else if (name == "delta")
            {
                double delta = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                if (delta > 0.005)
                {
                    e.Value = "+" + delta.ToString("N2", Theme.Ru);
                    e.CellStyle.ForeColor = Theme.Green;
                }
                else if (delta < -0.005)
                {
                    e.Value = "\u2212" + Math.Abs(delta).ToString("N2", Theme.Ru);
                    e.CellStyle.ForeColor = Theme.Orange;
                }
                else
                {
                    e.Value = "0.00";
                    e.CellStyle.ForeColor = Theme.Muted;
                }
                e.FormattingApplied = true;
            }
            else if (name == "qty")
            {
                int qty = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                e.Value = qty.ToString("N0", Theme.Ru);
                e.FormattingApplied = true;
                if (qty <= 0)
                {
                    e.CellStyle.ForeColor = Theme.Red;
                }
            }
            else if (name == "share")
            {
                e.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("N1", Theme.Ru) + "%";
                e.FormattingApplied = true;
            }
            else if (name == "score")
            {
                e.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("N1", Theme.Ru);
                e.FormattingApplied = true;
            }
        }

        private void Grid_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rowInfos.Count)
            {
                return;
            }

            GridRowInfo info = _rowInfos[e.RowIndex];
            if (info == null)
            {
                return;
            }

            if (info.Alternative != null)
            {
                CouponAlternative alternative = info.Alternative;
                double delta = alternative.YieldDelta;
                string sign = delta > 0.005 ? "+" : (delta < -0.005 ? "\u2212" : string.Empty);
                string deltaText = sign.Length == 0
                    ? "\u0431\u0435\u0437 \u0438\u0437\u043c\u0435\u043d\u0435\u043d\u0438\u044f"
                    : sign + Math.Abs(delta).ToString("N2", Theme.Ru) + " \u043f.\u043f.";

                e.ToolTipText =
                    "\u0410\u043b\u044c\u0442\u0435\u0440\u043d\u0430\u0442\u0438\u0432\u0430: " + alternative.Bond.ShortName + "\n" +
                    "\u041c\u0435\u0441\u044f\u0446\u044b: " + alternative.MonthsText + "\n" +
                    "\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: " + alternative.Yield.ToString("N2", Theme.Ru) + "% (" + deltaText + " \u043a \u0432\u044b\u0431\u0440\u0430\u043d\u043d\u043e\u0439)\n" +
                    "\u0426\u0435\u043d\u0430: " + alternative.Price.ToString("N2", Theme.Ru) + "%  \u00b7  \u043b\u043e\u0442: " + alternative.LotPrice.ToString("N0", Theme.Ru) + " \u20bd\n" +
                    "\u041f\u0440\u0438\u0447\u0438\u043d\u0430: " + (alternative.Reason ?? string.Empty) + "\n" +
                    "\u0414\u0432\u043e\u0439\u043d\u043e\u0439 \u043a\u043b\u0438\u043a \u2014 \u043e\u0442\u043a\u0440\u044b\u0442\u044c \u043d\u0430 MOEX";
                return;
            }

            CouponPlanItem item = info.Item;
            if (item == null)
            {
                return;
            }

            e.ToolTipText =
                "\u041a\u0443\u043f\u043e\u043d: " + item.CouponPerLot.ToString("N2", Theme.Ru) + " \u20bd \u00d7 " +
                item.PaymentsPerYear.ToString(CultureInfo.InvariantCulture) + " \u0432 \u0433\u043e\u0434\n" +
                "\u041c\u0435\u0441\u044f\u0446\u044b: " + item.MonthsText + "\n" +
                "\u041b\u043e\u0442 \u0441 \u041d\u041a\u0414: " + item.LotPrice.ToString("N0", Theme.Ru) + " \u20bd\n" +
                "\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: " + (item.Yield > 0 ? item.Yield : item.Bond.Yield).ToString("N2", Theme.Ru) + "%\n" +
                "\u0411\u0430\u043b\u043b: " + item.Bond.Score.ToString("N1", Theme.Ru) + "/100 (\u0441\u043f\u0440\u0430\u0432\u043e\u0447\u043d\u043e, \u043d\u0430 \u0432\u044b\u0431\u043e\u0440 \u043d\u0435 \u0432\u043b\u0438\u044f\u0435\u0442)\n" +
                "\u041f\u0440\u0438\u0447\u0438\u043d\u0430: " + (item.Reason ?? string.Empty);
        }

        private void Grid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rowInfos.Count)
            {
                return;
            }

            GridRowInfo info = _rowInfos[e.RowIndex];
            if (info != null && info.Bond != null && OpenBondRequested != null)
            {
                OpenBondRequested(this, new BondEventArgs(info.Bond, 0, 0, 0, 0, string.Empty));
            }
        }

        private void OnPlanChanged()
        {
            if (PlanChanged != null)
            {
                PlanChanged(this, EventArgs.Empty);
            }
        }

        private void ExportCsv()
        {
            if (_plan == null || _plan.Items.Count == 0)
            {
                MessageBox.Show(
                    this,
                    "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445 \u0434\u043b\u044f \u044d\u043a\u0441\u043f\u043e\u0440\u0442\u0430.",
                    "\u042d\u043a\u0441\u043f\u043e\u0440\u0442",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV (*.csv)|*.csv|\u0412\u0441\u0435 \u0444\u0430\u0439\u043b\u044b (*.*)|*.*";
                dialog.Title = "\u042d\u043a\u0441\u043f\u043e\u0440\u0442 \u043a\u0443\u043f\u043e\u043d\u043d\u043e\u0433\u043e \u043f\u043e\u0440\u0442\u0444\u0435\u043b\u044f";
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                dialog.FileName = "coupon_portfolio_" +
                                  DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) +
                                  ".csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    using (StreamWriter writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                    {
                        writer.WriteLine("\u041c\u0435\u0441\u044f\u0446\u044b;\u0411\u0443\u043c\u0430\u0433\u0430;ISIN;\u0426\u0435\u043d\u0430, %;\u041b\u043e\u0442, \u20bd;\u041a\u0443\u043f\u043e\u043d, \u20bd;\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c, %;\u0414\u0435\u043b\u044c\u0442\u0430, \u043f.\u043f.;\u041a\u043e\u043b-\u0432\u043e;\u0421\u0442\u043e\u0438\u043c\u043e\u0441\u0442\u044c, \u20bd;\u041a\u0443\u043f\u043e\u043d/\u0433\u043e\u0434, \u20bd;\u0414\u043e\u043b\u044f, %;\u041f\u0440\u0438\u0447\u0438\u043d\u0430");

                        for (int i = 0; i < _plan.Items.Count; i++)
                        {
                            CouponPlanItem item = _plan.Items[i];
                            WriteCsvRow(writer, item.MonthsText, item.Bond.ShortName, item.Bond.Isin, item.Bond.Price,
                                item.LotPrice, item.CouponPerLot, item.Yield > 0 ? item.Yield : item.Bond.Yield, null,
                                item.Quantity, item.Cost, item.AnnualCoupon, item.SharePercent, item.Reason);

                            if (item.Alternatives != null)
                            {
                                for (int a = 0; a < item.Alternatives.Count; a++)
                                {
                                    CouponAlternative alt = item.Alternatives[a];
                                    WriteCsvRow(writer, alt.MonthsText, "  \u21b3 " + alt.Bond.ShortName, alt.Bond.Isin, alt.Price,
                                        alt.LotPrice, alt.CouponPerLot, alt.Yield, alt.YieldDelta,
                                        0, 0, 0, 0, alt.Reason);
                                }
                            }
                        }

                        writer.WriteLine();
                        writer.WriteLine("\u041c\u0435\u0441\u044f\u0446;\u041a\u0443\u043f\u043e\u043d, \u20bd");
                        for (int m = 0; m < 12; m++)
                        {
                            writer.Write(CouponPlanner.MonthNameTitle(m + 1));
                            writer.Write(';');
                            writer.Write(_plan.Monthly[m].ToString("N0", Theme.Ru));
                            writer.WriteLine();
                        }
                    }

                    MessageBox.Show(
                        this,
                        "\u042d\u043a\u0441\u043f\u043e\u0440\u0442\u0438\u0440\u043e\u0432\u0430\u043d\u043e: " + _plan.Items.Count.ToString(CultureInfo.InvariantCulture) + " \u0431\u0443\u043c\u0430\u0433.",
                        "\u042d\u043a\u0441\u043f\u043e\u0440\u0442",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        this,
                        "\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u0441\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c \u0444\u0430\u0439\u043b:\n" + ex.Message,
                        "\u041e\u0448\u0438\u0431\u043a\u0430",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
        }

        private static void WriteCsvRow(
            StreamWriter writer,
            string months,
            string name,
            string isin,
            double price,
            double lotPrice,
            double coupon,
            double yield,
            double? delta,
            int qty,
            double cost,
            double annual,
            double share,
            string reason)
        {
            writer.Write(EscapeCsv(months));
            writer.Write(';');
            writer.Write(EscapeCsv(name));
            writer.Write(';');
            writer.Write(EscapeCsv(isin));
            writer.Write(';');
            writer.Write(price.ToString("N2", Theme.Ru));
            writer.Write(';');
            writer.Write(lotPrice.ToString("N0", Theme.Ru));
            writer.Write(';');
            writer.Write(coupon.ToString("N2", Theme.Ru));
            writer.Write(';');
            writer.Write(yield.ToString("N2", Theme.Ru));
            writer.Write(';');
            writer.Write(delta.HasValue ? delta.Value.ToString("N2", Theme.Ru) : string.Empty);
            writer.Write(';');
            writer.Write(qty > 0 ? qty.ToString(CultureInfo.InvariantCulture) : string.Empty);
            writer.Write(';');
            writer.Write(cost > 0 ? cost.ToString("N0", Theme.Ru) : string.Empty);
            writer.Write(';');
            writer.Write(annual > 0 ? annual.ToString("N0", Theme.Ru) : string.Empty);
            writer.Write(';');
            writer.Write(share > 0 ? share.ToString("N1", Theme.Ru) : string.Empty);
            writer.Write(';');
            writer.Write(EscapeCsv(reason));
            writer.WriteLine();
        }

        private static string EscapeCsv(string text)
        {
            if (text == null)
            {
                return string.Empty;
            }
            bool quote = text.IndexOf(';') >= 0 ||
                         text.IndexOf('"') >= 0 ||
                         text.IndexOf('\r') >= 0 ||
                         text.IndexOf('\n') >= 0;
            if (!quote)
            {
                return text;
            }
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private void UpdateScrollBars()
        {
            UpdateVerticalScrollBar();
            UpdateHorizontalScrollBar();
        }

        private void UpdateVerticalScrollBar()
        {
            if (_verticalScroll == null || _grid == null || _updatingScroll)
            {
                return;
            }

            _updatingScroll = true;
            try
            {
                int rows = _grid.RowCount;
                int visible = _grid.DisplayedRowCount(false);
                int first = _grid.FirstDisplayedScrollingRowIndex;
                if (first < 0)
                {
                    first = 0;
                }
                _verticalScroll.Configure(rows, Math.Max(1, visible), first);
                _verticalScroll.Visible = rows > visible;
            }
            finally
            {
                _updatingScroll = false;
            }
        }

        private void VerticalScroll_ValueChanged(object sender, EventArgs e)
        {
            if (_updatingScroll || _grid == null || _grid.RowCount <= 0)
            {
                return;
            }

            int value = _verticalScroll.Value;
            if (value < 0 || value >= _grid.RowCount ||
                _grid.FirstDisplayedScrollingRowIndex == value)
            {
                return;
            }

            try
            {
                _grid.FirstDisplayedScrollingRowIndex = value;
            }
            catch
            {
            }
        }

        private void LayoutHorizontalScroll()
        {
            if (_horizontalScroll == null || _tableCard == null)
            {
                return;
            }

            int reserved = _verticalScroll != null && _verticalScroll.Visible
                ? _verticalScroll.Width
                : 0;
            int width = Math.Max(1, _tableCard.ClientSize.Width - reserved - 2);
            int top = Math.Max(1, _tableCard.ClientSize.Height - 13);
            _horizontalScroll.SetBounds(1, top, width, 12);
        }

        private void UpdateHorizontalScrollBar()
        {
            if (_horizontalScroll == null || _grid == null || _updatingScroll)
            {
                return;
            }

            LayoutHorizontalScroll();

            _updatingScroll = true;
            try
            {
                int total = 0;
                for (int i = 0; i < _grid.Columns.Count; i++)
                {
                    if (_grid.Columns[i].Visible)
                    {
                        total += _grid.Columns[i].Width;
                    }
                }

                int view = Math.Max(1, _grid.ClientSize.Width);
                _horizontalScroll.Configure(total, view, _grid.HorizontalScrollingOffset);
                _horizontalScroll.Visible = total > view;
            }
            finally
            {
                _updatingScroll = false;
            }
        }

        private void HorizontalScroll_ValueChanged(object sender, EventArgs e)
        {
            if (_updatingScroll || _grid == null)
            {
                return;
            }

            int value = _horizontalScroll.Value;
            if (_grid.HorizontalScrollingOffset == value)
            {
                return;
            }

            try
            {
                _grid.HorizontalScrollingOffset = value;
            }
            catch
            {
            }
        }

        private static string FormatMoney0(double value)
        {
            if (value <= 0.0001)
            {
                return "\u2014";
            }
            return value.ToString("N0", Theme.Ru) + "\u00a0\u20bd";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
