using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;
using TufLc3Control.Sensors;

namespace TufLc3Control.UI;

public sealed class MainForm : Form
{
    const int SidebarWidth = 216;
    const int LeftWidth = 500;   // cartoes da coluna principal
    const int RightWidth = 290;  // coluna fixa da previa
    const int LabelWidth = 124;
    const int PageGap = 18;

    readonly DeviceHub _hub;
    readonly TrayContext _ctx;
    AppSettings S => _hub.Settings;
    public bool AllowClose { get; set; }

    // navegacao
    readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    readonly Panel _side = new() { Dock = DockStyle.Left, Width = SidebarWidth, BackColor = Theme.Sidebar };
    readonly List<(NavItem nav, Control page)> _pages = new();
    Label _lblSideAura = null!, _lblSideLcd = null!;
    StatusPill _pillFans = null!, _pillLcd = null!;

    // ---- Fans
    SegmentedControl _segFanMode = null!;
    Label _lblFanModeHint = null!;
    Panel _cardHw = null!, _cardMulti = null!;
    FlowLayoutPanel _pnlHeaders = null!;
    ModernSlider _sldFan = null!;
    Label _lblFanBright = null!;
    ModernDropdown _cmbEffect = null!;
    Row _rowFanColor = null!;
    Panel _swFan = null!;
    ModernDropdown _cmbMulti = null!;
    FlowLayoutPanel _pnlMultiColors = null!;
    ModernSlider _sldSpeed = null!;
    Label _lblSpeed = null!;
    ModernStepper _numLeds = null!;
    Row _rowSpeed = null!;
    FanRingPreview _fanPreview = null!;
    readonly FanPreviewModel _fanModel = new();
    Label _lblFanTitle = null!, _lblFanStatus = null!;
    ModernButton _btnFanApply = null!, _btnFanSave = null!, _btnMulti = null!;
    ModernToggle _tglFanAuto = null!;

    // ---- LCD
    ModernSlider _sldLcd = null!;
    Label _lblLcdBright = null!;
    SegmentedControl _segMount = null!, _segFit = null!, _segRot = null!, _segPos = null!;
    FileChip _fileChip = null!;
    Panel _swBg = null!, _swOverlay = null!;
    ModernCheck _chkFlipH = null!, _chkFlipV = null!, _chkClock = null!, _chkSeconds = null!, _chkDate = null!, _chkTemp = null!, _chkOverlayLabel = null!;
    ModernStepper _numFont = null!, _numZoom = null!, _numOffX = null!, _numOffY = null!, _numDateSize = null!, _numTempSize = null!, _numTextX = null!, _numTextY = null!;
    Row _rowClockSize = null!, _rowDateSize = null!, _rowTempSize = null!, _rowTextPos = null!, _rowTextFine = null!, _rowTextColor = null!;
    RoundedImage _preview = null!;
    Label _lblPlayer = null!;
    ModernButton _btnLcd = null!, _btnTemp = null!;
    ModernToggle _tglLcdAuto = null!;

    // ---- Geral
    ModernStepper _numRefresh = null!, _numQuality = null!, _numPackets = null!, _numFps = null!;
    ModernToggle _chkStartup = null!, _chkStartupAdmin = null!, _tglDetails = null!;
    Label _lblMem = null!, _lblInfo = null!;

    readonly System.Windows.Forms.Timer _brightDebounce = new() { Interval = 200 };
    readonly System.Windows.Forms.Timer _memTimer = new() { Interval = 2000 };
    readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 1000 };
    bool _loading = true;

    public MainForm(DeviceHub hub, TrayContext ctx)
    {
        _hub = hub; _ctx = ctx;
        Text = "TUF LC III Control";
        Icon = IconFactory.CreateTrayIcon(AppSettings.ParseColor(S.FanColor, Color.OrangeRed));
        StartPosition = FormStartPosition.CenterScreen;
        int width = SidebarWidth + 28 + LeftWidth + 20 + PageGap + RightWidth + 28;
        ClientSize = new Size(width, 760);
        MinimumSize = new Size(width + 16, 560);
        Font = Theme.Base;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        Controls.Add(_content);
        Controls.Add(_side);
        BuildSidebar();

        _pillFans = new StatusPill();
        _pillLcd = new StatusPill();
        AddPage("Fans ARGB", Theme.Glyph.Palette, "Iluminação dos headers ARGB da placa-mãe", _pillFans, BuildFansPage(), BuildFansSide());
        AddPage("LCD", Theme.Glyph.Monitor, "Tela de 2,8\" do cooler", _pillLcd, BuildLcdPage(), BuildLcdSide());
        AddPage("Geral", Theme.Glyph.Settings, "Inicialização, ajustes avançados e dispositivos", null, BuildGeneralPage(), null);
        ShowPage(0);

        _brightDebounce.Tick += (_, _) =>
        {
            _brightDebounce.Stop();
            int v = _sldLcd.Value;
            S.LcdBrightness = v; S.Save();
            ThreadPool.QueueUserWorkItem(_ => { var e = _hub.SetLcdBrightness(v); if (e != null) BeginInvoke(RefreshStatus); });
        };
        _memTimer.Tick += (_, _) => UpdateMemory();
        _memTimer.Start();
        _previewTimer.Tick += (_, _) => { if (Visible && S.OverlayClock && _pages[1].page.Visible) UpdatePreview(); };
        _previewTimer.Start();

        _hub.Changed += () => { try { BeginInvoke(RefreshStatus); } catch { } };
        LoadFromSettings();
        _loading = false;
        Theme.Apply(this);
        UpdateFanMode();
        UpdateOverlayRows();
        RefreshStatus();
        UpdatePreview();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(this);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnFormClosing(e);
    }

    /// <summary>Modo --screenshot: salva uma imagem de cada pagina (prefixo-N.png) e chama <paramref name="done"/>.</summary>
    public void ScheduleScreenshots(string prefix, Action done)
    {
        int i = 0;
        var t = new System.Windows.Forms.Timer { Interval = 1500 };
        t.Tick += (_, _) =>
        {
            if (i >= _pages.Count) { t.Stop(); done(); return; }
            ShowPage(i);
            Refresh();
            using var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            bmp.Save($"{prefix}-{i + 1}.png", System.Drawing.Imaging.ImageFormat.Png);
            i++;
        };
        t.Start();
    }

    // =====================================================================================
    // estrutura: barra lateral + paginas (cabecalho, coluna rolavel, coluna fixa a direita)
    // =====================================================================================

    void BuildSidebar()
    {
        var logo = new PictureBox { Image = IconFactory.Draw(34, Theme.Accent), SizeMode = PictureBoxSizeMode.CenterImage, Width = 34, Height = 34, Location = new Point(22, 26), BackColor = Color.Transparent };
        var title = new Label { Text = "TUF LC III", Font = Theme.Brand, ForeColor = Theme.Text, AutoSize = true, Location = new Point(64, 22), BackColor = Color.Transparent };
        var sub = new Label { Text = "Control", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(65, 46), BackColor = Color.Transparent };
        _side.Controls.Add(logo); _side.Controls.Add(title); _side.Controls.Add(sub);

        var version = typeof(MainForm).Assembly.GetName().Version;
        _lblSideAura = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Color.Transparent };
        _lblSideLcd = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Color.Transparent };
        var lblVer = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Subtle, BackColor = Color.Transparent, Text = $"versão {version?.Major}.{version?.Minor}.{version?.Build}" };
        _side.Controls.Add(_lblSideAura); _side.Controls.Add(_lblSideLcd); _side.Controls.Add(lblVer);
        void Place()
        {
            lblVer.Location = new Point(24, _side.Height - 32);
            _lblSideLcd.Location = new Point(24, _side.Height - 62);
            _lblSideAura.Location = new Point(24, _side.Height - 84);
        }
        _side.Resize += (_, _) => Place();
        Place();
    }

    void AddPage(string name, string glyph, string subtitle, StatusPill? pill, Control body, Control? side)
    {
        int idx = _pages.Count;
        var nav = new NavItem(name, glyph) { Location = new Point(12, 96 + idx * 48), Width = SidebarWidth - 24 };
        nav.Click += (_, _) => ShowPage(idx);
        _side.Controls.Add(nav);

        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false, Padding = new Padding(28, 22, 28, 0) };

        var header = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = Theme.Bg };
        header.Controls.Add(new Label { Text = name, Font = Theme.Title, ForeColor = Theme.Text, AutoSize = true, Location = new Point(0, 0) });
        header.Controls.Add(new Label { Text = subtitle, Font = Theme.Base, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(2, 40) });
        if (pill != null)
        {
            header.Controls.Add(pill);
            void PlacePill() => pill.Location = new Point(header.Width - pill.Width, 6);
            header.Resize += (_, _) => PlacePill();
            pill.Resize += (_, _) => PlacePill();
        }

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        Theme.DarkScrollbars(scroll);
        body.Location = new Point(0, 0);
        body.Margin = new Padding(0);
        if (body is FlowLayoutPanel fb) fb.Padding = new Padding(0, 0, 0, 24);
        scroll.Controls.Add(body);

        page.Controls.Add(scroll);
        if (side != null)
        {
            var rc = new Panel { Dock = DockStyle.Right, Width = RightWidth + PageGap, BackColor = Theme.Bg };
            side.Location = new Point(PageGap, 0);
            rc.Controls.Add(side);
            page.Controls.Add(rc);
        }
        page.Controls.Add(header);
        _content.Controls.Add(page);
        _pages.Add((nav, page));
    }

    void ShowPage(int idx)
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            var (nav, page) = _pages[i];
            bool on = i == idx;
            page.Visible = on;
            nav.Selected = on;
            nav.Invalidate();
        }
        if (idx == 1) UpdatePreview();
    }

    // =====================================================================================
    // helpers de layout
    // =====================================================================================

    /// <summary>Linha "rotulo | controle" de um cartao; Visible esconde a linha inteira.</summary>
    sealed class Row
    {
        public string? Label;
        public required Control Control;
        public string? Help;
        public Control? LabelControl;
        public bool Visible
        {
            set { Control.Visible = value; if (LabelControl != null) LabelControl.Visible = value; }
        }
    }

    static Row R(string label, Control c, string? help = null) => new() { Label = label, Control = c, Help = help };
    static Row Full(Control c, string? help = null) => new() { Control = c, Help = help };

    static FlowLayoutPanel Stack(int gapBottom = 0) => new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = new Padding(0, 0, 0, gapBottom), BackColor = Color.Transparent,
    };

    static Panel Card(string? heading, int width, params Row[] rows)
    {
        int inner = width - 40;
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0), Padding = new Padding(0), BackColor = Theme.Card };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LabelWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, inner - LabelWidth));
        if (heading != null)
        {
            var h = new Label { Text = heading, Font = Theme.Heading, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(h, 0, t.RowCount++);
            t.SetColumnSpan(h, 2);
        }
        foreach (var r in rows)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            int row = t.RowCount++;
            r.Control.Anchor = AnchorStyles.Left;
            if (r.Label != null)
            {
                var lbl = new Label { Text = r.Label, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Base, Margin = new Padding(0, 10, 6, 4) };
                Control cell = lbl;
                if (r.Help != null)
                {
                    var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
                    f.Controls.Add(lbl);
                    f.Controls.Add(InfoMark());
                    cell = f;
                    HelpPopup.Attach(f, r.Help, r.Control);
                    HelpPopup.Attach(r.Control, r.Help, r.Control);
                }
                cell.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                r.LabelControl = cell;
                t.Controls.Add(cell, 0, row);
                t.Controls.Add(r.Control, 1, row);
            }
            else
            {
                if (r.Help != null) HelpPopup.Attach(r.Control, r.Help, r.Control);
                t.Controls.Add(r.Control, 0, row);
                t.SetColumnSpan(r.Control, 2);
            }
        }
        return Theme.CardPanel(width, t);
    }

    /// <summary>"i" discreto ao lado do rotulo: indica que ha dica ao passar o mouse.</summary>
    static Control InfoMark()
    {
        var l = new Label { Width = 14, Height = 14, Margin = new Padding(0, 13, 0, 0), BackColor = Theme.Card, Cursor = Cursors.Help };
        l.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Theme.Subtle, 1.1f);
            e.Graphics.DrawEllipse(pen, 1, 1, 11.5f, 11.5f);
            using var f = new Font("Segoe UI", 7f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, "i", f, new Rectangle(0, 0, 14, 14), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        return l;
    }

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0), BackColor = Color.Transparent };
        foreach (var c in controls) f.Controls.Add(c);
        return f;
    }

    static T Tip<T>(T c, string help) where T : Control { HelpPopup.Attach(c, help, c); return c; }

    static Label Inline(string text) => new() { Text = text, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Base, Margin = new Padding(2, 10, 6, 3) };

    static Label Value(string text) => new() { Text = text, AutoSize = true, ForeColor = Theme.Text, Font = Theme.Semibold, Margin = new Padding(4, 8, 0, 3), MinimumSize = new Size(44, 0) };

    static ModernSlider Slider(int value, int min = 0) => new() { Minimum = min, Maximum = 100, Value = value, Width = 268, Margin = new Padding(0, 5, 4, 0) };

    static ModernCheck Chip(string text, bool isChecked = false) => new() { Text = text, Checked = isChecked, Margin = new Padding(0, 8, 14, 4) };

    Panel Swatch(Color c, Action<Color> onPick, int width = 44)
    {
        var p = new Panel { Width = width, Height = 34, BackColor = Theme.Card, Cursor = Cursors.Hand, Margin = new Padding(0, 2, 10, 2), Tag = c };
        p.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Theme.RoundedRect(new RectangleF(1, 1, p.Width - 2.5f, p.Height - 2.5f), 8);
            using var br = new SolidBrush((Color)p.Tag!);
            e.Graphics.FillPath(br, path);
            using var pen = new Pen(Color.FromArgb(70, 255, 255, 255));
            e.Graphics.DrawPath(pen, path);
        };
        p.Click += (_, _) =>
        {
            using var dlg = new ColorDialog { Color = (Color)p.Tag!, FullOpen = true, AnyColor = true };
            if (dlg.ShowDialog(this) == DialogResult.OK) { p.Tag = dlg.Color; p.Invalidate(); onPick(dlg.Color); }
        };
        return p;
    }

    static void SetSwatch(Panel p, Color c) { p.Tag = c; p.Invalidate(); }

    static Label SideStatus() => new() { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, MaximumSize = new Size(RightWidth - 40, 0), Margin = new Padding(0, 2, 0, 10) };

    // =====================================================================================
    // Fans ARGB
    // =====================================================================================

    Control BuildFansPage()
    {
        var stack = Stack();

        _segFanMode = new SegmentedControl("Efeito do controlador", "Multicor (app)") { Width = LeftWidth - 40 };
        _segFanMode.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            S.FanUseMulti = _segFanMode.SelectedIndex == 1; S.Save();
            UpdateFanMode();
        };
        _lblFanModeHint = Theme.Note("", LeftWidth - 40);
        _lblFanModeHint.Margin = new Padding(2, 10, 0, 0);
        stack.Controls.Add(Card(null, LeftWidth, Full(_segFanMode), Full(_lblFanModeHint)));

        // saida: headers + brilho (vale para os dois modos)
        _pnlHeaders = Flow();
        _sldFan = Slider(S.FanBrightness);
        _lblFanBright = Value(S.FanBrightness + " %");
        _sldFan.ValueChanged += (_, _) => { _lblFanBright.Text = _sldFan.Value + " %"; if (!_loading) { S.FanBrightness = _sldFan.Value; S.Save(); } };
        _sldFan.DragCompleted += (_, _) => RestartMultiIfRunning();
        stack.Controls.Add(Card("Saída", LeftWidth,
            R("Headers", _pnlHeaders, "Conectores ARGB (3 pinos) da placa-mãe que recebem o efeito. As fans do cooler estão no header onde o cabo foi ligado; na dúvida, deixe todos marcados."),
            R("Brilho", Flow(_sldFan, _lblFanBright), "Escurece as cores (0 a 100 %). Nos efeitos do controlador sem cor, como arco-íris, o protocolo não tem brilho.")));

        // efeito do controlador
        _cmbEffect = new ModernDropdown(LeftWidth - 40 - LabelWidth - 4, AuraMainboard.Effects);
        _cmbEffect.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            var e = (AuraEffectInfo)_cmbEffect.SelectedItem!;
            S.FanMode = e.Mode; S.Save();
            UpdateFanMode();
        };
        _swFan = Swatch(AppSettings.ParseColor(S.FanColor, Color.OrangeRed), c => { S.FanColor = AppSettings.ToHex(c); S.Save(); _ctx.UpdateTrayColor(c); });
        var presets = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        foreach (var (name, col) in new[] { ("Vermelho", Color.Red), ("Laranja", Color.FromArgb(255, 60, 0)), ("Amarelo", Color.Gold), ("Verde", Color.Lime), ("Ciano", Color.Cyan), ("Azul", Color.FromArgb(40, 90, 255)), ("Roxo", Color.FromArgb(150, 40, 255)), ("Rosa", Color.DeepPink), ("Branco", Color.White) })
        {
            var dot = new Panel { Width = 22, Height = 34, Cursor = Cursors.Hand, BackColor = Theme.Card, Margin = new Padding(0, 2, 2, 2) };
            dot.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var br = new SolidBrush(col);
                e.Graphics.FillEllipse(br, 2, 8, 18, 18);
                using var pen = new Pen(Color.FromArgb(50, 255, 255, 255));
                e.Graphics.DrawEllipse(pen, 2, 8, 18, 18);
            };
            dot.Click += (_, _) => { SetSwatch(_swFan, col); S.FanColor = AppSettings.ToHex(col); S.Save(); _ctx.UpdateTrayColor(col); };
            HelpPopup.Attach(dot, name, dot);
            presets.Controls.Add(dot);
        }
        _rowFanColor = R("Cor", Flow(_swFan, presets), "Cor dos efeitos de cor única. Clique no retângulo para escolher qualquer cor, ou numa bolinha.");
        _cardHw = Card("Efeito do controlador", LeftWidth,
            R("Efeito", _cmbEffect, "Animação executada pelo próprio chip Aura da placa. Funciona com o app fechado depois de salvar no controlador."),
            _rowFanColor);
        stack.Controls.Add(_cardHw);

        // multicor
        _cmbMulti = new ModernDropdown(LeftWidth - 40 - LabelWidth - 4, FanEffects.All);
        _cmbMulti.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            S.MultiEffect = ((MultiEffectInfo)_cmbMulti.SelectedItem!).Effect; S.Save();
            UpdateFanMode();
            RestartMultiIfRunning();
        };
        _pnlMultiColors = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0), MaximumSize = new Size(LeftWidth - 40 - LabelWidth, 0) };
        _sldSpeed = Slider(S.MultiSpeed, 1);
        _lblSpeed = Value(S.MultiSpeed.ToString());
        _sldSpeed.ValueChanged += (_, _) => { _lblSpeed.Text = _sldSpeed.Value.ToString(); if (!_loading) { S.MultiSpeed = _sldSpeed.Value; S.Save(); } };
        _sldSpeed.DragCompleted += (_, _) => RestartMultiIfRunning();
        _numLeds = new ModernStepper(1, 240, S.LedsPerHeader, 1, 116);
        _numLeds.ValueChanged += (_, _) => { if (_loading) return; S.LedsPerHeader = _numLeds.Value; S.Save(); RestartMultiIfRunning(); };
        _rowSpeed = R("Velocidade", Flow(_sldSpeed, _lblSpeed), "Velocidade da animação (1 lenta, 100 rápida).");
        _cardMulti = Card("Efeito multicor", LeftWidth,
            R("Efeito", _cmbMulti, "Animações com várias cores, calculadas pelo app e enviadas LED a LED (modo direto)."),
            R("Cores", _pnlMultiColors, "Cores do efeito, na ordem. Clique numa cor para trocar; + adiciona (até 8) e − remove a última. No Céu estrelado a primeira cor é o céu."),
            _rowSpeed,
            R("LEDs por fan", _numLeds, "Quantas LEDs o app anima em cada header. Se parte das fans ficar apagada, aumente; se o efeito \"passar\" das fans, diminua."));
        stack.Controls.Add(_cardMulti);
        return stack;
    }

    Control BuildFansSide()
    {
        var s = Stack();
        s.Controls.Add(new Label { Text = "Prévia", Font = Theme.Heading, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        s.Controls.Add(new Label { Text = "simulação aproximada das fans", Font = Theme.Small, ForeColor = Theme.Subtle, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
        _fanPreview = new FanRingPreview { Width = RightWidth - 40, Height = RightWidth - 40, Margin = new Padding(0, 0, 0, 10), BackColor = Theme.Card };
        _fanPreview.Render = (t, leds) =>
        {
            if (S.FanUseMulti == true)
            {
                var cols = S.MultiColors.Select(h => AppSettings.ParseColor(h, Color.OrangeRed)).ToList();
                _fanModel.RenderMulti(S.MultiEffect, cols, S.MultiSpeed, S.FanBrightness / 100.0, t, leds);
            }
            else _fanModel.RenderHardware(S.FanMode, _hub.EffectiveFanColor(), t, leds);
        };
        s.Controls.Add(_fanPreview);
        _lblFanTitle = new Label { AutoSize = true, Font = Theme.Semibold, ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 2) };
        _lblFanStatus = SideStatus();
        s.Controls.Add(_lblFanTitle);
        s.Controls.Add(_lblFanStatus);

        int bw = RightWidth - 40;
        _btnFanApply = Tip(new ModernButton("Aplicar", ButtonKind.Primary, Theme.Glyph.Check) { FixedWidth = bw, Margin = new Padding(0, 4, 0, 4) },
            "Envia o efeito ao controlador sem gravar. Vale até a placa ficar sem energia.");
        _btnFanApply.Click += (_, _) => ApplyFans(false);
        _btnFanSave = Tip(new ModernButton("Salvar no controlador", ButtonKind.Secondary, Theme.Glyph.Save) { FixedWidth = bw, Margin = new Padding(0, 4, 0, 4) },
            "Envia e grava na memória do chip Aura. O efeito continua após reiniciar e com o app fechado.");
        _btnFanSave.Click += (_, _) => ApplyFans(true);
        _btnMulti = Tip(new ModernButton("Iniciar efeito", ButtonKind.Primary, Theme.Glyph.Play) { FixedWidth = bw, Margin = new Padding(0, 4, 0, 4) },
            "Inicia ou para a animação multicor. Ao parar, as fans voltam ao efeito do controlador.");
        _btnMulti.Click += (_, _) =>
        {
            if (_hub.FanPlayer.IsRunning) ThreadPool.QueueUserWorkItem(_ => { _hub.StopMultiFans(); BeginInvoke(RefreshStatus); });
            else StartMulti();
        };
        _tglFanAuto = new ModernToggle("Aplicar ao abrir o app") { Margin = new Padding(0, 10, 0, 0) };
        _tglFanAuto.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            if (S.FanUseMulti == true) S.MultiAutoStart = _tglFanAuto.Checked; else S.FansAutoApply = _tglFanAuto.Checked;
            S.Save();
        };
        s.Controls.Add(_btnFanApply);
        s.Controls.Add(_btnFanSave);
        s.Controls.Add(_btnMulti);
        s.Controls.Add(_tglFanAuto);
        return Theme.CardPanel(RightWidth, s);
    }

    void UpdateFanMode()
    {
        bool multi = S.FanUseMulti == true;
        _cardHw.Visible = !multi;
        _cardMulti.Visible = multi;
        _btnFanApply.Visible = !multi;
        _btnFanSave.Visible = !multi;
        _btnMulti.Visible = multi;
        _lblFanModeHint.Text = multi
            ? "Várias cores animadas pelo app, LED a LED. Precisa do app aberto; ele fica na bandeja e pode iniciar com o Windows."
            : "O chip da placa executa o efeito sozinho. Depois de salvar no controlador, funciona com o app fechado e após reiniciar.";
        bool wasLoading = _loading;
        _loading = true;
        _tglFanAuto.Checked = multi ? S.MultiAutoStart : S.FansAutoApply;
        _loading = wasLoading;

        var eff = AuraMainboard.Effects.FirstOrDefault(e => e.Mode == S.FanMode) ?? AuraMainboard.Effects[1];
        _rowFanColor.Visible = eff.UsaCor;
        bool fixedEffect = S.MultiEffect is MultiEffect.Gradient or MultiEffect.Segments;
        _rowSpeed.Visible = !fixedEffect;
        _fanPreview.LedCount = multi ? Math.Clamp(S.LedsPerHeader, 12, 48) : 24;
        _lblFanTitle.Text = multi ? (FanEffects.All.FirstOrDefault(e => e.Effect == S.MultiEffect)?.Nome ?? "") : eff.Nome;
        RefreshStatus();
    }

    void ApplyFans(bool save)
    {
        _btnFanApply.Enabled = _btnFanSave.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var err = _hub.ApplyFans(save);
            BeginInvoke(() =>
            {
                _btnFanApply.Enabled = _btnFanSave.Enabled = true;
                if (err != null) MessageBox.Show(this, err, "Fans ARGB", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshStatus();
            });
        });
    }

    void RebuildMultiColors()
    {
        _pnlMultiColors.Controls.Clear();
        for (int i = 0; i < S.MultiColors.Length; i++)
        {
            int idx = i;
            var sw = Swatch(AppSettings.ParseColor(S.MultiColors[i], Color.OrangeRed), c =>
            {
                S.MultiColors[idx] = AppSettings.ToHex(c); S.Save(); RestartMultiIfRunning();
            }, 34);
            sw.Margin = new Padding(0, 2, 6, 2);
            _pnlMultiColors.Controls.Add(sw);
        }
        var add = new ModernButton("", ButtonKind.Secondary, Theme.Glyph.Add) { FixedWidth = 34, Margin = new Padding(0, 2, 6, 2), Height = 34 };
        add.Enabled = S.MultiColors.Length < 8;
        add.Click += (_, _) =>
        {
            if (S.MultiColors.Length >= 8) return;
            using var dlg = new ColorDialog { Color = Color.Cyan, FullOpen = true, AnyColor = true };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            S.MultiColors = S.MultiColors.Append(AppSettings.ToHex(dlg.Color)).ToArray(); S.Save();
            RebuildMultiColors(); RestartMultiIfRunning();
        };
        var rem = new ModernButton("", ButtonKind.Ghost, Theme.Glyph.Remove) { FixedWidth = 34, Margin = new Padding(0, 2, 6, 2), Height = 34 };
        rem.Enabled = S.MultiColors.Length > 1;
        rem.Click += (_, _) =>
        {
            if (S.MultiColors.Length <= 1) return;
            S.MultiColors = S.MultiColors.Take(S.MultiColors.Length - 1).ToArray(); S.Save();
            RebuildMultiColors(); RestartMultiIfRunning();
        };
        HelpPopup.Attach(add, "Adicionar cor", add);
        HelpPopup.Attach(rem, "Remover a última cor", rem);
        _pnlMultiColors.Controls.Add(add);
        _pnlMultiColors.Controls.Add(rem);
    }

    void RestartMultiIfRunning()
    {
        if (_hub.FanPlayer.IsRunning) StartMulti();
    }

    void StartMulti()
    {
        _btnMulti.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var err = _hub.StartMultiFans();
            BeginInvoke(() =>
            {
                _btnMulti.Enabled = true;
                if (err != null) MessageBox.Show(this, err, "Efeito multicor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshStatus();
            });
        });
    }

    void RebuildHeaderChecks()
    {
        _pnlHeaders.Controls.Clear();
        int n = _hub.Aura?.ArgbHeaders ?? 3;
        for (int i = 0; i < n; i++)
        {
            int idx = i;
            var chk = Chip($"ARGB {i + 1}", S.FanHeaders.Contains(i));
            chk.CheckedChanged += (_, _) =>
            {
                var set = S.FanHeaders.ToHashSet();
                if (chk.Checked) set.Add(idx); else set.Remove(idx);
                S.FanHeaders = set.OrderBy(x => x).ToArray(); S.Save();
                RestartMultiIfRunning();
            };
            _pnlHeaders.Controls.Add(chk);
        }
    }

    // =====================================================================================
    // LCD
    // =====================================================================================

    Control BuildLcdPage()
    {
        var stack = Stack();
        int ctrlW = LeftWidth - 40 - LabelWidth;

        // tela
        _sldLcd = Slider(S.LcdBrightness);
        _lblLcdBright = Value(S.LcdBrightness + " %");
        _sldLcd.ValueChanged += (_, _) =>
        {
            _lblLcdBright.Text = _sldLcd.Value + " %";
            if (_loading) return;
            _brightDebounce.Stop(); _brightDebounce.Start();
        };
        _segMount = new SegmentedControl("0°", "90°", "180°", "270°") { Width = ctrlW - 8 };
        _segMount.SelectedIndexChanged += (_, _) => { if (_loading) return; S.LcdMountRotation = _segMount.SelectedIndex * 90; S.Save(); RestartLcdIfRunning(); };
        stack.Controls.Add(Card("Tela", LeftWidth,
            R("Brilho", Flow(_sldLcd, _lblLcdBright), "Brilho do painel (0 apaga a tela). Reaplicado quando o cooler reconecta."),
            R("Orientação", _segMount, "Como o cooler está montado. Ajuste até a imagem no cooler ficar igual à prévia ao lado. Vale só para o que vai ao LCD; a prévia não gira.")));

        // imagem
        _fileChip = new FileChip { Width = ctrlW - 8 };
        var btnPick = Theme.FlatButton("Escolher…", Theme.Glyph.Folder);
        btnPick.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Imagem ou GIF para o LCD",
                Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Todos|*.*",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                S.LcdImagePath = dlg.FileName; S.Save();
                SetFileChip();
                Changed();
            }
        };
        var btnClear = Theme.GhostButton("Remover", Theme.Glyph.Delete);
        btnClear.Click += (_, _) => { S.LcdImagePath = null; S.Save(); SetFileChip(); Changed(); };

        _segFit = new SegmentedControl("Preencher", "Caber", "Esticar") { Width = ctrlW - 8 };
        _segFit.SelectedIndexChanged += (_, _) => { if (_loading) return; S.LcdFit = (LcdFit)_segFit.SelectedIndex; S.Save(); Changed(); };
        _swBg = Swatch(AppSettings.ParseColor(S.LcdBackgroundColor, Color.Black), c => { S.LcdBackgroundColor = AppSettings.ToHex(c); S.Save(); Changed(); });

        ModernStepper Step(int min, int max, int value, int inc, int width, Action<int> set, string suffix = "")
        {
            var st = new ModernStepper(min, max, value, inc, width) { Suffix = suffix };
            st.ValueChanged += (_, _) => { if (_loading) return; set(st.Value); S.Save(); Changed(); };
            return st;
        }
        _numZoom = Step(10, 400, S.LcdZoom, 5, 120, v => S.LcdZoom = v, " %");
        _numOffX = Step(-320, 320, S.LcdOffsetX, 4, 112, v => S.LcdOffsetX = v);
        _numOffY = Step(-320, 320, S.LcdOffsetY, 4, 112, v => S.LcdOffsetY = v);
        _segRot = new SegmentedControl("0°", "90°", "180°", "270°") { Width = ctrlW - 8 };
        _segRot.SelectedIndexChanged += (_, _) => { if (_loading) return; S.LcdRotation = _segRot.SelectedIndex * 90; S.Save(); Changed(); };
        _chkFlipH = Chip("Horizontal");
        _chkFlipH.CheckedChanged += (_, _) => { if (_loading) return; S.LcdFlipHorizontal = _chkFlipH.Checked; S.Save(); Changed(); };
        _chkFlipV = Chip("Vertical");
        _chkFlipV.CheckedChanged += (_, _) => { if (_loading) return; S.LcdFlipVertical = _chkFlipV.Checked; S.Save(); Changed(); };

        stack.Controls.Add(Card("Imagem", LeftWidth,
            R("Arquivo", _fileChip, "PNG, JPG, BMP ou GIF. GIF animado toca com os atrasos do próprio arquivo (até 400 quadros)."),
            R("", Flow(btnPick, btnClear)),
            R("Ajuste", _segFit, "Preencher corta as bordas mantendo a proporção; Caber mostra a imagem inteira sobre a cor de fundo; Esticar deforma para 320×320."),
            R("Fundo", _swBg, "Cor de fundo: aparece nas bordas (Caber) ou sozinha, sem imagem."),
            R("Zoom", _numZoom, "Aproxima ou afasta a imagem (10 a 400 %)."),
            R("Deslocar", Flow(Inline("X"), _numOffX, Inline("Y"), _numOffY), "Move a imagem em pixels (X positivo = direita, Y positivo = baixo)."),
            R("Girar", _segRot, "Gira o conteúdo (aparece na prévia). Para corrigir a montagem do cooler, use Orientação no cartão Tela."),
            R("Espelhar", Flow(_chkFlipH, _chkFlipV), "Espelha a imagem e o texto.")));

        // texto
        _chkClock = Chip("Relógio");
        _chkSeconds = Chip("Segundos");
        _chkDate = Chip("Data");
        _chkTemp = Chip("Temperatura da CPU");
        _chkOverlayLabel = Chip("Rótulo \"CPU\"");
        _chkClock.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayClock = _chkClock.Checked; S.Save(); UpdateOverlayRows(); Changed(); };
        _chkSeconds.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayClockSeconds = _chkSeconds.Checked; S.Save(); Changed(); };
        _chkDate.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayDate = _chkDate.Checked; S.Save(); UpdateOverlayRows(); Changed(); };
        _chkTemp.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayTemperature = _chkTemp.Checked; S.Save(); UpdateOverlayRows(); Changed(); };
        _chkOverlayLabel.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayShowLabel = _chkOverlayLabel.Checked; S.Save(); Changed(); };

        _segPos = new SegmentedControl("Acima", "Centro", "Abaixo") { Width = ctrlW - 8 };
        _segPos.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            S.OverlayPosition = _segPos.SelectedIndex switch { 0 => OverlayPosition.Top, 2 => OverlayPosition.Bottom, _ => OverlayPosition.Center };
            S.Save(); Changed();
        };
        _numFont = Step(8, 240, S.OverlayFontSize, 4, 120, v => S.OverlayFontSize = v, " px");
        _numDateSize = Step(8, 240, S.OverlayDateSize, 2, 120, v => S.OverlayDateSize = v, " px");
        _numTempSize = Step(8, 240, S.OverlayTempSize, 2, 120, v => S.OverlayTempSize = v, " px");
        _numTextX = Step(-320, 320, S.OverlayOffsetX, 4, 112, v => S.OverlayOffsetX = v);
        _numTextY = Step(-320, 320, S.OverlayOffsetY, 4, 112, v => S.OverlayOffsetY = v);
        _swOverlay = Swatch(AppSettings.ParseColor(S.OverlayColor, Color.White), c => { S.OverlayColor = AppSettings.ToHex(c); S.Save(); Changed(); });

        _rowTextPos = R("Posição", _segPos, "Posição do bloco de texto no painel.");
        _rowClockSize = R("Tamanho hora", _numFont, "Tamanho da fonte do relógio.");
        _rowDateSize = R("Tamanho data", _numDateSize, "Tamanho da fonte da data.");
        _rowTempSize = R("Tamanho temp.", _numTempSize, "Tamanho da fonte da temperatura (o rótulo CPU acompanha).");
        _rowTextFine = R("Ajuste fino", Flow(Inline("X"), _numTextX, Inline("Y"), _numTextY), "Desloca o texto em pixels a partir da posição escolhida.");
        _rowTextColor = R("Cor do texto", _swOverlay);
        stack.Controls.Add(Card("Texto sobre a imagem", LeftWidth,
            R("Mostrar", Flow(_chkClock, _chkSeconds, _chkDate, _chkTemp, _chkOverlayLabel), "Relógio, data e temperatura da CPU desenhados sobre a imagem. A temperatura exige o driver PawnIO e o app aberto como administrador."),
            _rowTextPos, _rowClockSize, _rowDateSize, _rowTempSize, _rowTextFine, _rowTextColor));
        return stack;
    }

    Control BuildLcdSide()
    {
        var s = Stack();
        s.Controls.Add(new Label { Text = "Prévia", Font = Theme.Heading, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        s.Controls.Add(new Label { Text = "como aparece no cooler", Font = Theme.Small, ForeColor = Theme.Subtle, AutoSize = true, Margin = new Padding(0, 0, 0, 10) });
        _preview = new RoundedImage { Width = RightWidth - 40, Height = RightWidth - 40, Margin = new Padding(0, 0, 0, 12), Radius = 16 };
        s.Controls.Add(_preview);
        _lblPlayer = SideStatus();
        s.Controls.Add(_lblPlayer);
        _btnLcd = Tip(new ModernButton("Exibir no LCD", ButtonKind.Primary, Theme.Glyph.Play) { FixedWidth = RightWidth - 40, Margin = new Padding(0, 4, 0, 4) },
            "Começa ou para o envio de quadros. Parado, o painel volta à animação de fábrica.");
        _btnLcd.Click += (_, _) =>
        {
            if (_hub.Player.IsRunning) { _hub.StopLcd(); RefreshStatus(); }
            else StartLcd();
        };
        s.Controls.Add(_btnLcd);
        _btnTemp = Tip(new ModernButton("Reabrir como administrador", ButtonKind.Secondary) { FixedWidth = RightWidth - 40, Margin = new Padding(0, 4, 0, 4), Visible = false },
            "A temperatura da CPU só pode ser lida com o driver PawnIO instalado e o app aberto como administrador.");
        _btnTemp.Click += (_, _) =>
        {
            try
            {
                if (CpuTemperature.IsDriverInstalled()) _ctx.RestartElevated();
                else Process.Start(new ProcessStartInfo(CpuTemperature.DriverUrl) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Temperatura da CPU", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        s.Controls.Add(_btnTemp);
        _tglLcdAuto = new ModernToggle("Exibir ao abrir o app", S.LcdAutoStart) { Margin = new Padding(0, 10, 0, 0) };
        _tglLcdAuto.CheckedChanged += (_, _) => { if (_loading) return; S.LcdAutoStart = _tglLcdAuto.Checked; S.Save(); };
        s.Controls.Add(_tglLcdAuto);
        return Theme.CardPanel(RightWidth, s);
    }

    void SetFileChip()
    {
        _fileChip.SetFile(S.LcdImagePath);
        HelpPopup.Attach(_fileChip, string.IsNullOrEmpty(S.LcdImagePath) ? "Nenhuma imagem escolhida" : S.LcdImagePath!, _fileChip);
    }

    void UpdateOverlayRows()
    {
        bool any = S.OverlayClock || S.OverlayDate || S.OverlayTemperature;
        _chkSeconds.Visible = S.OverlayClock;
        _chkOverlayLabel.Visible = S.OverlayTemperature;
        _rowClockSize.Visible = S.OverlayClock;
        _rowDateSize.Visible = S.OverlayDate;
        _rowTempSize.Visible = S.OverlayTemperature;
        _rowTextPos.Visible = any;
        _rowTextFine.Visible = any;
        _rowTextColor.Visible = any;
    }

    /// <summary>Apos mudar conteudo/estilo: atualiza a previa e reinicia a exibicao se estiver ativa.</summary>
    void Changed()
    {
        UpdatePreview();
        RestartLcdIfRunning();
    }

    void RestartLcdIfRunning()
    {
        if (_hub.Player.IsRunning) StartLcd();
    }

    void StartLcd()
    {
        _btnLcd.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var err = _hub.StartLcd();
            BeginInvoke(() =>
            {
                _btnLcd.Enabled = true;
                if (err != null) MessageBox.Show(this, err, "LCD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshStatus();
            });
        });
    }

    /// <summary>Previa = quadro como aparece no cooler (sem a correcao de montagem, que so vale para o envio).</summary>
    void UpdatePreview()
    {
        if (_loading) return;
        try
        {
            var bg = AppSettings.ParseColor(S.LcdBackgroundColor, Color.Black);
            Bitmap frame;
            if (!string.IsNullOrEmpty(S.LcdImagePath) && File.Exists(S.LcdImagePath))
            {
                using var img = Image.FromFile(S.LcdImagePath);
                frame = FrameEncoder.Prepare(img, _hub.ImageLayoutFromSettings(), bg);
            }
            else frame = FrameEncoder.NewCanvas(bg);

            var style = _hub.OverlayStyleFromSettings();
            if (style != null) FrameEncoder.DrawOverlay(frame, FrameEncoder.CurrentText(style, 47f), style);
            _hub.TransformFromSettings().Apply(frame);
            _preview.Image = frame;
        }
        catch (Exception ex)
        {
            _lblPlayer.Text = "Prévia indisponível: " + ex.Message;
        }
    }

    // =====================================================================================
    // Geral
    // =====================================================================================

    Control BuildGeneralPage()
    {
        var stack = Stack();
        int w = LeftWidth + PageGap + RightWidth;

        _chkStartup = new ModernToggle("Iniciar com o Windows");
        _chkStartup.CheckedChanged += (_, _) =>
        {
            if (!_loading) SetStartup(_chkStartup.Checked, _chkStartup.Checked && _chkStartupAdmin.Checked);
        };
        _chkStartupAdmin = new ModernToggle("Iniciar como administrador (para a temperatura da CPU)");
        _chkStartupAdmin.CheckedChanged += (_, _) =>
        {
            if (!_loading) SetStartup(_chkStartup.Checked || _chkStartupAdmin.Checked, _chkStartupAdmin.Checked);
        };
        var tglMin = new ModernToggle("Iniciar minimizado na bandeja", S.StartMinimized);
        tglMin.CheckedChanged += (_, _) => { if (_loading) return; S.StartMinimized = tglMin.Checked; S.Save(); };
        stack.Controls.Add(Card("Inicialização", w,
            Full(_chkStartup, "Cria a entrada TufLc3Control na chave Run do usuário atual."),
            Full(_chkStartupAdmin, "Troca a chave Run por uma tarefa agendada que abre o app elevado no logon, sem perguntar toda vez. O ideal é o app estar em Arquivos de Programas, onde outros programas não conseguem trocar o exe."),
            Full(tglMin, "Abre direto na bandeja, sem mostrar esta janela. Clique duplo no ícone da bandeja abre o painel.")));

        _numRefresh = new ModernStepper(50, 10000, S.StaticRefreshMs, 50, 130) { Suffix = " ms" };
        _numRefresh.ValueChanged += (_, _) => { if (!_loading) { S.StaticRefreshMs = _numRefresh.Value; S.Save(); } };
        _numQuality = new ModernStepper(10, 100, S.JpegQuality, 5, 130);
        _numQuality.ValueChanged += (_, _) => { if (!_loading) { S.JpegQuality = _numQuality.Value; S.Save(); } };
        _numPackets = new ModernStepper(1, 64, S.MaxPackets, 1, 130);
        _numPackets.ValueChanged += (_, _) => { if (!_loading) { S.MaxPackets = _numPackets.Value; S.Save(); } };
        _numFps = new ModernStepper(1, 60, S.MaxGifFps, 1, 130);
        _numFps.ValueChanged += (_, _) => { if (!_loading) { S.MaxGifFps = _numFps.Value; S.Save(); } };
        stack.Controls.Add(Card("Avançado do LCD", w,
            R("Reenvio", _numRefresh, "Intervalo para reenviar a imagem estática. O painel volta à animação de fábrica se parar de receber quadros."),
            R("Qualidade JPEG", _numQuality, "Qualidade inicial da compressão. Se o quadro não couber no limite de pacotes, cai sozinha até caber."),
            R("Máx. pacotes", _numPackets, "Limite de pacotes de 1 KB por quadro. 10 é o que o app oficial usa; acima disso não foi testado."),
            R("FPS do GIF", _numFps, "Teto de quadros por segundo ao tocar GIF animado.")));

        var btnReconnect = Tip(Theme.FlatButton("Reconectar", Theme.Glyph.Refresh), "Fecha e reabre as conexões USB com a placa-mãe e o LCD.");
        btnReconnect.Click += (_, _) => ThreadPool.QueueUserWorkItem(_ => _hub.Reconnect());
        var btnFolder = Tip(Theme.FlatButton("Pasta de configurações", Theme.Glyph.Folder), "Abre a pasta do settings.json e do log.txt.");
        btnFolder.Click += (_, _) => { try { Directory.CreateDirectory(AppSettings.Directory); Process.Start("explorer.exe", AppSettings.Directory); } catch { } };
        var btnExit = Tip(Theme.GhostButton("Sair do app", Theme.Glyph.Power), "Encerra o app de vez. Fechar a janela só a esconde na bandeja.");
        btnExit.Click += (_, _) => _ctx.ExitApp();
        _lblMem = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Base, Margin = new Padding(0, 10, 0, 2) };
        _tglDetails = new ModernToggle("Mostrar detalhes técnicos") { Margin = new Padding(0, 8, 0, 4) };
        _lblInfo = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, MaximumSize = new Size(w - 40, 0), Margin = new Padding(0, 4, 0, 2), Visible = false };
        _tglDetails.CheckedChanged += (_, _) => _lblInfo.Visible = _tglDetails.Checked;
        stack.Controls.Add(Card("Dispositivos", w, Full(Flow(btnReconnect, btnFolder, btnExit)), Full(_lblMem), Full(_tglDetails), Full(_lblInfo)));

        var v = typeof(MainForm).Assembly.GetName().Version;
        var lblVer = new Label { Text = $"TUF LC III Control {v?.Major}.{v?.Minor}.{v?.Build}", AutoSize = true, Font = Theme.Semibold, ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 4) };
        var btnGit = Theme.GhostButton("Página do projeto no GitHub", Theme.Glyph.Link);
        btnGit.Click += (_, _) => { try { Process.Start(new ProcessStartInfo("https://github.com/MrKitanoX/tuf-lc3-control") { UseShellExecute = true }); } catch { } };
        stack.Controls.Add(Card("Sobre", w,
            Full(lblVer),
            Full(Theme.Note("Fechar a janela só a esconde; o app continua na bandeja. Protocolo do Aura portado do OpenRGB (GPL-2.0); " +
                            "LCD a partir de captura USB pública (liquidctl#936 / usb-rea). Sem relação com a ASUS.", w - 40)),
            Full(btnGit)));
        return stack;
    }

    // =====================================================================================
    // estado
    // =====================================================================================

    void LoadFromSettings()
    {
        RebuildHeaderChecks();
        _segFanMode.SelectedIndex = S.FanUseMulti == true ? 1 : 0;
        int ei = Array.FindIndex(AuraMainboard.Effects, e => e.Mode == S.FanMode);
        _cmbEffect.SelectedIndex = ei < 0 ? 1 : ei;
        int mi = Array.FindIndex(FanEffects.All, e => e.Effect == S.MultiEffect);
        _cmbMulti.SelectedIndex = mi < 0 ? 0 : mi;
        RebuildMultiColors();

        SetFileChip();
        _segMount.SelectedIndex = Math.Clamp((S.LcdMountRotation ?? 0) / 90, 0, 3);
        _segFit.SelectedIndex = (int)S.LcdFit;
        _segRot.SelectedIndex = Math.Clamp(S.LcdRotation / 90, 0, 3);
        _chkFlipH.Checked = S.LcdFlipHorizontal;
        _chkFlipV.Checked = S.LcdFlipVertical;
        _chkClock.Checked = S.OverlayClock;
        _chkSeconds.Checked = S.OverlayClockSeconds;
        _chkDate.Checked = S.OverlayDate;
        _chkTemp.Checked = S.OverlayTemperature;
        _chkOverlayLabel.Checked = S.OverlayShowLabel;
        _segPos.SelectedIndex = S.OverlayPosition switch { OverlayPosition.Top => 0, OverlayPosition.Bottom => 2, _ => 1 };

        LoadStartup();
    }

    void LoadStartup()
    {
        bool was = _loading;
        _loading = true;
        try
        {
            _chkStartupAdmin.Checked = StartupTask.IsEnabled();
            _chkStartup.Checked = _chkStartupAdmin.Checked || StartupRegistry.IsEnabled();
        }
        catch { }
        finally { _loading = was; }
    }

    /// <summary>Usa a tarefa agendada (elevado) ou a chave Run (normal), nunca as duas.</summary>
    void SetStartup(bool enabled, bool elevated)
    {
        try
        {
            if (StartupTask.SetEnabled(enabled && elevated)) StartupRegistry.SetEnabled(enabled && !elevated);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Inicialização", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        LoadStartup(); // mostra o que ficou valendo (o UAC pode ter sido recusado)
    }

    void RefreshStatus()
    {
        if (IsDisposed || _lblFanStatus == null) return;
        var aura = _hub.Aura;
        var lcd = _hub.Lcd;
        var fp = _hub.FanPlayer;
        var p = _hub.Player;

        _pillFans.Set(aura != null ? "Placa-mãe conectada" : "Placa-mãe não encontrada", aura != null);
        _pillLcd.Set(lcd != null ? "LCD conectado" : "LCD não encontrado", lcd != null);
        _lblSideAura.Text = (aura != null ? "●  " : "○  ") + "Placa-mãe (Aura)";
        _lblSideAura.ForeColor = aura != null ? Theme.Ok : Theme.Subtle;
        _lblSideLcd.Text = (lcd != null ? "●  " : "○  ") + "LCD do cooler" + (p.IsRunning ? "  ·  exibindo" : "");
        _lblSideLcd.ForeColor = lcd != null ? Theme.Ok : Theme.Subtle;

        // fans
        bool multi = S.FanUseMulti == true;
        if (aura == null) _lblFanStatus.Text = _hub.AuraError == "" ? "Procurando o controlador..." : _hub.AuraError;
        else if (multi) _lblFanStatus.Text = fp.IsRunning ? $"Rodando · {Quadros(fp.FramesSent)} {(fp.FramesSent == 1 ? "enviado" : "enviados")}" : "Parado · as fans seguem o efeito do controlador";
        else _lblFanStatus.Text = fp.IsRunning
            ? "O multicor está rodando. Aplicar volta ao efeito do controlador."
            : $"{aura.ArgbHeaders} headers ARGB · firmware {aura.Firmware}";
        _btnMulti.Text = fp.IsRunning ? "Parar efeito" : "Iniciar efeito";
        _btnMulti.Glyph = fp.IsRunning ? Theme.Glyph.Stop : Theme.Glyph.Play;
        _btnMulti.Kind = fp.IsRunning ? ButtonKind.Secondary : ButtonKind.Primary;
        _btnMulti.Invalidate();
        if (aura != null && _pnlHeaders.Controls.Count != aura.ArgbHeaders) RebuildHeaderChecks();

        // lcd
        string? missing = S.OverlayTemperature ? CpuTemperature.MissingRequirement() : null;
        _btnTemp.Visible = missing != null;
        _btnTemp.Text = CpuTemperature.IsDriverInstalled() ? "Reabrir como administrador" : "Baixar o driver PawnIO";
        string temp = !S.OverlayTemperature ? "" : missing ?? p.TemperatureStatus;
        if (lcd == null) _lblPlayer.Text = _hub.LcdError == "" ? "Procurando o LCD..." : _hub.LcdError;
        else if (p.IsRunning)
            _lblPlayer.Text = $"Exibindo · {Quadros(p.FramesSent)}" + (p.AcksMissed > 0 ? $" ({p.AcksMissed} sem confirmação)" : "") +
                              $"\nÚltimo quadro {p.LastFrameBytes / 1024.0:0.0} KB, qualidade {p.LastQuality}" + (temp != "" ? "\nCPU: " + temp : "");
        else _lblPlayer.Text = "Parado · o painel mostra a animação de fábrica";
        _btnLcd.Text = p.IsRunning ? "Parar" : "Exibir no LCD";
        _btnLcd.Glyph = p.IsRunning ? Theme.Glyph.Stop : Theme.Glyph.Play;
        _btnLcd.Kind = p.IsRunning ? ButtonKind.Secondary : ButtonKind.Primary;
        _btnLcd.Invalidate();

        _lblInfo.Text = $"Aura: {(aura != null ? $"{aura.DevicePath}\n      firmware {aura.Firmware}, {aura.ArgbHeaders} headers" : "—")}\n" +
                        $"LCD: {(lcd != null ? $"{lcd.ControlPath}\n      {lcd.DataPath}\n      série {lcd.Serial}" : "—")}\n" +
                        $"Configurações: {AppSettings.FilePath}" + (_hub.LastMessage != "" ? $"\nÚltima ação: {_hub.LastMessage}" : "");
        UpdateMemory();
    }

    static string Quadros(long n) => n == 1 ? "1 quadro" : $"{n:N0} quadros";

    void UpdateMemory()
    {
        if (IsDisposed || !Visible) return;
        using var proc = Process.GetCurrentProcess();
        _lblMem.Text = $"Memória em uso: {proc.WorkingSet64 / 1024 / 1024} MB";
    }
}
