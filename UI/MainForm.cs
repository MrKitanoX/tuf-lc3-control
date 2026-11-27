using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;

namespace TufLc3Control.UI;

public sealed class MainForm : Form
{
    const int SidebarWidth = 190;
    const int CardWidth = 620;
    const int LabelWidth = 150;

    readonly DeviceHub _hub;
    readonly TrayContext _ctx;
    AppSettings S => _hub.Settings;
    public bool AllowClose { get; set; }

    // navegacao
    readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    readonly Panel _side = new() { Dock = DockStyle.Left, Width = SidebarWidth, BackColor = Theme.Sidebar };
    readonly List<(Button nav, Control page)> _pages = new();
    Label _lblDot = null!;

    // Fans
    Label _lblAura = null!;
    FlowLayoutPanel _pnlHeaders = null!;
    ModernDropdown _cmbEffect = null!;
    Panel _swFan = null!;
    ModernSlider _sldFan = null!;
    Label _lblFanBright = null!;
    Button _btnFanApply = null!, _btnFanSave = null!;
    // Fans: multicor (modo direto)
    Label _lblMulti = null!;
    ModernDropdown _cmbMulti = null!;
    FlowLayoutPanel _pnlMultiColors = null!;
    ModernSlider _sldSpeed = null!;
    Label _lblSpeed = null!;
    ModernStepper _numLeds = null!;
    Button _btnMultiStart = null!, _btnMultiStop = null!;
    // LCD
    Label _lblLcd = null!, _lblPlayer = null!;
    ModernSlider _sldLcd = null!;
    Label _lblLcdBright = null!;
    TextBox _txtImage = null!;
    ModernDropdown _cmbFit = null!, _cmbRotation = null!, _cmbOverlayPos = null!;
    Panel _swBg = null!, _swOverlay = null!;
    ModernCheck _chkFlipH = null!, _chkFlipV = null!, _chkClock = null!, _chkSeconds = null!, _chkDate = null!, _chkTemp = null!, _chkOverlayLabel = null!;
    ModernStepper _numFont = null!, _numRefresh = null!, _numQuality = null!, _numPackets = null!, _numFps = null!;
    ModernStepper _numZoom = null!, _numOffX = null!, _numOffY = null!, _numDateSize = null!, _numTempSize = null!, _numTextX = null!, _numTextY = null!;
    PictureBox _preview = null!;
    Button _btnLcdStart = null!, _btnLcdStop = null!;
    // Geral
    Label _lblMem = null!, _lblInfo = null!;
    ModernCheck _chkStartup = null!;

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
        ClientSize = new Size(SidebarWidth + CardWidth + 56, 720);
        MinimumSize = new Size(SidebarWidth + CardWidth + 56, 560);
        Font = Theme.Base;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        Controls.Add(_content);
        Controls.Add(_side);
        BuildSidebar();

        AddPage("Fans ARGB", "Cor e efeito dos headers ARGB da placa-mãe", BuildFansPage());
        AddPage("LCD", "Tela de 2,8\" do cooler", BuildLcdPage());
        AddPage("Geral", "Inicialização, ajustes avançados e dispositivos", BuildGeneralPage());
        ShowPage(0);

        _brightDebounce.Tick += (_, _) =>
        {
            _brightDebounce.Stop();
            int v = _sldLcd.Value;
            S.LcdBrightness = v; S.Save();
            ThreadPool.QueueUserWorkItem(_ => { var e = _hub.SetLcdBrightness(v); if (e != null) BeginInvoke(() => SetStatus(_lblLcd, e, false)); });
        };
        _memTimer.Tick += (_, _) => UpdateMemory();
        _memTimer.Start();
        _previewTimer.Tick += (_, _) => { if (Visible && S.OverlayClock && _pages[1].page.Visible) UpdatePreview(); };
        _previewTimer.Start();

        _hub.Changed += () => { try { BeginInvoke(RefreshStatus); } catch { } };
        LoadFromSettings();
        _loading = false;
        Theme.Apply(this);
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

    // ---------------- sidebar e paginas ----------------

    void BuildSidebar()
    {
        var logo = new PictureBox { Image = IconFactory.Draw(36, Theme.Accent), SizeMode = PictureBoxSizeMode.CenterImage, Width = 36, Height = 36, Location = new Point(18, 20), BackColor = Color.Transparent };
        var title = new Label { Text = "TUF LC III", Font = Theme.Title, ForeColor = Theme.Text, AutoSize = true, Location = new Point(60, 16) };
        var sub = new Label { Text = "Control", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, Location = new Point(62, 44) };
        _side.Controls.Add(logo); _side.Controls.Add(title); _side.Controls.Add(sub);

        _lblDot = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted, Location = new Point(18, 0), MaximumSize = new Size(SidebarWidth - 30, 0) };
        _side.Controls.Add(_lblDot);
        _side.Resize += (_, _) => _lblDot.Top = _side.Height - _lblDot.Height - 16;
    }

    void AddPage(string name, string subtitle, Control body)
    {
        int idx = _pages.Count;
        var nav = new Button
        {
            Text = "    " + name, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Font = Theme.Nav,
            ForeColor = Theme.Muted, BackColor = Theme.Sidebar, Width = SidebarWidth - 24, Height = 40,
            Location = new Point(12, 90 + idx * 46), Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
        };
        nav.FlatAppearance.BorderSize = 0;
        nav.FlatAppearance.MouseOverBackColor = Theme.Card;
        nav.Click += (_, _) => ShowPage(idx);
        nav.Paint += (s, e) =>
        {
            var b = (Button)s!;
            if (b.ForeColor == Theme.Text)
            {
                using var br = new SolidBrush(Theme.Accent);
                e.Graphics.FillRectangle(br, 0, 10, 3, b.Height - 20);
            }
        };
        _side.Controls.Add(nav);

        var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false, AutoScroll = true };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(28, 20), Margin = new Padding(0, 0, 0, 24) };
        stack.Controls.Add(new Label { Text = name, Font = Theme.Title, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0) });
        stack.Controls.Add(new Label { Text = subtitle, Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(1, 0, 0, 16) });
        stack.Controls.Add(body);
        page.Controls.Add(stack);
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
            nav.ForeColor = on ? Theme.Text : Theme.Muted;
            nav.BackColor = on ? Theme.Card : Theme.Sidebar;
            nav.Invalidate();
        }
    }

    // ---------------- helpers de layout ----------------

    static FlowLayoutPanel Stack() => new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };

    /// <summary>Linha "rotulo | controle" com dica opcional (aparece ao passar o mouse na linha).</summary>
    sealed record Row(string? Label, Control Control, string? Help);

    static Row R(string label, Control c, string? help = null) => new(label, c, help);
    static Row Full(Control c, string? help = null) => new(null, c, help);

    static Panel Card(string? heading, params Row[] rows)
    {
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Width = CardWidth - 32, Margin = new Padding(0) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LabelWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, CardWidth - 32 - LabelWidth));
        if (heading != null)
        {
            var h = new Label { Text = heading, Font = Theme.Heading, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(3, 0, 3, 10) };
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
                var lbl = Theme.Label(r.Label, muted: true);
                lbl.Margin = new Padding(3, 9, 3, 3);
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
        return Theme.CardPanel(CardWidth, t);
    }

    /// <summary>Marquinha "i" discreta ao lado do rotulo, sinal de que ha dica ao passar o mouse.</summary>
    static Control InfoMark()
    {
        var l = new Label { Width = 14, Height = 14, Margin = new Padding(0, 12, 0, 0), BackColor = Theme.Card, Cursor = Cursors.Help };
        l.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(110, 112, 128), 1.2f);
            e.Graphics.DrawEllipse(pen, 0.8f, 0.8f, 12, 12);
            using var f = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, "i", f, new Rectangle(0, 0, 14, 14), Color.FromArgb(150, 152, 168), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        return l;
    }

    static FlowLayoutPanel Flow(params Control[] controls)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0) };
        foreach (var c in controls) f.Controls.Add(c);
        return f;
    }

    /// <summary>Controle com uma dica propria (ex.: botao).</summary>
    static T Tip<T>(T c, string help) where T : Control { HelpPopup.Attach(c, help, c); return c; }

    static Label Inline(string text) => new() { Text = text, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Base, Margin = new Padding(4, 8, 2, 3) };

    Panel Swatch(Color c, Action<Color> onPick)
    {
        var p = new Panel { Width = 48, Height = 30, BackColor = Theme.Card, Cursor = Cursors.Hand, Margin = new Padding(3, 3, 10, 3) };
        p.Tag = c;
        p.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, p.Width - 1, p.Height - 1), 5);
            using var br = new SolidBrush((Color)p.Tag!);
            e.Graphics.FillPath(br, path);
            using var pen = new Pen(Theme.InputBorder);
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

    static Label Status() => new() { AutoSize = true, Font = Theme.Base, Margin = new Padding(3, 2, 3, 2), MaximumSize = new Size(CardWidth - 40, 0) };

    static void SetStatus(Label l, string text, bool ok)
    {
        l.Text = "●  " + text;
        l.ForeColor = ok ? Theme.Ok : Theme.Warn;
    }

    static ModernSlider Slider(int value) => new() { Minimum = 0, Maximum = 100, Value = value, Width = 330, Margin = new Padding(0, 3, 6, 0) };

    static ModernCheck Check(string text, bool isChecked = false) => new() { Text = text, Checked = isChecked };

    // ---------------- pagina Fans ----------------

    Control BuildFansPage()
    {
        var stack = Stack();
        _lblAura = Status();

        _pnlHeaders = Flow();
        _pnlHeaders.Margin = new Padding(0, 3, 0, 0);

        _cmbEffect = new ModernDropdown(330, AuraMainboard.Effects);
        _cmbEffect.SelectedIndexChanged += (_, _) =>
        {
            if (_loading) return;
            var e = (AuraEffectInfo)_cmbEffect.SelectedItem!;
            S.FanMode = e.Mode; S.Save();
            _swFan.Enabled = e.UsaCor; _sldFan.Enabled = e.UsaCor;
        };

        _swFan = Swatch(AppSettings.ParseColor(S.FanColor, Color.OrangeRed), c =>
        {
            S.FanColor = AppSettings.ToHex(c); S.Save(); _ctx.UpdateTrayColor(c);
        });
        var presets = Flow();
        presets.Margin = new Padding(6, 0, 0, 0);
        foreach (var (name, col) in new[] { ("Vermelho", Color.Red), ("Laranja", Color.FromArgb(255, 60, 0)), ("Amarelo", Color.Gold), ("Verde", Color.Lime), ("Ciano", Color.Cyan), ("Azul", Color.FromArgb(40, 90, 255)), ("Roxo", Color.FromArgb(150, 40, 255)), ("Rosa", Color.DeepPink), ("Branco", Color.White) })
        {
            var dot = new Panel { Width = 26, Height = 30, Cursor = Cursors.Hand, BackColor = Theme.Card, Margin = new Padding(1, 3, 1, 3) };
            dot.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var br = new SolidBrush(col);
                e.Graphics.FillEllipse(br, 3, 5, 20, 20);
                using var pen = new Pen(Color.FromArgb(60, 255, 255, 255));
                e.Graphics.DrawEllipse(pen, 3, 5, 20, 20);
            };
            dot.Click += (_, _) => { SetSwatch(_swFan, col); S.FanColor = AppSettings.ToHex(col); S.Save(); _ctx.UpdateTrayColor(col); };
            HelpPopup.Attach(dot, name, dot);
            presets.Controls.Add(dot);
        }

        _sldFan = Slider(S.FanBrightness);
        _lblFanBright = Inline(S.FanBrightness + " %");
        _lblFanBright.ForeColor = Theme.Text;
        _sldFan.ValueChanged += (_, _) => { _lblFanBright.Text = _sldFan.Value + " %"; if (!_loading) { S.FanBrightness = _sldFan.Value; S.Save(); } };

        _btnFanApply = Theme.FlatButton("Aplicar agora");
        _btnFanApply.Click += (_, _) => ApplyFans(false);
        _btnFanSave = Theme.PrimaryButton("Aplicar e salvar no controlador");
        _btnFanSave.Click += (_, _) => ApplyFans(true);

        var chkAuto = Check("Reaplicar este efeito quando o app iniciar", S.FansAutoApply);
        chkAuto.Margin = new Padding(3, 10, 3, 3);
        chkAuto.CheckedChanged += (_, _) => { S.FansAutoApply = chkAuto.Checked; S.Save(); };

        stack.Controls.Add(Card(null, Full(_lblAura)));
        stack.Controls.Add(Card("Efeito",
            R("Headers ARGB", _pnlHeaders, "Conectores ARGB (3 pinos) da placa-mãe que recebem o efeito. As fans do cooler estão no header onde o cabo foi ligado; se não souber qual, deixe todos marcados."),
            R("Efeito", _cmbEffect, "Animação executada pelo próprio chip Aura da placa. Efeitos com arco-íris ou ciclo de cores ignoram a cor escolhida."),
            R("Cor", Flow(_swFan, presets), "Cor usada pelos efeitos de cor única (estático, respiração, piscar, perseguição…). Clique no retângulo para escolher qualquer cor ou numa das bolinhas."),
            R("Brilho", Flow(_sldFan, _lblFanBright), "Escurece a cor escolhida (0 a 100 %). Não afeta efeitos sem cor, como arco-íris e ciclo de cores: o protocolo não tem brilho para eles.")));
        stack.Controls.Add(Card("Aplicar",
            Full(Flow(Tip(_btnFanApply, "Envia o efeito ao controlador sem gravar. Vale até a placa ficar sem energia."),
                      Tip(_btnFanSave, "Envia e grava na memória do chip Aura. O efeito continua após reiniciar e com o app fechado."))),
            Full(chkAuto, "Reenvia o efeito das configurações sempre que o app abre. Útil se você não quis gravar no controlador."),
            Full(Theme.Note("Gravar no controlador persiste na placa-mãe: as fans mantêm o efeito após reiniciar, mesmo sem o app. " +
                            "O brilho escala a cor; efeitos sem cor (arco-íris, ciclo) não têm brilho neste protocolo."))));

        // ----- efeito multicor (modo direto) -----
        _lblMulti = Status();
        _cmbMulti = new ModernDropdown(330, FanEffects.All);
        _cmbMulti.SelectedIndexChanged += (_, _) => { if (_loading) return; S.MultiEffect = ((MultiEffectInfo)_cmbMulti.SelectedItem!).Effect; S.Save(); RestartMultiIfRunning(); };

        _pnlMultiColors = Flow();
        var btnAddColor = Theme.FlatButton("+");
        btnAddColor.Padding = new Padding(8, 2, 8, 2);
        btnAddColor.Click += (_, _) =>
        {
            if (S.MultiColors.Length >= 8) return;
            using var dlg = new ColorDialog { Color = Color.Cyan, FullOpen = true, AnyColor = true };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            S.MultiColors = S.MultiColors.Append(AppSettings.ToHex(dlg.Color)).ToArray(); S.Save();
            RebuildMultiColors(); RestartMultiIfRunning();
        };
        var btnRemoveColor = Theme.FlatButton("−");
        btnRemoveColor.Padding = new Padding(8, 2, 8, 2);
        btnRemoveColor.Click += (_, _) =>
        {
            if (S.MultiColors.Length <= 1) return;
            S.MultiColors = S.MultiColors.Take(S.MultiColors.Length - 1).ToArray(); S.Save();
            RebuildMultiColors(); RestartMultiIfRunning();
        };
        HelpPopup.Attach(btnAddColor, "Adiciona uma cor (até 8).", btnAddColor);
        HelpPopup.Attach(btnRemoveColor, "Remove a última cor.", btnRemoveColor);

        _sldSpeed = Slider(S.MultiSpeed);
        _sldSpeed.Minimum = 1;
        _lblSpeed = Inline(S.MultiSpeed.ToString());
        _lblSpeed.ForeColor = Theme.Text;
        _sldSpeed.ValueChanged += (_, _) => { _lblSpeed.Text = _sldSpeed.Value.ToString(); if (!_loading) { S.MultiSpeed = _sldSpeed.Value; S.Save(); } };
        _sldSpeed.DragCompleted += (_, _) => RestartMultiIfRunning();

        _numLeds = new ModernStepper(1, 240, S.LedsPerHeader, 1, 110);
        _numLeds.ValueChanged += (_, _) => { if (_loading) return; S.LedsPerHeader = _numLeds.Value; S.Save(); RestartMultiIfRunning(); };

        _btnMultiStart = Theme.PrimaryButton("Iniciar efeito multicor");
        _btnMultiStart.Click += (_, _) => StartMulti();
        _btnMultiStop = Theme.FlatButton("Parar e voltar ao efeito do controlador");
        _btnMultiStop.Click += (_, _) => ThreadPool.QueueUserWorkItem(_ => { _hub.StopMultiFans(); BeginInvoke(RefreshStatus); });
        var chkMultiAuto = Check("Iniciar o efeito multicor ao abrir o app", S.MultiAutoStart);
        chkMultiAuto.Margin = new Padding(3, 10, 3, 3);
        chkMultiAuto.CheckedChanged += (_, _) => { S.MultiAutoStart = chkMultiAuto.Checked; S.Save(); };

        stack.Controls.Add(Card("Efeito multicor (calculado pelo app)",
            Full(_lblMulti),
            R("Efeito", _cmbMulti, "Animações com várias cores, calculadas pelo app e enviadas LED a LED (modo direto). Precisam do app aberto; ele fica na bandeja."),
            R("Cores", Flow(_pnlMultiColors, btnAddColor, btnRemoveColor), "Lista de cores do efeito, na ordem. Clique numa cor para trocá-la; + adiciona e − remove a última."),
            R("Velocidade", Flow(_sldSpeed, _lblSpeed), "Velocidade da animação (1 lenta, 100 rápida). Não vale para Gradiente e Segmentos, que são fixos."),
            R("LEDs por header", _numLeds, "Quantas LEDs o app anima em cada header. Se parte das fans ficar apagada, aumente; se o efeito \"passar\" das fans, diminua. Usa também os headers marcados e o brilho acima."),
            Full(Flow(Tip(_btnMultiStart, "Coloca os headers em modo direto e começa a animação com as cores escolhidas."),
                      Tip(_btnMultiStop, "Para a animação e reenvia o efeito de cor única configurado no controlador."))),
            Full(chkMultiAuto, "Começa a animação multicor sozinho quando o app abre."),
            Full(Theme.Note("O chip Aura só grava efeitos de uma cor por header; os efeitos multicor existem enquanto o app estiver aberto. " +
                            "Ao sair do app, o efeito do controlador é reenviado para as fans não ficarem paradas no último quadro."))));
        return stack;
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
            });
            sw.Width = 34; sw.Margin = new Padding(3, 3, 4, 3);
            _pnlMultiColors.Controls.Add(sw);
        }
    }

    void RestartMultiIfRunning()
    {
        if (_hub.FanPlayer.IsRunning) StartMulti();
    }

    void StartMulti()
    {
        _btnMultiStart.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var err = _hub.StartMultiFans();
            BeginInvoke(() =>
            {
                _btnMultiStart.Enabled = true;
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
            var chk = Check($"ARGB {i + 1}", S.FanHeaders.Contains(i));
            chk.CheckedChanged += (_, _) =>
            {
                var set = S.FanHeaders.ToHashSet();
                if (chk.Checked) set.Add(idx); else set.Remove(idx);
                S.FanHeaders = set.OrderBy(x => x).ToArray(); S.Save();
            };
            _pnlHeaders.Controls.Add(chk);
        }
    }

    // ---------------- pagina LCD ----------------

    Control BuildLcdPage()
    {
        var stack = Stack();
        _lblLcd = Status();

        _sldLcd = Slider(S.LcdBrightness);
        _lblLcdBright = Inline(S.LcdBrightness + " %");
        _lblLcdBright.ForeColor = Theme.Text;
        _sldLcd.ValueChanged += (_, _) =>
        {
            _lblLcdBright.Text = _sldLcd.Value + " %";
            if (_loading) return;
            _brightDebounce.Stop(); _brightDebounce.Start();
        };

        _txtImage = new TextBox { ReadOnly = true, Width = 212, Margin = new Padding(3, 5, 8, 3) };
        var btnPick = Theme.FlatButton("Escolher…");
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
                _txtImage.Text = dlg.FileName;
                Changed();
            }
        };
        var btnClear = Theme.FlatButton("Limpar");
        btnClear.Click += (_, _) => { S.LcdImagePath = null; S.Save(); _txtImage.Text = ""; Changed(); };

        _cmbFit = new ModernDropdown(240, "Preencher (cortar bordas)", "Caber inteira (bordas de fundo)", "Esticar");
        _cmbFit.SelectedIndexChanged += (_, _) => { if (_loading) return; S.LcdFit = (LcdFit)_cmbFit.SelectedIndex; S.Save(); Changed(); };
        _swBg = Swatch(AppSettings.ParseColor(S.LcdBackgroundColor, Color.Black), c => { S.LcdBackgroundColor = AppSettings.ToHex(c); S.Save(); Changed(); });

        _cmbRotation = new ModernDropdown(100, "0°", "90°", "180°", "270°");
        _cmbRotation.SelectedIndexChanged += (_, _) => { if (_loading) return; S.LcdRotation = _cmbRotation.SelectedIndex * 90; S.Save(); Changed(); };
        _chkFlipH = Check("Espelhar horizontal");
        _chkFlipH.Margin = new Padding(10, 7, 14, 3);
        _chkFlipH.CheckedChanged += (_, _) => { if (_loading) return; S.LcdFlipHorizontal = _chkFlipH.Checked; S.Save(); Changed(); };
        _chkFlipV = Check("Espelhar vertical");
        _chkFlipV.Margin = new Padding(3, 7, 3, 3);
        _chkFlipV.CheckedChanged += (_, _) => { if (_loading) return; S.LcdFlipVertical = _chkFlipV.Checked; S.Save(); Changed(); };

        _chkClock = Check("Relógio");
        _chkClock.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayClock = _chkClock.Checked; S.Save(); Changed(); };
        _chkSeconds = Check("Segundos");
        _chkSeconds.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayClockSeconds = _chkSeconds.Checked; S.Save(); Changed(); };
        _chkDate = Check("Data");
        _chkDate.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayDate = _chkDate.Checked; S.Save(); Changed(); };
        _chkTemp = Check("Temperatura da CPU");
        _chkTemp.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayTemperature = _chkTemp.Checked; S.Save(); Changed(); };
        _chkOverlayLabel = Check("Rótulo \"CPU\"");
        _chkOverlayLabel.CheckedChanged += (_, _) => { if (_loading) return; S.OverlayShowLabel = _chkOverlayLabel.Checked; S.Save(); Changed(); };
        foreach (var c in new[] { _chkClock, _chkSeconds, _chkDate, _chkTemp, _chkOverlayLabel }) c.Margin = new Padding(3, 7, 14, 3);

        _cmbOverlayPos = new ModernDropdown(96, "Centro", "Acima", "Abaixo");
        _cmbOverlayPos.SelectedIndexChanged += (_, _) => { if (_loading) return; S.OverlayPosition = (OverlayPosition)_cmbOverlayPos.SelectedIndex; S.Save(); Changed(); };
        _numFont = new ModernStepper(8, 240, S.OverlayFontSize, 4, 82);
        _numFont.ValueChanged += (_, _) => { if (_loading) return; S.OverlayFontSize = _numFont.Value; S.Save(); Changed(); };
        _swOverlay = Swatch(AppSettings.ParseColor(S.OverlayColor, Color.White), c => { S.OverlayColor = AppSettings.ToHex(c); S.Save(); Changed(); });

        ModernStepper Step(int min, int max, int value, int inc, int width, Action<int> set, string suffix = "")
        {
            var st = new ModernStepper(min, max, value, inc, width) { Suffix = suffix };
            st.ValueChanged += (_, _) => { if (_loading) return; set(st.Value); S.Save(); Changed(); };
            return st;
        }
        _numZoom = Step(10, 400, S.LcdZoom, 5, 104, v => S.LcdZoom = v, " %");
        _numOffX = Step(-320, 320, S.LcdOffsetX, 4, 96, v => S.LcdOffsetX = v);
        _numOffY = Step(-320, 320, S.LcdOffsetY, 4, 96, v => S.LcdOffsetY = v);
        _numDateSize = Step(8, 240, S.OverlayDateSize, 2, 82, v => S.OverlayDateSize = v);
        _numTempSize = Step(8, 240, S.OverlayTempSize, 2, 82, v => S.OverlayTempSize = v);
        _numTextX = Step(-320, 320, S.OverlayOffsetX, 4, 86, v => S.OverlayOffsetX = v);
        _numTextY = Step(-320, 320, S.OverlayOffsetY, 4, 86, v => S.OverlayOffsetY = v);

        _btnLcdStart = Theme.PrimaryButton("Exibir no LCD");
        _btnLcdStart.Click += (_, _) => StartLcd();
        _btnLcdStop = Theme.FlatButton("Parar");
        _btnLcdStop.Click += (_, _) => { _hub.StopLcd(); RefreshStatus(); };
        var chkAuto = Check("Exibir ao iniciar o app", S.LcdAutoStart);
        chkAuto.Margin = new Padding(14, 8, 3, 3);
        chkAuto.CheckedChanged += (_, _) => { S.LcdAutoStart = chkAuto.Checked; S.Save(); };

        _preview = new PictureBox { Width = 200, Height = 200, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black, Margin = new Padding(3, 6, 16, 3) };
        _preview.Paint += (_, e) => { using var pen = new Pen(Theme.InputBorder); e.Graphics.DrawRectangle(pen, 0, 0, _preview.Width - 1, _preview.Height - 1); };
        _lblPlayer = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, MaximumSize = new Size(220, 0), Margin = new Padding(3, 8, 3, 3) };

        stack.Controls.Add(Card(null,
            Full(_lblLcd),
            R("Brilho", Flow(_sldLcd, _lblLcdBright), "Brilho do painel (0 apaga a tela). Aplicado ao soltar o controle e reaplicado quando o cooler reconecta.")));
        stack.Controls.Add(Card("Conteúdo",
            R("Imagem ou GIF", Flow(_txtImage, btnPick, btnClear), "PNG, JPG, BMP ou GIF. GIF animado é tocado com os atrasos do próprio arquivo (até 400 quadros). Limpar deixa só a cor de fundo."),
            R("Ajuste e fundo", Flow(_cmbFit, _swBg), "Preencher corta as bordas mantendo a proporção; Caber mostra a imagem inteira com bordas na cor de fundo; Esticar deforma para 320×320. O retângulo é a cor de fundo."),
            R("Zoom e posição", Flow(_numZoom, Inline("X"), _numOffX, Inline("Y"), _numOffY), "Zoom da imagem em porcentagem sobre o ajuste escolhido e deslocamento em pixels (X positivo = direita, Y positivo = baixo)."),
            R("Rotação", Flow(_cmbRotation, _chkFlipH, _chkFlipV), "Gira ou espelha o quadro final, texto incluído. Para coolers montados de lado ou de cabeça para baixo.")));
        stack.Controls.Add(Card("Texto sobre a imagem",
            R("Mostrar", Flow(_chkClock, _chkSeconds, _chkDate, _chkTemp, _chkOverlayLabel), "Relógio (hora:minuto), segundos, data e temperatura da CPU desenhados sobre a imagem. Sem imagem, aparecem sobre a cor de fundo. A temperatura exige executar o app como administrador."),
            R("Tamanhos", Flow(Inline("hora"), _numFont, Inline("data"), _numDateSize, Inline("temp."), _numTempSize), "Tamanho da fonte, em pixels, do relógio, da data e da temperatura (o rótulo CPU acompanha a temperatura)."),
            R("Posição", Flow(_cmbOverlayPos, Inline("X"), _numTextX, Inline("Y"), _numTextY, _swOverlay), "Posição do bloco de texto no painel, deslocamento fino em pixels e cor do texto.")));
        stack.Controls.Add(Card("Exibição",
            Full(Flow(Tip(_btnLcdStart, "Começa a enviar quadros ao painel continuamente."),
                      Tip(_btnLcdStop, "Interrompe o envio; o painel volta à animação padrão de fábrica."),
                      Tip(chkAuto, "Começa a exibir sozinho quando o app abre (ideal junto com Iniciar com o Windows)."))),
            R("Prévia", Flow(_preview, _lblPlayer), "Como o quadro 320×320 será enviado ao LCD, com temperatura de exemplo 47°C. Ao lado, o estado do envio e o tamanho do último quadro.")));
        return stack;
    }

    /// <summary>Apos mudar conteudo/estilo: atualiza a previa e reinicia a exibicao se estiver ativa.</summary>
    void Changed()
    {
        UpdatePreview();
        if (_hub.Player.IsRunning) StartLcd();
    }

    void StartLcd()
    {
        _btnLcdStart.Enabled = false;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            var err = _hub.StartLcd();
            BeginInvoke(() =>
            {
                _btnLcdStart.Enabled = true;
                if (err != null) MessageBox.Show(this, err, "LCD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RefreshStatus();
            });
        });
    }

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
            var old = _preview.Image;
            _preview.Image = frame;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            _lblPlayer.Text = "prévia indisponível: " + ex.Message;
        }
    }

    // ---------------- pagina Geral ----------------

    Control BuildGeneralPage()
    {
        var stack = Stack();

        _chkStartup = Check("Iniciar com o Windows");
        _chkStartup.CheckedChanged += (_, _) =>
        {
            if (_loading) return;
            try { StartupRegistry.SetEnabled(_chkStartup.Checked); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Inicialização", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        var chkMin = Check("Iniciar minimizado na bandeja", S.StartMinimized);
        chkMin.CheckedChanged += (_, _) => { S.StartMinimized = chkMin.Checked; S.Save(); };
        _chkStartup.Margin = chkMin.Margin = new Padding(3, 6, 3, 6);

        _numRefresh = new ModernStepper(50, 10000, S.StaticRefreshMs, 50, 120) { Suffix = " ms" };
        _numRefresh.ValueChanged += (_, _) => { if (!_loading) { S.StaticRefreshMs = _numRefresh.Value; S.Save(); } };
        _numQuality = new ModernStepper(10, 100, S.JpegQuality, 5, 100);
        _numQuality.ValueChanged += (_, _) => { if (!_loading) { S.JpegQuality = _numQuality.Value; S.Save(); } };
        _numPackets = new ModernStepper(1, 64, S.MaxPackets, 1, 100);
        _numPackets.ValueChanged += (_, _) => { if (!_loading) { S.MaxPackets = _numPackets.Value; S.Save(); } };
        _numFps = new ModernStepper(1, 60, S.MaxGifFps, 1, 100);
        _numFps.ValueChanged += (_, _) => { if (!_loading) { S.MaxGifFps = _numFps.Value; S.Save(); } };

        var btnReconnect = Theme.FlatButton("Reconectar dispositivos");
        btnReconnect.Click += (_, _) => ThreadPool.QueueUserWorkItem(_ => _hub.Reconnect());
        var btnFolder = Theme.FlatButton("Abrir pasta de configurações");
        btnFolder.Click += (_, _) => { try { Directory.CreateDirectory(AppSettings.Directory); Process.Start("explorer.exe", AppSettings.Directory); } catch { } };
        var btnExit = Theme.FlatButton("Sair do app");
        btnExit.Click += (_, _) => _ctx.ExitApp();

        _lblMem = Theme.Label("");
        _lblMem.Margin = new Padding(3, 10, 3, 2);
        _lblInfo = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, MaximumSize = new Size(CardWidth - 40, 0), Margin = new Padding(3) };

        stack.Controls.Add(Card("Inicialização",
            Full(_chkStartup, "Cria a entrada TufLc3Control na chave Run do usuário atual. Sem serviço nem tarefa agendada; desmarque para remover."),
            Full(chkMin, "Abre direto na bandeja, sem mostrar esta janela. Clique duplo no ícone da bandeja abre o painel.")));
        stack.Controls.Add(Card("Avançado do LCD",
            R("Reenvio da imagem", _numRefresh, "Intervalo para reenviar a imagem estática. O painel volta à animação de fábrica se parar de receber quadros; o app oficial envia dezenas por segundo."),
            R("Qualidade JPEG", _numQuality, "Qualidade inicial da compressão (10 a 100). Se o quadro não couber no limite de pacotes, a qualidade cai automaticamente até caber."),
            R("Máx. pacotes", _numPackets, "Limite de pacotes de 1 KB por quadro. 10 é o que o app oficial usa; valores maiores não foram observados e podem ser recusados pelo painel."),
            R("FPS máx. do GIF", _numFps, "Teto de quadros por segundo ao tocar GIF animado, para poupar USB e CPU.")));
        stack.Controls.Add(Card("Dispositivos",
            Full(Flow(Tip(btnReconnect, "Fecha e reabre as conexões USB com o Aura e com o LCD."),
                      Tip(btnFolder, "Abre a pasta do settings.json e do log.txt."),
                      Tip(btnExit, "Encerra o app de vez. Fechar a janela só a esconde na bandeja."))),
            Full(_lblMem), Full(_lblInfo)));
        stack.Controls.Add(Card("Sobre",
            Full(Theme.Note("Fechar a janela só a esconde; o app continua na bandeja. Use \"Sair do app\" para encerrar.\n" +
                            "Protocolos: Aura USB portado do OpenRGB (GPL-2.0); LCD a partir de captura USB pública (liquidctl#936 / usb-rea). " +
                            "Sem relação com a ASUS."))));
        return stack;
    }

    // ---------------- estado ----------------

    void LoadFromSettings()
    {
        RebuildHeaderChecks();
        int ei = Array.FindIndex(AuraMainboard.Effects, e => e.Mode == S.FanMode);
        _cmbEffect.SelectedIndex = ei < 0 ? 1 : ei;
        var eff = AuraMainboard.Effects[_cmbEffect.SelectedIndex];
        _swFan.Enabled = eff.UsaCor; _sldFan.Enabled = eff.UsaCor;
        int mi = Array.FindIndex(FanEffects.All, e => e.Effect == S.MultiEffect);
        _cmbMulti.SelectedIndex = mi < 0 ? 0 : mi;
        RebuildMultiColors();

        _txtImage.Text = S.LcdImagePath ?? "";
        _cmbFit.SelectedIndex = (int)S.LcdFit;
        _cmbRotation.SelectedIndex = Math.Clamp(S.LcdRotation / 90, 0, 3);
        _chkFlipH.Checked = S.LcdFlipHorizontal;
        _chkFlipV.Checked = S.LcdFlipVertical;
        _chkClock.Checked = S.OverlayClock;
        _chkSeconds.Checked = S.OverlayClockSeconds;
        _chkDate.Checked = S.OverlayDate;
        _chkTemp.Checked = S.OverlayTemperature;
        _chkOverlayLabel.Checked = S.OverlayShowLabel;
        _cmbOverlayPos.SelectedIndex = (int)S.OverlayPosition;

        try { _chkStartup.Checked = StartupRegistry.IsEnabled(); } catch { }
    }

    void RefreshStatus()
    {
        if (IsDisposed) return;
        var aura = _hub.Aura;
        if (aura != null)
        {
            SetStatus(_lblAura, $"Controlador Aura conectado · firmware {aura.Firmware} · {aura.ArgbHeaders} headers ARGB", true);
            if (_pnlHeaders.Controls.Count != aura.ArgbHeaders) RebuildHeaderChecks();
        }
        else SetStatus(_lblAura, "Aura: " + (_hub.AuraError == "" ? "procurando..." : _hub.AuraError), false);

        var fp = _hub.FanPlayer;
        if (fp.IsRunning) SetStatus(_lblMulti, $"Multicor {fp.Status} · {fp.FramesSent} quadros enviados", true);
        else { _lblMulti.Text = "○  Multicor parado · as fans seguem o efeito do controlador"; _lblMulti.ForeColor = Theme.Muted; }
        _btnMultiStop.Enabled = fp.IsRunning;

        var lcd = _hub.Lcd;
        if (lcd != null)
            SetStatus(_lblLcd, $"LCD conectado · série {lcd.Serial} · quadros {lcd.FramesSent} / acks {lcd.AcksReceived}", true);
        else
            SetStatus(_lblLcd, "LCD: " + (_hub.LcdError == "" ? "procurando..." : _hub.LcdError), false);

        var p = _hub.Player;
        string temp = p.TemperatureStatus;
        _lblPlayer.Text = $"Estado: {p.Status}\nÚltimo quadro: {p.LastFrameBytes} bytes (q={p.LastQuality}, {Lc3Lcd.PacketsFor(p.LastFrameBytes)} pacotes)\n" +
                          $"Enviados: {p.FramesSent} · sem ack: {p.AcksMissed}" + (temp != "" ? "\nCPU: " + temp : "");
        _btnLcdStop.Enabled = p.IsRunning;

        _lblDot.Text = $"{(aura != null ? "●" : "○")} Aura    {(lcd != null ? "●" : "○")} LCD" + (p.IsRunning ? "\n▶ " + p.Status : "");
        _lblDot.ForeColor = aura != null && lcd != null ? Theme.Ok : Theme.Muted;
        _lblDot.Top = _side.Height - _lblDot.Height - 16;

        _lblInfo.Text = $"Aura: {(aura != null ? aura.DevicePath : "—")}\nLCD: {(lcd != null ? lcd.ControlPath + "\n       " + lcd.DataPath : "—")}\n" +
                        $"Configurações: {AppSettings.FilePath}\n{(_hub.LastMessage != "" ? "Última ação: " + _hub.LastMessage : "")}";
        UpdateMemory();
    }

    void UpdateMemory()
    {
        if (IsDisposed || !Visible) return;
        using var proc = Process.GetCurrentProcess();
        _lblMem.Text = $"Memória do processo: {proc.WorkingSet64 / 1024 / 1024} MB (working set) · {proc.PrivateMemorySize64 / 1024 / 1024} MB (privada)";
    }
}
