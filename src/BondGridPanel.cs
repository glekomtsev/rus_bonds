using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal sealed class BondEventArgs : EventArgs
    {
        public Bond Bond { get; private set; }
        public int TopRank { get; private set; }
        public int TopCount { get; private set; }
        public double MedianYield { get; private set; }
        public double MedianReturn { get; private set; }
        public string SafetyLevel { get; private set; }

        public BondEventArgs(
            Bond bond,
            int topRank,
            int topCount,
            double medianYield,
            double medianReturn,
            string safetyLevel)
        {
            Bond = bond;
            TopRank = topRank;
            TopCount = topCount;
            MedianYield = medianYield;
            MedianReturn = medianReturn;
            SafetyLevel = safetyLevel ?? string.Empty;
        }
    }

    internal sealed class BondGridPanel : UserControl
    {
        private sealed class ColumnSpec
        {
            public string Name;
            public string Header;
            public int Width;
            public Type Type;
            public bool Visible;
            public DataGridViewContentAlignment Alignment;

            public ColumnSpec(string name, string header, int width, Type type, bool visible, DataGridViewContentAlignment alignment)
            {
                Name = name;
                Header = header;
                Width = width;
                Type = type;
                Visible = visible;
                Alignment = alignment;
            }
        }

        private sealed class DarkMenuColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Panel2; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Panel2; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Panel2; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Panel2; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color MenuItemSelected { get { return Theme.Panel3; } }
            public override Color MenuItemBorder { get { return Theme.Accent; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Border; } }
        }

        private readonly BondSection _section;
        private readonly List<ColumnSpec> _columnSpecs;
        private readonly Dictionary<string, Bond> _bySecId;
        private readonly Timer _filterTimer;
        private readonly ContextMenuStrip _menu;

        private readonly RoundedPanel _filterCard;
        private readonly RoundedPanel _gridCard;
        private readonly RoundedPanel _errorPanel;
        private readonly Panel _gridHost;
        private readonly Panel _footer;
        private readonly FlowLayoutPanel _flow1;
        private readonly FlowLayoutPanel _flow2;
        private Panel _currencyField;
        private Panel _typeField;
        private Panel _ratingField;
        private Panel _ratingRangeField;
        private Label _ratingRangeCaption;
        private RatingRangeSlider _ratingRange;

        private readonly CueTextBox _search;
        private readonly CueTextBox _yieldFrom;
        private readonly CueTextBox _yieldTo;
        private readonly CueTextBox _durationMax;
        private readonly CueTextBox _volumeMin;
        private readonly DarkComboBox _listLevel;
        private readonly DarkComboBox _currency;
        private readonly DarkComboBox _type;
        private readonly DarkComboBox _ratingFilter;
        private readonly DarkCheckBox _onlyTop;
        private readonly DarkCheckBox _onlyTraded;
        private readonly DarkCheckBox _onlyAmort;
        private readonly DarkCheckBox _onlyOffer;

        private readonly Label _footerLabel;
        private readonly Label _emptyLabel;
        private readonly Label _loadingLabel;
        private readonly Label _errorLabel;
        private readonly ModernButton _retryButton;
        private readonly ModernButton _exportButton;
        private readonly DataGridView _grid;
        private readonly DarkScrollBar _verticalScroll;
        private readonly DarkScrollBar _horizontalScroll;

        private DataTable _table;
        private List<Bond> _all;
        private TopSelectionInfo _topInfo;
        private string _sortColumn;
        private ListSortDirection _sortDirection;
        private Bond _contextBond;
        private DateTime? _lastDataTime;
        private DateTime? _cacheTime;
        private bool _loading;
        private bool _updatingScroll;

        public event EventHandler RefreshRequested;
        public event EventHandler CountsChanged;
        public event EventHandler<BondEventArgs> OpenBondRequested;
        public event EventHandler<BondEventArgs> BondSelected;

        public BondGridPanel(BondSection section)
        {
            _section = section;
            _all = new List<Bond>();
            _topInfo = new TopSelectionInfo();
            _bySecId = new Dictionary<string, Bond>(StringComparer.OrdinalIgnoreCase);
            _columnSpecs = BuildColumnSpecs(section);
            _sortColumn = "score";
            _sortDirection = ListSortDirection.Descending;
            _lastDataTime = null;
            _cacheTime = null;
            _loading = false;

            DoubleBuffered = true;
            BackColor = Theme.Bg;
            Padding = new Padding(18, 8, 18, 10);

            _filterTimer = new Timer();
            _filterTimer.Interval = 250;
            _filterTimer.Tick += FilterTimer_Tick;

            _filterCard = new RoundedPanel();
            _gridCard = new RoundedPanel();
            _errorPanel = new RoundedPanel();
            _gridHost = new Panel();
            _footer = new Panel();
            _flow1 = new FlowLayoutPanel();
            _flow2 = new FlowLayoutPanel();

            _search = new CueTextBox();
            _yieldFrom = new CueTextBox();
            _yieldTo = new CueTextBox();
            _durationMax = new CueTextBox();
            _volumeMin = new CueTextBox();
            _listLevel = new DarkComboBox();
            _currency = new DarkComboBox();
            _type = new DarkComboBox();
            _ratingFilter = new DarkComboBox();
            _ratingRange = new RatingRangeSlider();
            _onlyTop = new DarkCheckBox();
            _onlyTraded = new DarkCheckBox();
            _onlyAmort = new DarkCheckBox();
            _onlyOffer = new DarkCheckBox();

            _footerLabel = new Label();
            _emptyLabel = new Label();
            _loadingLabel = new Label();
            _errorLabel = new Label();
            _retryButton = new ModernButton();
            _exportButton = new ModernButton();
            _grid = new BondDataGridView();
            _verticalScroll = new DarkScrollBar();
            _horizontalScroll = new DarkScrollBar();
            _horizontalScroll.Orientation = DarkScrollBarOrientation.Horizontal;
            _horizontalScroll.Dock = DockStyle.None;
            _horizontalScroll.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            _horizontalScroll.WheelStep = 60;

            _menu = new ContextMenuStrip();

            BuildUi();
            BuildMenu();

            _grid.HandleCreated += delegate { Theme.TryEnableDarkScrollbars(_grid.Handle); };
            _verticalScroll.ValueChanged += VerticalScroll_ValueChanged;
            _horizontalScroll.ValueChanged += HorizontalScroll_ValueChanged;
            _verticalScroll.VisibleChanged += delegate { LayoutHorizontalScroll(); };
        }

        public BondSection Section
        {
            get { return _section; }
        }

        public int TotalCount
        {
            get { return _all == null ? 0 : _all.Count; }
        }

        public int VisibleCount
        {
            get { return _table == null ? 0 : _table.Rows.Count; }
        }

        public int TopCount
        {
            get
            {
                if (_all == null)
                {
                    return 0;
                }
                int count = 0;
                for (int i = 0; i < _all.Count; i++)
                {
                    if (_all[i].IsTop)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public DateTime? LastDataTime
        {
            get { return _lastDataTime; }
        }

        public List<Bond> AllBonds
        {
            get { return _all; }
        }

        private void BuildUi()
        {
            _filterCard.Dock = DockStyle.Top;
            _filterCard.Height = 158;
            _filterCard.FillColor = Theme.Panel;
            _filterCard.BorderColor = Theme.BorderSoft;
            _filterCard.CornerRadius = 12;
            _filterCard.Padding = new Padding(12, 8, 12, 8);

            _flow1.Dock = DockStyle.Fill;
            _flow1.FlowDirection = FlowDirection.LeftToRight;
            _flow1.WrapContents = false;
            _flow1.AutoScroll = false;
            _flow1.BackColor = Theme.Panel;
            _flow1.Margin = new Padding(0);
            _flow1.Padding = new Padding(0);

            _flow2.Dock = DockStyle.Fill;
            _flow2.FlowDirection = FlowDirection.LeftToRight;
            _flow2.WrapContents = false;
            _flow2.AutoScroll = false;
            _flow2.BackColor = Theme.Panel;
            _flow2.Margin = new Padding(0);
            _flow2.Padding = new Padding(0, 4, 0, 0);

            _search.Cue = "\u041f\u043e\u0438\u0441\u043a: \u043d\u0430\u0437\u0432\u0430\u043d\u0438\u0435, ISIN, SECID...";
            _yieldFrom.Cue = "\u043e\u0442";
            _yieldTo.Cue = "\u0434\u043e";
            _durationMax.Cue = "\u043b\u0435\u0442";
            _volumeMin.Cue = "\u043c\u043b\u043d \u20bd";

            _listLevel.Items.Add("\u0412\u0441\u0435");
            _listLevel.Items.Add("1");
            _listLevel.Items.Add("2");
            _listLevel.Items.Add("3");
            _listLevel.SelectedIndex = 0;
            _listLevel.Width = 100;

            _currency.Items.Add("\u0412\u0441\u0435");
            _currency.Items.Add("RUB");
            _currency.Items.Add("USD");
            _currency.Items.Add("EUR");
            _currency.Items.Add("CNY");
            _currency.Items.Add("CHF");
            _currency.SelectedIndex = 0;
            _currency.Width = 92;

            _type.Items.Add("\u0412\u0441\u0435");
            _type.Items.Add("\u0424\u0438\u043a\u0441.");
            _type.Items.Add("\u0424\u043b\u043e\u0430\u0442\u0435\u0440");
            _type.Items.Add("\u0410\u043c\u043e\u0440\u0442\u0438\u0437.");
            _type.Items.Add("\u041b\u0438\u043d\u043a\u0435\u0440");
            _type.Items.Add("\u0414\u0438\u0441\u043a\u043e\u043d\u0442");
            _type.Items.Add("\u041f\u0440\u043e\u0447.");
            _type.SelectedIndex = 0;
            _type.Width = 112;

            _ratingFilter.Items.Add("\u0412\u0441\u0435");
            _ratingFilter.Items.Add("AAA");
            _ratingFilter.Items.Add("AA+");
            _ratingFilter.Items.Add("AA");
            _ratingFilter.Items.Add("AA-");
            _ratingFilter.Items.Add("A+");
            _ratingFilter.Items.Add("A");
            _ratingFilter.Items.Add("A-");
            _ratingFilter.Items.Add("BBB+");
            _ratingFilter.Items.Add("BBB");
            _ratingFilter.Items.Add("BBB-");
            _ratingFilter.Items.Add("BB+");
            _ratingFilter.Items.Add("BB");
            _ratingFilter.Items.Add("BB-");
            _ratingFilter.Items.Add("B+");
            _ratingFilter.Items.Add("B");
            _ratingFilter.Items.Add("B-");
            _ratingFilter.Items.Add("CCC+");
            _ratingFilter.Items.Add("CCC");
            _ratingFilter.Items.Add("CCC-");
            _ratingFilter.Items.Add("CC");
            _ratingFilter.Items.Add("C");
            _ratingFilter.Items.Add("D");
            _ratingFilter.Items.Add("\u0431\u0435\u0437 \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u0430");
            _ratingFilter.SelectedIndex = 0;
            _ratingFilter.Width = 128;

            _onlyTop.Text = "\u2605 \u0422\u041e\u041f";
            _onlyTop.SetAutoWidth();
            _onlyTop.Margin = new Padding(0, 8, 8, 0);

            _onlyTraded.Text = "\u0421 \u0442\u043e\u0440\u0433\u0430\u043c\u0438";
            _onlyTraded.Checked = true;
            _onlyTraded.SetAutoWidth();
            _onlyTraded.Margin = new Padding(0, 8, 8, 0);

            _onlyAmort.Text = "\u0410\u043c\u043e\u0440\u0442\u0438\u0437\u0430\u0446\u0438\u044f";
            _onlyAmort.SetAutoWidth();
            _onlyAmort.Margin = new Padding(0, 8, 8, 0);

            _onlyOffer.Text = "\u041e\u0444\u0435\u0440\u0442\u044b";
            _onlyOffer.SetAutoWidth();
            _onlyOffer.Margin = new Padding(0, 8, 8, 0);

            _flow1.Controls.Add(CreateField("\u041f\u043e\u0438\u0441\u043a", _search, 280));
            _flow1.Controls.Add(CreateField("\u0414\u043e\u0445\u043e\u0434\u043d. \u043e\u0442, %", _yieldFrom, 124));
            _flow1.Controls.Add(CreateField("\u0414\u043e\u0445\u043e\u0434\u043d. \u0434\u043e, %", _yieldTo, 124));
            _flow1.Controls.Add(CreateField("\u0414\u044e\u0440\u0430\u0446\u0438\u044f \u0434\u043e, \u043b\u0435\u0442", _durationMax, 148));
            _flow1.Controls.Add(CreateField("\u041e\u0431\u044a\u0451\u043c \u043e\u0442, \u043c\u043b\u043d \u20bd", _volumeMin, 146));
            _flow1.Controls.Add(CreateField("\u041b\u0438\u0441\u0442\u0438\u043d\u0433", _listLevel, 100));

            ModernButton resetButton = new ModernButton();
            resetButton.Text = "\u0421\u0431\u0440\u043e\u0441\u0438\u0442\u044c";
            resetButton.Kind = ModernButtonKind.Ghost;
            resetButton.Width = 92;
            resetButton.Height = 28;
            resetButton.Margin = new Padding(0, 16, 8, 0);
            resetButton.Click += delegate { ResetFilters(); };
            _flow1.Controls.Add(resetButton);

            _flow2.Controls.Add(_onlyTop);
            _flow2.Controls.Add(_onlyTraded);

            _ratingField = CreateCompactField("\u0420\u0435\u0439\u0442\u0438\u043d\u0433", _ratingFilter, 128);
            _ratingField.Margin = new Padding(0, 2, 8, 0);
            _flow2.Controls.Add(_ratingField);

            _ratingRangeField = CreateCompactField("\u0420\u0435\u0439\u0442\u0438\u043d\u0433", _ratingRange, 300);
            _ratingRangeCaption = _ratingRangeField.Controls[0] as Label;
            _ratingRangeCaption.Text = "\u0420\u0435\u0439\u0442\u0438\u043d\u0433: " + _ratingRange.RangeText;
            _ratingRange.RangeChanged += RatingRange_Changed;
            _flow2.Controls.Add(_ratingRangeField);

            _currencyField = CreateCompactField("\u0412\u0430\u043b\u044e\u0442\u0430", _currency, 100);
            _currencyField.Margin = new Padding(0, 2, 8, 0);
            _flow2.Controls.Add(_currencyField);

            _typeField = CreateCompactField("\u0422\u0438\u043f", _type, 120);
            _typeField.Margin = new Padding(0, 2, 8, 0);
            _flow2.Controls.Add(_typeField);

            _flow2.Controls.Add(_onlyAmort);
            _flow2.Controls.Add(_onlyOffer);

            Label hint = new Label();
            hint.Text = "\u0421\u043e\u0440\u0442\u0438\u0440\u043e\u0432\u043a\u0430 \u043f\u043e \u043a\u043b\u0438\u043a\u0443";
            hint.ForeColor = Theme.Muted2;
            hint.Font = Theme.FontSmall;
            hint.AutoSize = true;
            hint.Margin = new Padding(10, 13, 0, 0);
            _flow2.Controls.Add(hint);

            if (_section == BondSection.Ofz)
            {
                _currencyField.Visible = false;
                _typeField.Visible = false;
                _ratingField.Visible = false;
                _ratingRangeField.Visible = false;
                _onlyAmort.Visible = false;
                _onlyOffer.Visible = false;
            }

            TableLayoutPanel filterLayout = new TableLayoutPanel();
            filterLayout.Dock = DockStyle.Fill;
            filterLayout.ColumnCount = 1;
            filterLayout.RowCount = 2;
            filterLayout.BackColor = Theme.Panel;
            filterLayout.Margin = new Padding(0);
            filterLayout.Padding = new Padding(0);
            filterLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            filterLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            filterLayout.Controls.Add(_flow1, 0, 0);
            filterLayout.Controls.Add(_flow2, 0, 1);
            _filterCard.Controls.Add(filterLayout);

            _errorPanel.Dock = DockStyle.Top;
            _errorPanel.Height = 46;
            _errorPanel.FillColor = Color.FromArgb(45, 20, 26);
            _errorPanel.BorderColor = Color.FromArgb(122, 51, 62);
            _errorPanel.CornerRadius = 10;
            _errorPanel.Padding = new Padding(12, 8, 12, 8);
            _errorPanel.Visible = false;

            _errorLabel.Dock = DockStyle.Fill;
            _errorLabel.ForeColor = Color.FromArgb(255, 180, 190);
            _errorLabel.Font = Theme.FontSmall;
            _errorLabel.TextAlign = ContentAlignment.MiddleLeft;
            _errorLabel.AutoSize = false;

            _retryButton.Text = "\u041f\u043e\u0432\u0442\u043e\u0440\u0438\u0442\u044c";
            _retryButton.Kind = ModernButtonKind.Secondary;
            _retryButton.Width = 100;
            _retryButton.Height = 28;
            _retryButton.Dock = DockStyle.Right;
            _retryButton.Click += delegate { OnRefreshRequested(); };

            _errorPanel.Controls.Add(_errorLabel);
            _errorPanel.Controls.Add(_retryButton);

            _gridHost.Dock = DockStyle.Fill;
            _gridHost.BackColor = Theme.Bg;
            _gridHost.Padding = new Padding(0, 8, 0, 0);

            _gridCard.Dock = DockStyle.Fill;
            _gridCard.FillColor = Theme.Panel;
            _gridCard.BorderColor = Theme.BorderSoft;
            _gridCard.CornerRadius = 10;
            _gridCard.Padding = new Padding(1, 1, 1, 13);

            ConfigureGrid();

            _emptyLabel.Dock = DockStyle.Fill;
            _emptyLabel.BackColor = Theme.Panel;
            _emptyLabel.ForeColor = Theme.Muted;
            _emptyLabel.Font = Theme.FontH2;
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.Text = "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445.";
            _emptyLabel.Visible = false;

            _loadingLabel.Dock = DockStyle.Fill;
            _loadingLabel.BackColor = Theme.Panel;
            _loadingLabel.ForeColor = Theme.Muted;
            _loadingLabel.Font = Theme.FontH2;
            _loadingLabel.TextAlign = ContentAlignment.MiddleCenter;
            _loadingLabel.Text = "\u0417\u0430\u0433\u0440\u0443\u0437\u043a\u0430 \u0434\u0430\u043d\u043d\u044b\u0445 ISS MOEX...";
            _loadingLabel.Visible = false;

            _gridCard.Controls.Add(_grid);
            _gridCard.Controls.Add(_emptyLabel);
            _gridCard.Controls.Add(_loadingLabel);
            _gridCard.Controls.Add(_horizontalScroll);
            _gridCard.Controls.Add(_verticalScroll);
            _gridHost.Controls.Add(_gridCard);

            _footer.Dock = DockStyle.Bottom;
            _footer.Height = 38;
            _footer.BackColor = Theme.Bg;
            _footer.Padding = new Padding(0, 8, 0, 0);

            _footerLabel.Dock = DockStyle.Fill;
            _footerLabel.ForeColor = Theme.Muted;
            _footerLabel.Font = Theme.FontSmall;
            _footerLabel.TextAlign = ContentAlignment.MiddleLeft;
            _footerLabel.AutoSize = false;
            _footerLabel.Text = "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445";

            _exportButton.Text = "\u042d\u043a\u0441\u043f\u043e\u0440\u0442 CSV";
            _exportButton.Kind = ModernButtonKind.Ghost;
            _exportButton.Width = 112;
            _exportButton.Height = 28;
            _exportButton.Dock = DockStyle.Right;
            _exportButton.Click += delegate { ExportCsv(); };

            _footer.Controls.Add(_footerLabel);
            _footer.Controls.Add(_exportButton);

            Controls.Add(_gridHost);
            Controls.Add(_footer);
            Controls.Add(_errorPanel);
            Controls.Add(_filterCard);

            _search.TextChanged += FilterChanged;
            _yieldFrom.TextChanged += FilterChanged;
            _yieldTo.TextChanged += FilterChanged;
            _durationMax.TextChanged += FilterChanged;
            _volumeMin.TextChanged += FilterChanged;
            _listLevel.SelectedIndexChanged += FilterChangedImmediate;
            _currency.SelectedIndexChanged += FilterChangedImmediate;
            _type.SelectedIndexChanged += FilterChangedImmediate;
            _ratingFilter.SelectedIndexChanged += FilterChangedImmediate;
            _onlyTop.CheckedChanged += FilterChangedImmediate;
            _onlyTraded.CheckedChanged += FilterChangedImmediate;
            _onlyAmort.CheckedChanged += FilterChangedImmediate;
            _onlyOffer.CheckedChanged += FilterChangedImmediate;

            UpdateEmptyState();
            UpdateFooter();
        }

        private static Panel CreateField(string label, Control control, int width)
        {
            return CreateTableField(label, control, width, 68, 25);
        }

        private static Panel CreateCompactField(string label, Control control, int width)
        {
            return CreateTableField(label, control, width, 64, 25);
        }

        private static TableLayoutPanel CreateTableField(string label, Control control, int width, int height, int captionHeight)
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Width = width;
            panel.Height = height;
            panel.Margin = new Padding(0, 0, 8, 0);
            panel.BackColor = Theme.Panel;
            panel.ColumnCount = 1;
            panel.RowCount = 2;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            panel.Padding = Padding.Empty;
            const int captionGap = 6;
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, captionHeight + captionGap));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label caption = new Label();
            caption.Text = label;
            caption.ForeColor = Theme.Muted;
            caption.Font = Theme.FontSmall;
            caption.AutoSize = false;
            caption.Dock = DockStyle.Fill;
            caption.Margin = new Padding(0, 0, 0, 6);
            caption.TextAlign = ContentAlignment.MiddleLeft;

            control.Dock = DockStyle.Fill;
            control.Margin = Padding.Empty;

            panel.Controls.Add(caption, 0, 0);
            panel.Controls.Add(control, 0, 1);
            return panel;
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
            _grid.ColumnHeadersHeight = 38;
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
            _grid.Scroll += delegate { UpdateVerticalScrollBar(); UpdateHorizontalScrollBar(); };
            _grid.Resize += delegate { UpdateVerticalScrollBar(); UpdateHorizontalScrollBar(); };
            _grid.ShowCellToolTips = true;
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
            _grid.RowHeadersWidth = 4;
            _grid.EditMode = DataGridViewEditMode.EditProgrammatically;
            _grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            _grid.StandardTab = true;
            _grid.TabStop = true;

            Theme.SetDoubleBuffered(_grid);

            for (int i = 0; i < _columnSpecs.Count; i++)
            {
                ColumnSpec spec = _columnSpecs[i];
                DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
                column.Name = spec.Name;
                column.DataPropertyName = spec.Name;
                column.HeaderText = spec.Header;
                column.Width = spec.Width;
                column.Visible = spec.Visible;
                column.SortMode = DataGridViewColumnSortMode.Programmatic;
                column.Resizable = DataGridViewTriState.True;
                column.MinimumWidth = 70;
                column.DefaultCellStyle.Alignment = spec.Alignment;
                column.HeaderCell.Style.Alignment = spec.Alignment;
                if (spec.Name == "fullreturn")
                {
                    column.ToolTipText =
                        "\u041f\u0440\u0438\u043c\u0435\u0440\u043d\u0430\u044f \u043f\u0440\u0438\u0431\u044b\u043b\u044c \u0432 \u0433\u043e\u0434\u043e\u0432\u044b\u0445 \u043f\u0440\u043e\u0446\u0435\u043d\u0442\u0430\u0445: \u043a\u0443\u043f\u043e\u043d\u044b + \u0432\u043e\u0437\u0432\u0440\u0430\u0442 \u043d\u043e\u043c\u0438\u043d\u0430\u043b\u0430 \u0437\u0430 \u0432\u044b\u0447\u0435\u0442\u043e\u043c \u0446\u0435\u043d\u044b \u043f\u043e\u043a\u0443\u043f\u043a\u0438 \u0438 \u041d\u041a\u0414.";
                }
                _grid.Columns.Add(column);
            }

            _grid.Columns["top"].DefaultCellStyle.Font = Theme.FontGridBold;
            _grid.Columns["top"].DefaultCellStyle.ForeColor = Theme.Gold;
            _grid.Columns["top"].DefaultCellStyle.SelectionForeColor = Theme.Gold;
            _grid.Columns["score"].DefaultCellStyle.Font = Theme.FontScore;
            _grid.Columns["name"].DefaultCellStyle.Font = Theme.FontGridBold;
            _grid.Columns["name"].DefaultCellStyle.ForeColor = Theme.Text;

            _grid.CellFormatting += Grid_CellFormatting;
            _grid.CellPainting += Grid_CellPainting;
            _grid.RowPostPaint += Grid_RowPostPaint;
            _grid.ColumnHeaderMouseClick += Grid_ColumnHeaderMouseClick;
            _grid.CellToolTipTextNeeded += Grid_CellToolTipTextNeeded;
            _grid.SelectionChanged += Grid_SelectionChanged;
            _grid.CellClick += Grid_CellClick;
            _grid.CellDoubleClick += Grid_CellDoubleClick;
            _grid.CellMouseDown += Grid_CellMouseDown;
            _grid.DataError += delegate { };
        }

        private static List<ColumnSpec> BuildColumnSpecs(BondSection section)
        {
            List<ColumnSpec> result = new List<ColumnSpec>();
            DataGridViewContentAlignment left = DataGridViewContentAlignment.MiddleLeft;
            DataGridViewContentAlignment right = DataGridViewContentAlignment.MiddleRight;
            DataGridViewContentAlignment center = DataGridViewContentAlignment.MiddleCenter;

            result.Add(new ColumnSpec("top", "\u0422\u041e\u041f", 88, typeof(string), true, center));
            result.Add(new ColumnSpec("score", "\u0411\u0430\u043b\u043b", 92, typeof(double), true, center));
            result.Add(new ColumnSpec("name", "\u0411\u0443\u043c\u0430\u0433\u0430", 200, typeof(string), true, left));
            result.Add(new ColumnSpec("rating", "\u0420\u0435\u0439\u0442\u0438\u043d\u0433", 94, typeof(string), section == BondSection.Corporate, center));
            result.Add(new ColumnSpec("isin", "ISIN", 70, typeof(string), true, left));
            result.Add(new ColumnSpec("price", "\u0426\u0435\u043d\u0430, %", 112, typeof(double), true, right));
            result.Add(new ColumnSpec("change", "\u0418\u0437\u043c., %", 108, typeof(double), true, right));
            result.Add(new ColumnSpec("yield", "\u0414\u043e\u0445\u043e\u0434\u043d., %", 118, typeof(double), true, right));
            result.Add(new ColumnSpec("zspread", "Z-\u0441\u043f\u0440\u0435\u0434, %", 120, typeof(double), section == BondSection.Corporate, right));
            result.Add(new ColumnSpec("duration", "\u0414\u044e\u0440\u0430\u0446\u0438\u044f", 118, typeof(double), true, right));
            result.Add(new ColumnSpec("matdate", "\u041f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u0435", 128, typeof(DateTime), true, center));
            result.Add(new ColumnSpec("offer", "\u041e\u0444\u0435\u0440\u0442\u0430", 128, typeof(DateTime), section == BondSection.Corporate, center));
            result.Add(new ColumnSpec("coupon", "\u041a\u0443\u043f\u043e\u043d, %", 110, typeof(double), true, right));
            result.Add(new ColumnSpec("nkd", "\u041d\u041a\u0414", 118, typeof(double), true, right));
            result.Add(new ColumnSpec("volume", "\u041e\u0431\u044a\u0451\u043c, \u20bd", 154, typeof(double), true, right));
            result.Add(new ColumnSpec("trades", "\u0421\u0434\u0435\u043b\u043e\u043a", 106, typeof(int), true, right));
            result.Add(new ColumnSpec("list", "\u041b\u0438\u0441\u0442.", 78, typeof(int), true, center));
            result.Add(new ColumnSpec("type", "\u0422\u0438\u043f", 120, typeof(string), true, left));
            result.Add(new ColumnSpec("currency", "\u0412\u0430\u043b\u044e\u0442\u0430", 102, typeof(string), section == BondSection.Corporate, center));
            result.Add(new ColumnSpec("fullreturn", "\u0414\u043e\u0445\u043e\u0434 \u0434\u043e \u043f\u043e\u0433\u0430\u0448., %", 178, typeof(double), true, right));
            result.Add(new ColumnSpec("ratingrank", "\u0420\u0435\u0439\u0442\u0438\u043d\u0433", 60, typeof(int), false, center));
            result.Add(new ColumnSpec("secid", "SECID", 150, typeof(string), false, left));
            return result;
        }

        private void BuildMenu()
        {
            _menu.ShowImageMargin = false;
            _menu.BackColor = Theme.Panel2;
            _menu.ForeColor = Theme.Text;
            _menu.Font = Theme.FontBody;
            _menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());

            ToolStripMenuItem openItem = new ToolStripMenuItem("\u041e\u0442\u043a\u0440\u044b\u0442\u044c \u043d\u0430 MOEX");
            openItem.Click += delegate
            {
                if (_contextBond != null)
                {
                    OnOpenBond(_contextBond);
                }
            };
            _menu.Items.Add(openItem);

            ToolStripMenuItem copyIsin = new ToolStripMenuItem("\u0421\u043a\u043e\u043f\u0438\u0440\u043e\u0432\u0430\u0442\u044c ISIN");
            copyIsin.Click += delegate
            {
                if (_contextBond != null && !string.IsNullOrEmpty(_contextBond.Isin))
                {
                    Clipboard.SetText(_contextBond.Isin);
                }
            };
            _menu.Items.Add(copyIsin);

            ToolStripMenuItem copyName = new ToolStripMenuItem("\u0421\u043a\u043e\u043f\u0438\u0440\u043e\u0432\u0430\u0442\u044c \u043d\u0430\u0437\u0432\u0430\u043d\u0438\u0435");
            copyName.Click += delegate
            {
                if (_contextBond != null)
                {
                    Clipboard.SetText(_contextBond.ShortName);
                }
            };
            _menu.Items.Add(copyName);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem copyRow = new ToolStripMenuItem("\u0421\u043a\u043e\u043f\u0438\u0440\u043e\u0432\u0430\u0442\u044c \u0441\u0442\u0440\u043e\u043a\u0443");
            copyRow.Click += delegate { CopySelectedRow(); };
            _menu.Items.Add(copyRow);

            _menu.Opening += delegate
            {
                if (_grid.CurrentRow != null)
                {
                    _contextBond = GetBondForRow(_grid.CurrentRow.Index);
                }
                else
                {
                    _contextBond = null;
                }
            };

            _grid.ContextMenuStrip = _menu;
        }

        private void RatingRange_Changed(object sender, EventArgs e)
        {
            _ratingRangeCaption.Text = "\u0420\u0435\u0439\u0442\u0438\u043d\u0433: " + _ratingRange.RangeText;
            FilterChanged(sender, e);
        }

        private void FilterChanged(object sender, EventArgs e)
        {
            _filterTimer.Stop();
            _filterTimer.Start();
        }

        private void FilterChangedImmediate(object sender, EventArgs e)
        {
            _filterTimer.Stop();
            ApplyFilters();
        }

        private void FilterTimer_Tick(object sender, EventArgs e)
        {
            _filterTimer.Stop();
            ApplyFilters();
        }

        public void SetBonds(List<Bond> bonds)
        {
            _all = bonds == null ? new List<Bond>() : bonds;
            BondAnalyzer.Score(_all, _section);
            BondAnalyzer.AssignRatings(_all, _section);

            _bySecId.Clear();
            _lastDataTime = null;
            for (int i = 0; i < _all.Count; i++)
            {
                Bond bond = _all[i];
                if (!string.IsNullOrEmpty(bond.SecId))
                {
                    _bySecId[bond.SecId] = bond;
                }
                if (bond.SysTime.HasValue &&
                    (!_lastDataTime.HasValue || bond.SysTime.Value > _lastDataTime.Value))
                {
                    _lastDataTime = bond.SysTime.Value;
                }
            }

            _cacheTime = null;
            _loading = false;
            _loadingLabel.Visible = false;
            _grid.Visible = true;
            HideError();
            ApplyFilters();
            OnCountsChanged();
        }

        public void SetCacheInfo(DateTime timestamp)
        {
            _cacheTime = timestamp;
            UpdateFooter();
        }

        public void SetLoading(bool loading)
        {
            _loading = loading;
            if (loading)
            {
                if (_all.Count == 0)
                {
                    _grid.Visible = false;
                    _emptyLabel.Visible = false;
                    _loadingLabel.Visible = true;
                    _loadingLabel.BringToFront();
                }
                else
                {
                    _loadingLabel.Visible = false;
                    _grid.Visible = true;
                }
            }
            else
            {
                _loadingLabel.Visible = false;
                _grid.Visible = true;
            }
            UpdateFooter();
        }

        public void ShowError(string message)
        {
            _loading = false;
            _loadingLabel.Visible = false;
            _errorPanel.Visible = true;
            _errorLabel.Text = "\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u043e\u0431\u043d\u043e\u0432\u0438\u0442\u044c \u0434\u0430\u043d\u043d\u044b\u0435: " + Shorten(message, 240);
            _errorLabel.Tag = message;
            if (_all.Count == 0)
            {
                _grid.Visible = false;
                _emptyLabel.Text = "\u0414\u0430\u043d\u043d\u044b\u0435 \u043d\u0435 \u0437\u0430\u0433\u0440\u0443\u0436\u0435\u043d\u044b. \u041f\u0440\u043e\u0432\u0435\u0440\u044c\u0442\u0435 \u043f\u043e\u0434\u043a\u043b\u044e\u0447\u0435\u043d\u0438\u0435 \u0438 \u043d\u0430\u0436\u043c\u0438\u0442\u0435 \u00ab\u041f\u043e\u0432\u0442\u043e\u0440\u0438\u0442\u044c\u00bb.";
                _emptyLabel.Visible = true;
                _emptyLabel.BringToFront();
            }
            UpdateFooter();
        }

        public void HideError()
        {
            _errorPanel.Visible = false;
        }

        public void FocusSearch()
        {
            _search.Focus();
            _search.SelectAll();
        }

        public void ExportCsv()
        {
            if (_table == null || _table.Rows.Count == 0)
            {
                MessageBox.Show(this, "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445 \u0434\u043b\u044f \u044d\u043a\u0441\u043f\u043e\u0440\u0442\u0430.", "\u042d\u043a\u0441\u043f\u043e\u0440\u0442", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*";
                dialog.Title = "\u042d\u043a\u0441\u043f\u043e\u0440\u0442 \u043a\u043e\u0442\u0438\u0440\u043e\u0432\u043e\u043a";
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                dialog.FileName = (_section == BondSection.Ofz ? "ofz" : "corporate") +
                                  "_" + DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture) + ".csv";

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    using (StreamWriter writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                    {
                        List<DataGridViewColumn> columns = new List<DataGridViewColumn>();
                        for (int i = 0; i < _grid.Columns.Count; i++)
                        {
                            DataGridViewColumn column = _grid.Columns[i];
                            if (column.Visible && column.Name != "secid")
                            {
                                columns.Add(column);
                            }
                        }

                        for (int i = 0; i < columns.Count; i++)
                        {
                            if (i > 0)
                            {
                                writer.Write(';');
                            }
                            writer.Write(EscapeCsv(columns[i].HeaderText));
                        }
                        writer.WriteLine();

                        for (int r = 0; r < _grid.Rows.Count; r++)
                        {
                            DataGridViewRow row = _grid.Rows[r];
                            for (int c = 0; c < columns.Count; c++)
                            {
                                if (c > 0)
                                {
                                    writer.Write(';');
                                }
                                object formatted = row.Cells[columns[c].Index].FormattedValue;
                                writer.Write(EscapeCsv(Convert.ToString(formatted, Theme.Ru)));
                            }
                            writer.WriteLine();
                        }
                    }

                    MessageBox.Show(
                        this,
                        "\u042d\u043a\u0441\u043f\u043e\u0440\u0442\u0438\u0440\u043e\u0432\u0430\u043d\u043e \u0441\u0442\u0440\u043e\u043a: " + _grid.Rows.Count.ToString("N0", Theme.Ru),
                        "\u042d\u043a\u0441\u043f\u043e\u0440\u0442",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u0441\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u044c \u0444\u0430\u0439\u043b:\n" + ex.Message, "\u041e\u0448\u0438\u0431\u043a\u0430", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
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

        private void ResetFilters()
        {
            _filterTimer.Stop();
            _search.Text = string.Empty;
            _yieldFrom.Text = string.Empty;
            _yieldTo.Text = string.Empty;
            _durationMax.Text = string.Empty;
            _volumeMin.Text = string.Empty;
            _listLevel.SelectedIndex = 0;
            _currency.SelectedIndex = 0;
            _type.SelectedIndex = 0;
            _ratingFilter.SelectedIndex = 0;
            _ratingRange.Reset();
            _onlyTop.Checked = false;
            _onlyTraded.Checked = true;
            _onlyAmort.Checked = false;
            _onlyOffer.Checked = false;
            _filterTimer.Stop();
            ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (_loading && _all.Count == 0)
            {
                return;
            }

            string selectedSecId = GetSelectedSecId();
            DataTable oldTable = _table;

            List<Bond> visible = new List<Bond>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (Matches(_all[i], true))
                {
                    visible.Add(_all[i]);
                }
            }
            _topInfo = BondAnalyzer.SelectTop(_all, visible, _section);

            _grid.SuspendLayout();
            _table = BuildTable();
            _grid.DataSource = _table.DefaultView;
            ApplySort();
            UpdateVerticalScrollBar();
            UpdateHorizontalScrollBar();
            _grid.ResumeLayout();

            RestoreSelection(selectedSecId);
            UpdateEmptyState();
            UpdateFooter();

            if (oldTable != null)
            {
                oldTable.Dispose();
            }
        }

        private DataTable BuildTable()
        {
            DataTable table = new DataTable();
            table.Locale = CultureInfo.InvariantCulture;
            for (int i = 0; i < _columnSpecs.Count; i++)
            {
                ColumnSpec spec = _columnSpecs[i];
                DataColumn column = new DataColumn(spec.Name, spec.Type);
                column.AllowDBNull = true;
                table.Columns.Add(column);
            }

            table.BeginLoadData();
            for (int i = 0; i < _all.Count; i++)
            {
                Bond bond = _all[i];
                if (!Matches(bond))
                {
                    continue;
                }

                DataRow row = table.NewRow();
                row["top"] = bond.IsTop ? "\u2605 \u0422\u041e\u041f" : string.Empty;
                row["score"] = bond.Score;
                row["name"] = bond.ShortName;
                row["rating"] = string.IsNullOrEmpty(bond.Rating) ? (object)DBNull.Value : bond.Rating;
                row["ratingrank"] = bond.RatingRank;
                row["isin"] = bond.Isin;
                row["price"] = bond.Price > 0 ? (object)bond.Price : DBNull.Value;
                row["change"] = bond.ChangePercent;
                row["yield"] = bond.Yield > 0 ? (object)bond.Yield : DBNull.Value;
                row["zspread"] = bond.ZSpread != 0 ? (object)bond.ZSpread : DBNull.Value;
                row["duration"] = bond.DurationDays > 0 ? (object)(bond.DurationDays / 365.25) : DBNull.Value;
                row["matdate"] = bond.MatDate.HasValue ? (object)bond.MatDate.Value : DBNull.Value;
                row["offer"] = bond.OfferDate.HasValue ? (object)bond.OfferDate.Value : DBNull.Value;
                row["coupon"] = bond.CouponPercent > 0 ? (object)bond.CouponPercent : DBNull.Value;
                row["nkd"] = bond.AccruedInt;
                row["volume"] = bond.VolumeRub;
                row["trades"] = bond.Trades;
                row["list"] = bond.ListLevel > 0 ? (object)bond.ListLevel : DBNull.Value;
                row["type"] = bond.BondTypeShort;
                row["currency"] = bond.Currency;
                row["fullreturn"] = bond.TotalReturnAnnual != 0 ? (object)bond.TotalReturnAnnual : DBNull.Value;
                row["secid"] = bond.SecId;
                table.Rows.Add(row);
            }
            table.EndLoadData();
            return table;
        }

        private bool Matches(Bond bond)
        {
            return Matches(bond, false);
        }

        private bool Matches(Bond bond, bool ignoreTopFilter)
        {
            string query = _search.Text.Trim();
            if (query.Length > 0)
            {
                string[] tokens = query.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (!ContainsToken(bond, tokens[i]))
                    {
                        return false;
                    }
                }
            }

            double parsed;
            bool yieldFromSet = Theme.TryParseDouble(_yieldFrom.Text, out parsed);
            if (yieldFromSet && (bond.Yield <= 0 || bond.Yield < parsed))
            {
                return false;
            }

            bool yieldToSet = Theme.TryParseDouble(_yieldTo.Text, out parsed);
            if (yieldToSet && (bond.Yield <= 0 || bond.Yield > parsed))
            {
                return false;
            }

            if (Theme.TryParseDouble(_durationMax.Text, out parsed))
            {
                if (bond.DurationDays <= 0 || bond.DurationDays / 365.25 > parsed)
                {
                    return false;
                }
            }

            if (Theme.TryParseDouble(_volumeMin.Text, out parsed))
            {
                if (bond.VolumeRub < parsed * 1000000.0)
                {
                    return false;
                }
            }

            if (_listLevel.SelectedIndex > 0 && bond.ListLevel != _listLevel.SelectedIndex)
            {
                return false;
            }

            if (!ignoreTopFilter && _onlyTop.Checked && !bond.IsTop)
            {
                return false;
            }

            if (_onlyTraded.Checked && !bond.IsTraded)
            {
                return false;
            }

            if (_section == BondSection.Corporate)
            {
                if (_ratingFilter.SelectedIndex > 0)
                {
                    string selected = Convert.ToString(_ratingFilter.SelectedItem);
                    if (!MatchesRating(bond.Rating, selected))
                    {
                        return false;
                    }
                }

                if (!_ratingRange.Includes(bond.RatingRank))
                {
                    return false;
                }

                if (_currency.SelectedIndex > 0 &&
                    !string.Equals(bond.Currency, Convert.ToString(_currency.SelectedItem), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (_type.SelectedIndex > 0 &&
                    !string.Equals(bond.BondTypeShort, Convert.ToString(_type.SelectedItem), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (_onlyAmort.Checked && !bond.IsAmortizing)
                {
                    return false;
                }

                if (_onlyOffer.Checked && !bond.HasOffer)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool MatchesRating(string rating, string selected)
        {
            string value = RatingScale.Normalize(rating);
            if (string.Equals(selected, "\u0431\u0435\u0437 \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u0430", StringComparison.Ordinal))
            {
                return value.Length == 0;
            }
            if (value.Length == 0)
            {
                return false;
            }

            string target = RatingScale.Normalize(selected);
            return target.Length > 0 && string.Equals(value, target, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsToken(Bond bond, string token)
        {
            if (Contains(bond.ShortName, token)) return true;
            if (Contains(bond.SecName, token)) return true;
            if (Contains(bond.Isin, token)) return true;
            if (Contains(bond.SecId, token)) return true;
            if (Contains(bond.RegNumber, token)) return true;
            if (Contains(bond.BondTypeFull, token)) return true;
            if (Contains(bond.BondSubType, token)) return true;
            if (Contains(bond.Rating, token)) return true;
            return false;
        }

        private static bool Contains(string source, string token)
        {
            return !string.IsNullOrEmpty(source) &&
                   source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ApplySort()
        {
            if (_table == null || string.IsNullOrEmpty(_sortColumn))
            {
                return;
            }

            string sortColumn = string.Equals(_sortColumn, "rating", StringComparison.Ordinal)
                ? "ratingrank"
                : _sortColumn;
            if (!_table.Columns.Contains(sortColumn))
            {
                return;
            }

            try
            {
                string direction = _sortDirection == ListSortDirection.Ascending ? "ASC" : "DESC";
                _table.DefaultView.Sort = "[" + sortColumn + "] " + direction;
            }
            catch
            {
            }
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
            if (value < 0 || value >= _grid.RowCount)
            {
                return;
            }
            if (_grid.FirstDisplayedScrollingRowIndex == value)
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
            if (_horizontalScroll == null || _gridCard == null)
            {
                return;
            }

            int reserved = _verticalScroll != null && _verticalScroll.Visible ? _verticalScroll.Width : 0;
            int width = Math.Max(1, _gridCard.ClientSize.Width - reserved - 2);
            int top = Math.Max(1, _gridCard.ClientSize.Height - 13);
            _horizontalScroll.SetBounds(1, top, width, 12);
        }

        private void UpdateHorizontalScrollBar()
        {
            if (_horizontalScroll == null || _grid == null)
            {
                return;
            }

            LayoutHorizontalScroll();
            if (_updatingScroll)
            {
                return;
            }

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

        private void UpdateEmptyState()
        {
            bool empty = _table == null || _table.Rows.Count == 0;
            if (_loading && _all.Count == 0)
            {
                _emptyLabel.Visible = false;
                _loadingLabel.Visible = true;
                _loadingLabel.BringToFront();
                _grid.Visible = false;
                return;
            }

            _loadingLabel.Visible = false;
            _grid.Visible = true;
            if (empty)
            {
                _emptyLabel.Text = _all.Count == 0
                    ? "\u041d\u0435\u0442 \u0434\u0430\u043d\u043d\u044b\u0445. \u041d\u0430\u0436\u043c\u0438\u0442\u0435 \u00ab\u041e\u0431\u043d\u043e\u0432\u0438\u0442\u044c\u00bb."
                    : "\u041d\u0438\u0447\u0435\u0433\u043e \u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d\u043e. \u0418\u0437\u043c\u0435\u043d\u0438\u0442\u0435 \u0444\u0438\u043b\u044c\u0442\u0440\u044b.";
                _emptyLabel.Visible = true;
                _emptyLabel.BringToFront();
            }
            else
            {
                _emptyLabel.Visible = false;
            }
        }

        private void UpdateFooter()
        {
            int total = _all == null ? 0 : _all.Count;
            int visible = _table == null ? 0 : _table.Rows.Count;
            int top = TopCount;

            double yieldSum = 0;
            int yieldCount = 0;
            double durationSum = 0;
            int durationCount = 0;

            if (_table != null)
            {
                for (int i = 0; i < _table.Rows.Count; i++)
                {
                    DataRow row = _table.Rows[i];
                    if (row["yield"] != DBNull.Value)
                    {
                        yieldSum += Convert.ToDouble(row["yield"], CultureInfo.InvariantCulture);
                        yieldCount++;
                    }
                    if (row["duration"] != DBNull.Value)
                    {
                        durationSum += Convert.ToDouble(row["duration"], CultureInfo.InvariantCulture);
                        durationCount++;
                    }
                }
            }

            string avgYield = yieldCount > 0
                ? (yieldSum / yieldCount).ToString("N2", Theme.Ru) + "%"
                : "\u2014";
            string avgDuration = durationCount > 0
                ? (durationSum / durationCount).ToString("N1", Theme.Ru) + " \u0433."
                : "\u2014";
            string dataTime = _lastDataTime.HasValue
                ? _lastDataTime.Value.ToString("HH:mm:ss", Theme.Ru)
                : "\u2014";

            string text = string.Format(
                Theme.Ru,
                "\u041f\u043e\u043a\u0430\u0437\u0430\u043d\u043e {0:N0} \u0438\u0437 {1:N0} \u00b7 \u0422\u041e\u041f: {2} \u00b7 \u0421\u0440. \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: {3} \u00b7 \u0421\u0440. \u0434\u044e\u0440\u0430\u0446\u0438\u044f: {4} \u00b7 \u0434\u0430\u043d\u043d\u044b\u0435 \u043d\u0430 {5}",
                visible,
                total,
                top,
                avgYield,
                avgDuration,
                dataTime);

            if (_cacheTime.HasValue)
            {
                text += " \u00b7 \u043a\u044d\u0448 \u043e\u0442 " + _cacheTime.Value.ToString("dd.MM HH:mm", Theme.Ru);
            }
            if (_loading)
            {
                text = "\u041e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u0435... \u00b7 " + text;
            }
            if (_errorPanel.Visible)
            {
                text += " \u00b7 \u043e\u0448\u0438\u0431\u043a\u0430 \u043e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u044f";
            }

            _footerLabel.Text = text;
        }

        private string GetSelectedSecId()
        {
            if (_grid.CurrentRow == null)
            {
                return null;
            }
            DataRowView row = _grid.CurrentRow.DataBoundItem as DataRowView;
            if (row == null)
            {
                return null;
            }
            return Convert.ToString(row["secid"]);
        }

        public int GetTopRank(Bond bond)
        {
            if (bond == null || !bond.IsTop)
            {
                return 0;
            }

            List<Bond> tops = new List<Bond>();
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].IsTop)
                {
                    tops.Add(_all[i]);
                }
            }
            BondAnalyzer.SortTopForDisplay(tops);
            for (int i = 0; i < tops.Count; i++)
            {
                if (ReferenceEquals(tops[i], bond) ||
                    string.Equals(tops[i].SecId, bond.SecId, StringComparison.OrdinalIgnoreCase))
                {
                    return i + 1;
                }
            }
            return 0;
        }

        private void RestoreSelection(string secId)
        {
            if (string.IsNullOrEmpty(secId) || _table == null)
            {
                return;
            }

            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                DataRowView row = _grid.Rows[i].DataBoundItem as DataRowView;
                if (row != null && string.Equals(Convert.ToString(row["secid"]), secId, StringComparison.OrdinalIgnoreCase))
                {
                    _grid.ClearSelection();
                    _grid.Rows[i].Selected = true;
                    return;
                }
            }
        }

        private Bond GetBondForRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count)
            {
                return null;
            }
            DataRowView row = _grid.Rows[rowIndex].DataBoundItem as DataRowView;
            if (row == null)
            {
                return null;
            }
            string secId = Convert.ToString(row["secid"]);
            Bond bond;
            if (_bySecId.TryGetValue(secId, out bond))
            {
                return bond;
            }
            return null;
        }

        private void Grid_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0)
            {
                return;
            }
            DataGridViewColumn column = _grid.Columns[e.ColumnIndex];
            if (column.Name == "secid")
            {
                return;
            }

            if (string.Equals(_sortColumn, column.Name, StringComparison.Ordinal))
            {
                _sortDirection = _sortDirection == ListSortDirection.Ascending
                    ? ListSortDirection.Descending
                    : ListSortDirection.Ascending;
            }
            else
            {
                _sortColumn = column.Name;
                _sortDirection = ListSortDirection.Ascending;
            }

            ApplySort();
            _grid.Invalidate();
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            DataRowView row = _grid.Rows[e.RowIndex].DataBoundItem as DataRowView;
            if (row == null)
            {
                return;
            }

            string column = _grid.Columns[e.ColumnIndex].Name;
            object value = row[column];

            if (column == "top")
            {
                e.Value = value == DBNull.Value ? string.Empty : Convert.ToString(value);
                e.FormattingApplied = true;
                e.CellStyle.ForeColor = Theme.Gold;
                e.CellStyle.SelectionForeColor = Theme.Gold;
                e.CellStyle.Font = Theme.FontGridBold;
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                return;
            }

            if (column == "score")
            {
                double score = value == DBNull.Value ? 0 : Convert.ToDouble(value, CultureInfo.InvariantCulture);
                e.Value = score.ToString("N1", Theme.Ru);
                e.FormattingApplied = true;
                e.CellStyle.Font = Theme.FontScore;
                e.CellStyle.ForeColor = ScoreColor(score);
                e.CellStyle.SelectionForeColor = Theme.Text;
                return;
            }

            if (column == "name")
            {
                e.CellStyle.Font = Theme.FontGridBold;
                e.CellStyle.ForeColor = Theme.Text;
                return;
            }

            if (column == "rating")
            {
                Bond bond = GetBondForRow(e.RowIndex);
                string rating = value == DBNull.Value ? string.Empty : Convert.ToString(value);
                if (string.IsNullOrEmpty(rating))
                {
                    e.Value = "\u2014";
                    e.CellStyle.ForeColor = Theme.Muted2;
                    e.CellStyle.Font = Theme.FontGrid;
                }
                else
                {
                    bool estimated = bond != null && bond.RatingIsEstimated;
                    e.Value = estimated ? "\u2248" + rating : rating;
                    e.CellStyle.ForeColor = RatingColor(rating, estimated);
                    e.CellStyle.Font = Theme.FontGridBold;
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "price")
            {
                e.Value = value == DBNull.Value ? "\u2014" : Theme.FormatPrice(Convert.ToDouble(value, CultureInfo.InvariantCulture));
                e.FormattingApplied = true;
                return;
            }

            if (column == "change")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                }
                else
                {
                    double change = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    e.Value = Theme.FormatChange(change);
                    e.CellStyle.ForeColor = change > 0 ? Theme.Green : (change < 0 ? Theme.Red : Theme.Muted);
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "yield")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                }
                else
                {
                    double yield = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    e.Value = yield.ToString("N2", Theme.Ru) + "%";
                    e.CellStyle.ForeColor = yield > 60 ? Theme.Red : (yield > 40 ? Theme.Orange : Theme.Green);
                    e.CellStyle.Font = Theme.FontGridBold;
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "fullreturn")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                    e.CellStyle.ForeColor = Theme.Muted2;
                }
                else
                {
                    double fullReturn = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    e.Value = fullReturn.ToString("N2", Theme.Ru) + "%";
                    e.CellStyle.ForeColor = fullReturn > 25
                        ? Theme.Green
                        : (fullReturn > 0 ? Theme.Text : Theme.Red);
                    e.CellStyle.Font = Theme.FontGridBold;
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "zspread")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                }
                else
                {
                    double z = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    e.Value = z.ToString("N2", Theme.Ru) + "%";
                    e.CellStyle.ForeColor = z > 60 ? Theme.Red : (z > 30 ? Theme.Orange : Theme.Muted);
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "duration")
            {
                e.Value = value == DBNull.Value
                    ? "\u2014"
                    : Theme.FormatDurationYears(Convert.ToDouble(value, CultureInfo.InvariantCulture));
                e.FormattingApplied = true;
                return;
            }

            if (column == "matdate" || column == "offer")
            {
                e.Value = value == DBNull.Value
                    ? "\u2014"
                    : Convert.ToDateTime(value, CultureInfo.InvariantCulture).ToString("dd.MM.yyyy", Theme.Ru);
                e.FormattingApplied = true;
                return;
            }

            if (column == "coupon")
            {
                e.Value = value == DBNull.Value
                    ? "\u2014"
                    : Convert.ToDouble(value, CultureInfo.InvariantCulture).ToString("N2", Theme.Ru) + "%";
                e.FormattingApplied = true;
                return;
            }

            if (column == "nkd")
            {
                Bond bond = GetBondForRow(e.RowIndex);
                double nkd = value == DBNull.Value ? 0 : Convert.ToDouble(value, CultureInfo.InvariantCulture);
                string currency = bond == null ? "RUB" : bond.Currency;
                string suffix = currency == "RUB" ? "\u00a0\u20bd" : " " + currency;
                e.Value = nkd.ToString("N2", Theme.Ru) + suffix;
                e.FormattingApplied = true;
                return;
            }

            if (column == "volume")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                }
                else
                {
                    double volume = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    e.Value = volume > 0 ? Theme.FormatCompactMoney(volume) + "\u00a0\u20bd" : "\u2014";
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "trades")
            {
                int trades = value == DBNull.Value ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
                e.Value = trades.ToString("N0", Theme.Ru);
                e.FormattingApplied = true;
                if (trades == 0)
                {
                    e.CellStyle.ForeColor = Theme.Muted2;
                }
                return;
            }

            if (column == "list")
            {
                if (value == DBNull.Value)
                {
                    e.Value = "\u2014";
                    e.CellStyle.ForeColor = Theme.Muted;
                }
                else
                {
                    int level = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    e.Value = level.ToString(CultureInfo.InvariantCulture);
                    e.CellStyle.ForeColor = level == 1 ? Theme.Gold : Theme.Muted;
                }
                e.FormattingApplied = true;
                return;
            }

            if (column == "type")
            {
                e.Value = value == DBNull.Value ? string.Empty : Convert.ToString(value);
                e.FormattingApplied = true;
                return;
            }

            if (column == "currency")
            {
                e.Value = value == DBNull.Value ? "RUB" : Convert.ToString(value);
                e.FormattingApplied = true;
                return;
            }
        }

        private static Color RatingColor(string rating, bool estimated)
        {
            Color color;
            if (rating.StartsWith("AAA", StringComparison.Ordinal) ||
                rating.StartsWith("AA", StringComparison.Ordinal))
            {
                color = Theme.Green;
            }
            else if (rating.StartsWith("A", StringComparison.Ordinal))
            {
                color = Theme.Accent;
            }
            else if (rating.StartsWith("BBB", StringComparison.Ordinal))
            {
                color = Color.FromArgb(120, 190, 255);
            }
            else if (rating.StartsWith("BB", StringComparison.Ordinal))
            {
                color = Theme.Orange;
            }
            else if (rating.StartsWith("B", StringComparison.Ordinal))
            {
                color = Color.FromArgb(235, 140, 80);
            }
            else
            {
                color = Theme.Red;
            }

            return estimated ? Color.FromArgb(165, color) : color;
        }

        private static Color ScoreColor(double score)
        {
            if (score >= 75)
            {
                return Theme.Green;
            }
            if (score >= 50)
            {
                return Theme.Accent;
            }
            if (score >= 25)
            {
                return Theme.Orange;
            }
            return Theme.Muted;
        }

        private void Grid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex == -1 && e.ColumnIndex >= 0)
            {
                DataGridViewColumn column = _grid.Columns[e.ColumnIndex];
                using (SolidBrush background = new SolidBrush(Theme.Panel2))
                {
                    e.Graphics.FillRectangle(background, e.CellBounds);
                }
                using (Pen border = new Pen(Theme.BorderSoft))
                {
                    e.Graphics.DrawLine(
                        border,
                        e.CellBounds.Left,
                        e.CellBounds.Bottom - 1,
                        e.CellBounds.Right,
                        e.CellBounds.Bottom - 1);
                }

                bool sortedColumn = string.Equals(_sortColumn, column.Name, StringComparison.Ordinal);
                int rightReserve = sortedColumn ? 24 : 10;
                Rectangle textRect = new Rectangle(
                    e.CellBounds.Left + 8,
                    e.CellBounds.Top,
                    Math.Max(0, e.CellBounds.Width - 8 - rightReserve),
                    e.CellBounds.Height);

                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
                if (column.HeaderCell.Style.Alignment == DataGridViewContentAlignment.MiddleRight)
                {
                    flags |= TextFormatFlags.Right;
                }
                else if (column.HeaderCell.Style.Alignment == DataGridViewContentAlignment.MiddleCenter)
                {
                    flags |= TextFormatFlags.HorizontalCenter;
                }
                else
                {
                    flags |= TextFormatFlags.Left;
                }

                Color fore = column.Name == "top" ? Theme.Gold : Theme.Muted;
                TextRenderer.DrawText(
                    e.Graphics,
                    column.HeaderText,
                    Theme.FontGridHeader,
                    textRect,
                    fore,
                    flags);

                if (string.Equals(_sortColumn, column.Name, StringComparison.Ordinal))
                {
                    int cx = e.CellBounds.Right - 12;
                    int cy = e.CellBounds.Top + e.CellBounds.Height / 2;
                    Point[] points;
                    if (_sortDirection == ListSortDirection.Ascending)
                    {
                        points = new Point[] { new Point(cx - 4, cy + 2), new Point(cx + 4, cy + 2), new Point(cx, cy - 3) };
                    }
                    else
                    {
                        points = new Point[] { new Point(cx - 4, cy - 2), new Point(cx + 4, cy - 2), new Point(cx, cy + 3) };
                    }
                    using (SolidBrush arrow = new SolidBrush(Theme.Accent))
                    {
                        e.Graphics.FillPolygon(arrow, points);
                    }
                }

                e.Handled = true;
                return;
            }

            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 &&
                string.Equals(_grid.Columns[e.ColumnIndex].Name, "score", StringComparison.Ordinal))
            {
                e.PaintBackground(e.CellBounds, true);

                DataRowView row = _grid.Rows[e.RowIndex].DataBoundItem as DataRowView;
                double score = 0;
                if (row != null && row["score"] != DBNull.Value)
                {
                    score = Convert.ToDouble(row["score"], CultureInfo.InvariantCulture);
                }

                int innerWidth = Math.Max(0, e.CellBounds.Width - 8);
                int barWidth = (int)(innerWidth * Math.Min(100.0, Math.Max(0.0, score)) / 100.0);
                if (barWidth > 0)
                {
                    Rectangle bar = new Rectangle(
                        e.CellBounds.Left + 4,
                        e.CellBounds.Top + 8,
                        barWidth,
                        Math.Max(1, e.CellBounds.Height - 16));
                    Color barColor = ScoreColor(score);
                    using (GraphicsPath path = Theme.RoundedPath(bar, 3))
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(52, barColor)))
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        e.Graphics.FillPath(brush, path);
                    }
                }

                string text = score.ToString("N1", Theme.Ru);
                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    Theme.FontScore,
                    e.CellBounds,
                    Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                e.Handled = true;
                return;
            }
        }

        private void Grid_RowPostPaint(object sender, DataGridViewRowPostPaintEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }
            DataRowView row = _grid.Rows[e.RowIndex].DataBoundItem as DataRowView;
            if (row == null)
            {
                return;
            }
            string top = Convert.ToString(row["top"]);
            if (string.IsNullOrEmpty(top))
            {
                return;
            }

            using (Pen pen = new Pen(Theme.Gold, 2f))
            {
                e.Graphics.DrawLine(
                    pen,
                    e.RowBounds.Left,
                    e.RowBounds.Top + 2,
                    e.RowBounds.Left,
                    e.RowBounds.Bottom - 2);
            }
        }

        private void Grid_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }
            Bond bond = GetBondForRow(e.RowIndex);
            if (bond == null)
            {
                return;
            }

            string column = _grid.Columns[e.ColumnIndex].Name;
            if (column == "top" || column == "score")
            {
                e.ToolTipText = BuildTooltip(bond, true);
            }
            else if (column == "yield")
            {
                string text = "\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: " + Theme.FormatPercent(bond.Yield, 2);
                if (!string.IsNullOrEmpty(bond.YieldNote))
                {
                    text += " (" + bond.YieldNote + ")";
                }
                e.ToolTipText = text;
            }
            else if (column == "rating")
            {
                if (string.IsNullOrEmpty(bond.Rating))
                {
                    e.ToolTipText = "\u041a\u0440\u0435\u0434\u0438\u0442\u043d\u044b\u0439 \u0440\u0435\u0439\u0442\u0438\u043d\u0433 \u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d.";
                }
                else if (bond.RatingIsEstimated)
                {
                    e.ToolTipText = "\u2248" + bond.Rating + " \u2014 \u0440\u0430\u0441\u0447\u0451\u0442\u043d\u0430\u044f \u043e\u0446\u0435\u043d\u043a\u0430.\n" +
                                    bond.RatingNote + "\n" +
                                    "\u041d\u0435 \u044f\u0432\u043b\u044f\u0435\u0442\u0441\u044f \u043a\u0440\u0435\u0434\u0438\u0442\u043d\u044b\u043c \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u043e\u043c \u0430\u0433\u0435\u043d\u0442\u0441\u0442\u0432\u0430.";
                }
                else
                {
                    e.ToolTipText = bond.Rating + " \u2014 " + bond.RatingNote;
                }
            }
            else
            {
                e.ToolTipText = BuildTooltip(bond, false);
            }
        }

        private static string BuildTooltip(Bond bond, bool includeScore)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine(bond.ShortName);
            if (!string.IsNullOrEmpty(bond.SecName))
            {
                text.AppendLine(bond.SecName);
            }
            text.Append("ISIN: ").Append(string.IsNullOrEmpty(bond.Isin) ? "\u2014" : bond.Isin);
            text.Append(" \u00b7 ").Append(bond.BoardId);
            text.Append(" \u00b7 \u043b\u0438\u0441\u0442\u0438\u043d\u0433 ").Append(bond.ListLevel > 0 ? bond.ListLevel.ToString(CultureInfo.InvariantCulture) : "\u2014");
            text.AppendLine();

            text.Append("\u0422\u0438\u043f: ").AppendLine(string.IsNullOrEmpty(bond.BondTypeFull) ? "\u2014" : bond.BondTypeFull);
            text.Append("\u041f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u0435: ").Append(Theme.FormatDate(bond.MatDate));
            if (bond.OfferDate.HasValue)
            {
                text.Append(" \u00b7 \u043e\u0444\u0435\u0440\u0442\u0430: ").Append(Theme.FormatDate(bond.OfferDate));
            }
            text.AppendLine();

            text.Append("\u0420\u0435\u0439\u0442\u0438\u043d\u0433: ");
            if (string.IsNullOrEmpty(bond.Rating))
            {
                text.Append("\u2014");
            }
            else
            {
                text.Append(bond.RatingIsEstimated ? "\u2248" + bond.Rating : bond.Rating);
                if (!string.IsNullOrEmpty(bond.RatingNote))
                {
                    text.Append(" \u00b7 ").Append(bond.RatingNote);
                }
            }
            text.AppendLine();

            text.Append("\u041a\u0443\u043f\u043e\u043d: ").Append(Theme.FormatPercent(bond.CouponPercent, 2));
            text.Append(" \u00b7 \u041d\u041a\u0414: ").Append(Theme.FormatMoney(bond.AccruedInt, bond.Currency));
            text.AppendLine();

            text.Append("\u0426\u0435\u043d\u0430: ").Append(Theme.FormatPrice(bond.Price));
            text.Append(" \u00b7 \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: ").Append(Theme.FormatPercent(bond.Yield, 2));
            if (!string.IsNullOrEmpty(bond.YieldNote))
            {
                text.Append(" (").Append(bond.YieldNote).Append(")");
            }
            text.AppendLine();

            text.Append("\u0414\u044e\u0440\u0430\u0446\u0438\u044f: ").Append(Theme.FormatDurationYears(bond.DurationDays / 365.25));
            if (bond.ZSpread != 0)
            {
                text.Append(" \u00b7 Z-\u0441\u043f\u0440\u0435\u0434: ").Append(bond.ZSpread.ToString("N2", Theme.Ru)).Append("%");
            }
            text.AppendLine();

            text.Append("\u041e\u0431\u044a\u0451\u043c: ").Append(bond.VolumeRub > 0 ? Theme.FormatCompactMoney(bond.VolumeRub) + "\u00a0\u20bd" : "\u2014");
            text.Append(" \u00b7 \u0441\u0434\u0435\u043b\u043e\u043a: ").Append(bond.Trades.ToString("N0", Theme.Ru));
            text.AppendLine();

            if (bond.TotalReturnAnnual > 0)
            {
                text.Append("\u0414\u043e\u0445\u043e\u0434 \u0434\u043e \u043f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u044f: ")
                    .Append(BondAnalyzer.Pct(bond.TotalReturnAnnual))
                    .Append(" \u0433\u043e\u0434\u043e\u0432\u044b\u0445 (");
                text.Append(BondAnalyzer.Pct(bond.TotalReturnPercent)).Append(" \u0437\u0430 \u0441\u0440\u043e\u043a)");
                text.AppendLine();
            }

            text.Append("\u041e\u0446\u0435\u043d\u043a\u0430: ").Append(bond.Score.ToString("N1", Theme.Ru)).Append("/100");
            if (bond.IsTop)
            {
                text.Append(" \u00b7 \u2605 \u0422\u041e\u041f");
            }
            text.AppendLine();

            if (bond.IsTop && !string.IsNullOrEmpty(bond.TopReason))
            {
                text.Append("\u041f\u0440\u0438\u0447\u0438\u043d\u0430: ").AppendLine(bond.TopReason);
            }

            if (includeScore && !string.IsNullOrEmpty(bond.ScoreDetails))
            {
                text.AppendLine();
                text.Append(bond.ScoreDetails);
            }

            return text.ToString();
        }

        private void Grid_SelectionChanged(object sender, EventArgs e)
        {
            if (!_grid.ContainsFocus || _grid.CurrentRow == null)
            {
                return;
            }
            Bond bond = GetBondForRow(_grid.CurrentRow.Index);
            if (bond != null)
            {
                OnBondSelected(bond);
            }
        }

        private void Grid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }
            Bond bond = GetBondForRow(e.RowIndex);
            if (bond != null)
            {
                OnBondSelected(bond);
            }
        }

        private void Grid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }
            Bond bond = GetBondForRow(e.RowIndex);
            if (bond != null)
            {
                OnOpenBond(bond);
            }
        }

        private void Grid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                _grid.ClearSelection();
                _grid.Rows[e.RowIndex].Selected = true;
                if (_grid.Columns.Contains("name"))
                {
                    _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells["name"];
                }
            }
        }

        private void CopySelectedRow()
        {
            if (_grid.CurrentRow == null)
            {
                return;
            }

            StringBuilder text = new StringBuilder();
            for (int i = 0; i < _grid.Columns.Count; i++)
            {
                DataGridViewColumn column = _grid.Columns[i];
                if (!column.Visible || column.Name == "secid")
                {
                    continue;
                }
                if (text.Length > 0)
                {
                    text.Append('\t');
                }
                text.Append(Convert.ToString(_grid.CurrentRow.Cells[i].FormattedValue, Theme.Ru));
            }
            Clipboard.SetText(text.ToString());
        }

        private static string Shorten(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            text = text.Replace('\r', ' ').Replace('\n', ' ');
            if (text.Length <= max)
            {
                return text;
            }
            return text.Substring(0, max - 1) + "\u2026";
        }

        private void OnRefreshRequested()
        {
            if (RefreshRequested != null)
            {
                RefreshRequested(this, EventArgs.Empty);
            }
        }

        private void OnCountsChanged()
        {
            if (CountsChanged != null)
            {
                CountsChanged(this, EventArgs.Empty);
            }
        }

        private void OnOpenBond(Bond bond)
        {
            if (OpenBondRequested != null)
            {
                OpenBondRequested(this, CreateEventArgs(bond));
            }
        }

        private void OnBondSelected(Bond bond)
        {
            if (BondSelected != null)
            {
                BondSelected(this, CreateEventArgs(bond));
            }
        }

        private BondEventArgs CreateEventArgs(Bond bond)
        {
            return new BondEventArgs(
                bond,
                GetTopRank(bond),
                _topInfo.SelectedCount,
                _topInfo.MedianYield,
                _topInfo.MedianReturn,
                _topInfo.SafetyLevel);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _filterTimer.Dispose();
                _menu.Dispose();
                if (_table != null)
                {
                    _table.Dispose();
                    _table = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
