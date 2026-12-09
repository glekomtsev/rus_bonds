using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal sealed class MainForm : Form
    {
        private readonly IssClient _client;
        private BondGridPanel _ofzPanel;
        private BondGridPanel _corpPanel;
        private CouponPlannerPanel _couponPanel;
        private BondDetailsPanel _detailsPanel;
        private TabButton _ofzTab;
        private TabButton _corpTab;
        private TabButton _couponTab;
        private readonly Panel _content;
        private ModernButton _refreshButton;
        private Label _statusLabel;
        private Label _subStatusLabel;
        private BondSection _activeSection;
        private bool _loading;

        public MainForm()
        {
            _client = new IssClient();
            _activeSection = BondSection.Ofz;
            _loading = false;

            Text = "MOS Bond Screener \u2014 \u043a\u043e\u0442\u0438\u0440\u043e\u0432\u043a\u0438 \u043e\u0431\u043b\u0438\u0433\u0430\u0446\u0438\u0439 \u041c\u043e\u0441\u0431\u0438\u0440\u0436\u0438";
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            int windowWidth = Math.Min(1560, Math.Max(1000, workArea.Width - 40));
            int windowHeight = Math.Min(940, Math.Max(640, workArea.Height - 40));
            Size = new Size(windowWidth, windowHeight);
            MinimumSize = new Size(1000, 640);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            DoubleBuffered = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            HeaderPanel header = BuildHeader();
            Panel tabStrip = BuildTabStrip();
            _content = BuildContent();
            Panel footer = BuildFooter();

            Controls.Add(_content);
            Controls.Add(footer);
            Controls.Add(tabStrip);
            Controls.Add(header);

            _refreshButton.Click += RefreshButton_Click;
            Shown += MainForm_Shown;
            KeyDown += MainForm_KeyDown;
            FormClosing += MainForm_FormClosing;
        }

        private BondGridPanel ActivePanel
        {
            get
            {
                if (_activeSection == BondSection.Ofz)
                {
                    return _ofzPanel;
                }
                if (_activeSection == BondSection.Corporate)
                {
                    return _corpPanel;
                }
                return null;
            }
        }

        private HeaderPanel BuildHeader()
        {
            HeaderPanel header = new HeaderPanel();
            header.Dock = DockStyle.Top;
            header.Height = 100;
            header.Padding = new Padding(18, 12, 18, 0);

            Panel titlePanel = new Panel();
            titlePanel.Dock = DockStyle.Fill;
            titlePanel.BackColor = Color.Transparent;
            titlePanel.Margin = new Padding(0);

            LogoBox logo = new LogoBox();
            logo.Location = new Point(0, 4);
            logo.Size = new Size(46, 46);
            logo.Anchor = AnchorStyles.Left | AnchorStyles.Top;

            Label subtitle = new Label();
            subtitle.Text = "\u041a\u043e\u0442\u0438\u0440\u043e\u0432\u043a\u0438 \u041e\u0424\u0417 \u0438 \u043a\u043e\u0440\u043f\u043e\u0440\u0430\u0442\u0438\u0432\u043d\u044b\u0445 \u043e\u0431\u043b\u0438\u0433\u0430\u0446\u0438\u0439 \u00b7 \u041c\u043e\u0441\u043a\u043e\u0432\u0441\u043a\u0430\u044f \u0411\u0438\u0440\u0436\u0430 (ISS)";
            subtitle.Location = new Point(60, 38);
            subtitle.Size = new Size(400, 22);
            subtitle.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            subtitle.ForeColor = Theme.Muted;
            subtitle.Font = Theme.FontSmall;
            subtitle.AutoSize = false;
            subtitle.TextAlign = ContentAlignment.MiddleLeft;
            subtitle.BackColor = Color.Transparent;

            Label title = new Label();
            title.Text = "MOS BOND SCREENER";
            title.Location = new Point(60, 0);
            title.Size = new Size(400, 38);
            title.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            title.ForeColor = Theme.Text;
            title.Font = Theme.FontTitle;
            title.AutoSize = false;
            title.TextAlign = ContentAlignment.MiddleLeft;
            title.BackColor = Color.Transparent;

            titlePanel.Controls.Add(logo);
            titlePanel.Controls.Add(subtitle);
            titlePanel.Controls.Add(title);
            titlePanel.Resize += delegate
            {
                int available = Math.Max(0, titlePanel.ClientSize.Width - 60);
                title.Width = available;
                subtitle.Width = available;
            };

            Panel actions = new Panel();
            actions.Dock = DockStyle.Right;
            actions.Width = 360;
            actions.BackColor = Color.Transparent;
            actions.Margin = new Padding(0);

            _statusLabel = new Label();
            _statusLabel.Dock = DockStyle.Top;
            _statusLabel.Height = 18;
            _statusLabel.TextAlign = ContentAlignment.MiddleRight;
            _statusLabel.ForeColor = Theme.Text;
            _statusLabel.Font = Theme.FontSmallBold;
            _statusLabel.BackColor = Color.Transparent;
            _statusLabel.Text = "\u0417\u0430\u0433\u0440\u0443\u0437\u043a\u0430 \u0434\u0430\u043d\u043d\u044b\u0445...";

            _subStatusLabel = new Label();
            _subStatusLabel.Dock = DockStyle.Top;
            _subStatusLabel.Height = 17;
            _subStatusLabel.TextAlign = ContentAlignment.MiddleRight;
            _subStatusLabel.ForeColor = Theme.Muted2;
            _subStatusLabel.Font = Theme.FontSmall;
            _subStatusLabel.BackColor = Color.Transparent;
            _subStatusLabel.Text = "ISS MOEX";

            _refreshButton = new ModernButton();
            _refreshButton.Text = "\u041e\u0431\u043d\u043e\u0432\u0438\u0442\u044c";
            _refreshButton.Kind = ModernButtonKind.Primary;
            _refreshButton.Size = new Size(132, 32);
            _refreshButton.Location = new Point(228, 40);
            _refreshButton.Anchor = AnchorStyles.Right | AnchorStyles.Top;

            actions.Controls.Add(_statusLabel);
            actions.Controls.Add(_subStatusLabel);
            actions.Controls.Add(_refreshButton);
            actions.Resize += delegate
            {
                _refreshButton.Location = new Point(
                    Math.Max(0, actions.ClientSize.Width - _refreshButton.Width),
                    40);
            };

            Panel accent = new Panel();
            accent.Dock = DockStyle.Bottom;
            accent.Height = 2;
            accent.BackColor = Theme.Accent;

            header.Controls.Add(titlePanel);
            header.Controls.Add(actions);
            header.Controls.Add(accent);
            return header;
        }

        private Panel BuildTabStrip()
        {
            Panel strip = new Panel();
            strip.Dock = DockStyle.Top;
            strip.Height = 54;
            strip.BackColor = Theme.Bg;
            strip.Padding = new Padding(18, 8, 18, 0);

            _ofzTab = new TabButton();
            _ofzTab.Title = "\u041e\u0424\u0417";
            _ofzTab.Count = 0;
            _ofzTab.Selected = true;
            _ofzTab.Location = new Point(18, 8);
            _ofzTab.Size = new Size(170, 40);
            _ofzTab.Click += delegate { SetActiveSection(BondSection.Ofz); };

            _corpTab = new TabButton();
            _corpTab.Title = "\u041a\u043e\u0440\u043f\u043e\u0440\u0430\u0442\u0438\u0432\u043d\u044b\u0435";
            _corpTab.Count = 0;
            _corpTab.Selected = false;
            _corpTab.Location = new Point(196, 8);
            _corpTab.Size = new Size(210, 40);
            _corpTab.Click += delegate { SetActiveSection(BondSection.Corporate); };

            _couponTab = new TabButton();
            _couponTab.Title = "\u041a\u0443\u043f\u043e\u043d\u044b";
            _couponTab.Count = 0;
            _couponTab.Selected = false;
            _couponTab.Location = new Point(414, 8);
            _couponTab.Size = new Size(170, 40);
            _couponTab.Click += delegate { SetActiveSection(BondSection.Coupons); };

            Label dataHint = new Label();
            dataHint.Text = "\u0414\u0430\u043d\u043d\u044b\u0435 MOEX ISS \u00b7 \u0437\u0430\u0434\u0435\u0440\u0436\u043a\u0430 \u0434\u043e 15 \u043c\u0438\u043d";
            dataHint.ForeColor = Theme.Muted2;
            dataHint.Font = Theme.FontSmall;
            dataHint.AutoSize = true;
            dataHint.BackColor = Color.Transparent;
            dataHint.Location = new Point(900, 20);

            Panel line = new Panel();
            line.Dock = DockStyle.Bottom;
            line.Height = 1;
            line.BackColor = Theme.BorderSoft;

            strip.Controls.Add(_ofzTab);
            strip.Controls.Add(_corpTab);
            strip.Controls.Add(_couponTab);
            strip.Controls.Add(dataHint);
            strip.Controls.Add(line);

            strip.Resize += delegate
            {
                dataHint.Location = new Point(
                    Math.Max(600, strip.ClientSize.Width - dataHint.Width - 18),
                    20);
            };

            return strip;
        }

        private Panel BuildContent()
        {
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Bg;

            _ofzPanel = new BondGridPanel(BondSection.Ofz);
            _ofzPanel.Dock = DockStyle.Fill;
            _ofzPanel.RefreshRequested += Panel_RefreshRequested;
            _ofzPanel.CountsChanged += Panel_CountsChanged;
            _ofzPanel.OpenBondRequested += Panel_OpenBondRequested;

            _corpPanel = new BondGridPanel(BondSection.Corporate);
            _corpPanel.Dock = DockStyle.Fill;
            _corpPanel.Visible = false;
            _corpPanel.RefreshRequested += Panel_RefreshRequested;
            _corpPanel.CountsChanged += Panel_CountsChanged;
            _corpPanel.OpenBondRequested += Panel_OpenBondRequested;

            _ofzPanel.BondSelected += Panel_BondSelected;
            _corpPanel.BondSelected += Panel_BondSelected;

            _couponPanel = new CouponPlannerPanel();
            _couponPanel.Dock = DockStyle.Fill;
            _couponPanel.Visible = false;
            _couponPanel.OpenBondRequested += Panel_OpenBondRequested;
            _couponPanel.PlanChanged += Panel_PlanChanged;

            _detailsPanel = new BondDetailsPanel();
            _detailsPanel.Visible = false;
            _detailsPanel.CloseRequested += DetailsPanel_CloseRequested;

            content.Controls.Add(_ofzPanel);
            content.Controls.Add(_corpPanel);
            content.Controls.Add(_couponPanel);
            content.Controls.Add(_detailsPanel);
            return content;
        }

        private static Panel BuildFooter()
        {
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 28;
            footer.BackColor = Theme.Bg2;
            footer.Padding = new Padding(18, 0, 18, 0);

            Label left = new Label();
            left.Dock = DockStyle.Fill;
            left.TextAlign = ContentAlignment.MiddleLeft;
            left.ForeColor = Theme.Muted2;
            left.Font = Theme.FontSmall;
            left.Text = "\u041d\u0435 \u044f\u0432\u043b\u044f\u0435\u0442\u0441\u044f \u0438\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u043e\u043d\u043d\u043e\u0439 \u0440\u0435\u043a\u043e\u043c\u0435\u043d\u0434\u0430\u0446\u0438\u0435\u0439 \u00b7 \u0414\u0430\u043d\u043d\u044b\u0435: ISS MOEX";

            Label right = new Label();
            right.Dock = DockStyle.Right;
            right.Width = 390;
            right.TextAlign = ContentAlignment.MiddleRight;
            right.ForeColor = Theme.Muted2;
            right.Font = Theme.FontSmall;
            right.Text = "F5 \u2014 \u043e\u0431\u043d\u043e\u0432\u0438\u0442\u044c \u00b7 Ctrl+F \u2014 \u043f\u043e\u0438\u0441\u043a \u00b7 Ctrl+E \u2014 \u044d\u043a\u0441\u043f\u043e\u0440\u0442";

            Panel line = new Panel();
            line.Dock = DockStyle.Top;
            line.Height = 1;
            line.BackColor = Theme.BorderSoft;

            footer.Controls.Add(left);
            footer.Controls.Add(right);
            footer.Controls.Add(line);
            return footer;
        }

        private void SetActiveSection(BondSection section)
        {
            _activeSection = section;
            if (_detailsPanel != null)
            {
                _detailsPanel.Close();
            }
            _ofzPanel.Visible = section == BondSection.Ofz;
            _corpPanel.Visible = section == BondSection.Corporate;
            _couponPanel.Visible = section == BondSection.Coupons;
            _ofzTab.Selected = section == BondSection.Ofz;
            _corpTab.Selected = section == BondSection.Corporate;
            _couponTab.Selected = section == BondSection.Coupons;
            _ofzTab.Invalidate();
            _corpTab.Invalidate();
            _couponTab.Invalidate();
            if (section == BondSection.Coupons)
            {
                _couponPanel.EnsureCalculated();
                _couponPanel.FocusBudget();
            }
        }

        private async void MainForm_Shown(object sender, EventArgs e)
        {
            await LoadCacheAndRefreshAsync();
        }

        private async Task LoadCacheAndRefreshAsync()
        {
            try
            {
                BondCache ofzCache = await Task.Run(delegate
                {
                    return _client.LoadCachedBoard("TQOB", BondSection.Ofz);
                });
                if (ofzCache != null)
                {
                    _ofzPanel.SetBonds(ofzCache.Bonds);
                    _ofzPanel.SetCacheInfo(ofzCache.Timestamp);
                    _couponPanel.SetBonds(ofzCache.Bonds);
                }

                BondCache corpCache = await Task.Run(delegate
                {
                    return _client.LoadCachedBoard("TQCB", BondSection.Corporate);
                });
                if (corpCache != null)
                {
                    _corpPanel.SetBonds(corpCache.Bonds);
                    _corpPanel.SetCacheInfo(corpCache.Timestamp);
                }

                UpdateTabCounts();
            }
            catch
            {
            }

            await RefreshAllAsync();
        }

        private async Task RefreshAllAsync()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            _refreshButton.Enabled = false;
            _refreshButton.Text = "\u041e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u0435...";
            _statusLabel.Text = "\u041e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u0438\u0435 \u0434\u0430\u043d\u043d\u044b\u0445...";
            _subStatusLabel.Text = "ISS MOEX \u00b7 \u043f\u043e\u0434\u043e\u0436\u0434\u0438\u0442\u0435";

            _ofzPanel.SetLoading(true);
            _corpPanel.SetLoading(true);

            Task<bool> ofzTask = LoadPanelAsync("TQOB", BondSection.Ofz, _ofzPanel);
            Task<bool> corpTask = LoadPanelAsync("TQCB", BondSection.Corporate, _corpPanel);
            bool[] results = await Task.WhenAll(ofzTask, corpTask);

            _loading = false;
            _refreshButton.Enabled = true;
            _refreshButton.Text = "\u041e\u0431\u043d\u043e\u0432\u0438\u0442\u044c";
            UpdateTabCounts();
            UpdateStatus(results[0], results[1]);
        }

        private async Task<bool> LoadPanelAsync(string boardId, BondSection section, BondGridPanel panel)
        {
            try
            {
                List<Bond> bonds = await _client.LoadBoardAsync(boardId, section, CancellationToken.None);
                if (bonds == null || bonds.Count == 0)
                {
                    throw new InvalidOperationException("ISS MOEX \u0432\u0435\u0440\u043d\u0443\u043b \u043f\u0443\u0441\u0442\u043e\u0439 \u0441\u043f\u0438\u0441\u043e\u043a \u0431\u0443\u043c\u0430\u0433.");
                }

                panel.SetBonds(bonds);
                if (section == BondSection.Ofz)
                {
                    _couponPanel.SetBonds(bonds);
                }
                panel.SetLoading(false);
                return true;
            }
            catch (Exception ex)
            {
                panel.SetLoading(false);
                panel.ShowError(ex.Message);
                return false;
            }
        }

        private void UpdateStatus(bool ofzOk, bool corpOk)
        {
            int ofzCount = _ofzPanel.TotalCount;
            int corpCount = _corpPanel.TotalCount;
            int topCount = _ofzPanel.TopCount + _corpPanel.TopCount;

            _statusLabel.Text = string.Format(
                Theme.Ru,
                "\u041e\u0424\u0417: {0:N0} \u00b7 \u041a\u043e\u0440\u043f\u043e\u0440\u0430\u0442\u0438\u0432\u043d\u044b\u0435: {1:N0} \u00b7 \u0422\u041e\u041f: {2:N0}",
                ofzCount,
                corpCount,
                topCount);

            string time = DateTime.Now.ToString("HH:mm:ss", Theme.Ru);
            if (ofzOk && corpOk)
            {
                _subStatusLabel.Text = "\u041e\u0431\u043d\u043e\u0432\u043b\u0435\u043d\u043e " + time + " \u00b7 ISS MOEX";
            }
            else if (!ofzOk && !corpOk)
            {
                _subStatusLabel.Text = "\u041e\u0448\u0438\u0431\u043a\u0430 \u0437\u0430\u0433\u0440\u0443\u0437\u043a\u0438 \u00b7 " + time;
            }
            else
            {
                _subStatusLabel.Text = "\u0427\u0430\u0441\u0442\u0438\u0447\u043d\u0430\u044f \u0437\u0430\u0433\u0440\u0443\u0437\u043a\u0430 \u00b7 " + time;
            }
        }

        private void UpdateTabCounts()
        {
            if (_ofzTab != null)
            {
                _ofzTab.Count = _ofzPanel == null ? 0 : _ofzPanel.TotalCount;
            }
            if (_corpTab != null)
            {
                _corpTab.Count = _corpPanel == null ? 0 : _corpPanel.TotalCount;
            }
            if (_couponTab != null)
            {
                _couponTab.Count = _couponPanel == null ? 0 : _couponPanel.SelectedCount;
            }
        }

        private async void RefreshButton_Click(object sender, EventArgs e)
        {
            await RefreshAllAsync();
        }

        private async void Panel_RefreshRequested(object sender, EventArgs e)
        {
            await RefreshAllAsync();
        }

        private void Panel_CountsChanged(object sender, EventArgs e)
        {
            UpdateTabCounts();
        }

        private void Panel_PlanChanged(object sender, EventArgs e)
        {
            if (_couponTab != null && _couponPanel != null)
            {
                _couponTab.Count = _couponPanel.SelectedCount;
            }
        }

        private void Panel_BondSelected(object sender, BondEventArgs e)
        {
            if (_detailsPanel == null || e == null || e.Bond == null || sender != ActivePanel)
            {
                return;
            }
            _detailsPanel.ShowBond(e.Bond, e);
        }

        private void DetailsPanel_CloseRequested(object sender, EventArgs e)
        {
            if (_detailsPanel != null)
            {
                _detailsPanel.Close();
            }
        }

        private void Panel_OpenBondRequested(object sender, BondEventArgs e)
        {
            if (e == null || e.Bond == null)
            {
                return;
            }

            string code = !string.IsNullOrEmpty(e.Bond.Isin) ? e.Bond.Isin : e.Bond.SecId;
            string url = "https://www.moex.com/ru/issue.aspx?code=" + Uri.EscapeDataString(code);
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u043e\u0442\u043a\u0440\u044b\u0442\u044c \u0441\u0441\u044b\u043b\u043a\u0443:\n" + ex.Message,
                    "\u041e\u0448\u0438\u0431\u043a\u0430",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                await RefreshAllAsync();
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                BondGridPanel panel = ActivePanel;
                if (panel != null)
                {
                    e.Handled = true;
                    panel.FocusSearch();
                }
                else if (_couponPanel != null && _activeSection == BondSection.Coupons)
                {
                    e.Handled = true;
                    _couponPanel.FocusBudget();
                }
            }
            else if (e.Control && e.KeyCode == Keys.E)
            {
                BondGridPanel panel = ActivePanel;
                if (panel != null)
                {
                    e.Handled = true;
                    panel.ExportCsv();
                }
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _client.Dispose();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TryEnableDarkTitleBar(Handle);
            Theme.TryEnableDarkScrollbars(Handle);
        }
    }
}
