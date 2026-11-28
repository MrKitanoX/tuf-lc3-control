using System.Drawing;
using System.Drawing.Drawing2D;
using TufLc3Control.Imaging;

namespace TufLc3Control.UI;

public enum ButtonKind { Primary, Secondary, Ghost }

/// <summary>Botao arredondado desenhado no tema, com icone opcional (Segoe Fluent Icons).</summary>
public sealed class ModernButton : Button
{
    bool _hover, _down;
    public ButtonKind Kind { get; set; }
    public string? Glyph { get; set; }
    public int FixedWidth { get; set; }

    public ModernButton(string text, ButtonKind kind = ButtonKind.Secondary, string? glyph = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Text = text; Kind = kind; Glyph = glyph;
        Font = Theme.Semibold; Cursor = Cursors.Hand; AutoSize = true; Height = 36;
        Margin = new Padding(0, 4, 8, 4); FlatStyle = FlatStyle.Flat; UseVisualStyleBackColor = false;
        FlatAppearance.BorderSize = 0;
    }

    public override Size GetPreferredSize(Size proposed)
    {
        if (FixedWidth > 0) return new Size(FixedWidth, 36);
        var ts = TextRenderer.MeasureText(Text, Font);
        int w = ts.Width + 32 + (Glyph != null ? 24 : 0);
        return new Size(Math.Max(w, 44), 36);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        Color bg, fg;
        switch (Kind)
        {
            case ButtonKind.Primary:
                bg = !Enabled ? Theme.Input : _down ? Theme.AccentPressed : _hover ? Theme.AccentHover : Theme.Accent;
                fg = Enabled ? Color.White : Theme.Subtle;
                break;
            case ButtonKind.Ghost:
                bg = _down ? Theme.InputHover : _hover ? Theme.Input : Theme.BackOf(this);
                fg = Enabled ? Theme.Text : Theme.Subtle;
                break;
            default:
                bg = _down ? Theme.InputBorder : _hover ? Theme.InputHover : Theme.Input;
                fg = Enabled ? Theme.Text : Theme.Subtle;
                break;
        }
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
        using (var br = new SolidBrush(bg))
            g.FillPath(br, path);

        var textSize = TextRenderer.MeasureText(Text, Font);
        int glyphW = Glyph != null ? 22 : 0;
        int x = (Width - textSize.Width - glyphW) / 2;
        if (Glyph == Theme.Glyph.Stop)
        {
            // quadrado cheio: o glifo "Stop" da fonte e so um contorno e parece uma caixa de selecao
            using var sq = Theme.RoundedRect(new RectangleF(x + 5, Height / 2f - 5, 10, 10), 2);
            using var sb = new SolidBrush(fg);
            g.FillPath(sb, sq);
            x += glyphW;
        }
        else if (Glyph != null)
        {
            TextRenderer.DrawText(g, Glyph, Theme.Icon, new Rectangle(x, 0, 20, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            x += glyphW;
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
}

/// <summary>Chave liga/desliga no estilo Windows 11 (mantem a API de CheckBox).</summary>
public sealed class ModernToggle : CheckBox
{
    float _pos; // 0 desligado .. 1 ligado (animado)
    readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    bool _hover;

    public ModernToggle(string text, bool isChecked = false)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        Text = text; Checked = isChecked; _pos = isChecked ? 1 : 0;
        AutoSize = true; Cursor = Cursors.Hand; ForeColor = Theme.Text; Font = Theme.Base; Margin = new Padding(0, 6, 12, 6);
        _anim.Tick += (_, _) =>
        {
            float target = Checked ? 1 : 0;
            _pos += Math.Sign(target - _pos) * 0.2f;
            if (Math.Abs(target - _pos) < 0.2f) { _pos = target; _anim.Stop(); }
            Invalidate();
        };
    }

    public override Size GetPreferredSize(Size proposed)
    {
        var ts = TextRenderer.MeasureText(Text, Font);
        return new Size(ts.Width + 54, Math.Max(24, ts.Height + 4));
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (IsHandleCreated && Visible) _anim.Start(); else { _pos = Checked ? 1 : 0; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        var track = new RectangleF(1, (Height - 20) / 2f, 40, 20);
        var on = Enabled ? Theme.Accent : Theme.InputBorder;
        var off = _hover ? Theme.InputHover : Theme.Input;
        using (var path = Theme.RoundedRect(track, 10))
        {
            using var br = new SolidBrush(Theme.Blend(off, on, _pos));
            g.FillPath(br, path);
            if (_pos < 0.5f) { using var pen = new Pen(Theme.InputBorder); g.DrawPath(pen, path); }
        }
        float knob = 14, kx = track.X + 3 + (track.Width - knob - 6) * _pos;
        using (var kb = new SolidBrush(_pos > 0.5f ? Color.White : Theme.Muted))
            g.FillEllipse(kb, kx, track.Y + 3, knob, knob);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(50, 0, Width - 50, Height), Enabled ? ForeColor : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
}

/// <summary>Seletor segmentado (pilulas lado a lado) para escolhas curtas.</summary>
public sealed class SegmentedControl : Control
{
    readonly string[] _items;
    int _selected = -1, _hover = -1;
    public event EventHandler? SelectedIndexChanged;

    public SegmentedControl(params string[] items)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _items = items; Font = Theme.Semibold; Height = 34; Cursor = Cursors.Hand; Margin = new Padding(0, 2, 8, 2); TabStop = true;
        int w = 6;
        foreach (var s in items) w += Math.Max(56, TextRenderer.MeasureText(s, Font).Width + 26);
        Width = w;
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < -1 || value >= _items.Length || value == _selected) return;
            _selected = value; Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    RectangleF Segment(int i)
    {
        float w = (Width - 6f) / _items.Length;
        return new RectangleF(3 + i * w, 3, w, Height - 6);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9))
        using (var br = new SolidBrush(Theme.Input))
            g.FillPath(br, path);
        for (int i = 0; i < _items.Length; i++)
        {
            var r = Segment(i);
            bool sel = i == _selected;
            if (sel || i == _hover)
            {
                using var path = Theme.RoundedRect(r, 7);
                using var br = new SolidBrush(sel ? (Enabled ? Theme.Accent : Theme.InputBorder) : Theme.InputHover);
                g.FillPath(br, path);
            }
            TextRenderer.DrawText(g, _items[i], Font, Rectangle.Round(r), sel ? Color.White : (Enabled ? Theme.Muted : Theme.Subtle),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    int HitTest(int x)
    {
        for (int i = 0; i < _items.Length; i++) if (Segment(i).Contains(x, Height / 2f)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = HitTest(e.X); if (h != _hover) { _hover = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); int h = HitTest(e.X); if (h >= 0) SelectedIndex = h; }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left && _selected > 0) { SelectedIndex = _selected - 1; e.Handled = true; }
        if (e.KeyCode == Keys.Right && _selected < _items.Length - 1) { SelectedIndex = _selected + 1; e.Handled = true; }
    }
}

/// <summary>Selo "● texto" com fundo arredondado translucido (status de conexao no cabecalho).</summary>
public sealed class StatusPill : Control
{
    Color _dot = Theme.Muted;

    public StatusPill()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = Theme.Semibold; Height = 30;
    }

    public void Set(string text, bool ok)
    {
        Text = text; _dot = ok ? Theme.Ok : Theme.Warn;
        Width = TextRenderer.MeasureText(text, Font).Width + 40;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f))
        using (var br = new SolidBrush(Color.FromArgb(40, _dot)))
            g.FillPath(br, path);
        using (var dot = new SolidBrush(_dot))
            g.FillEllipse(dot, 13, Height / 2f - 4, 8, 8);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(28, 0, Width - 30, Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

/// <summary>Item de navegacao da barra lateral: icone + texto, destaque arredondado quando ativo.</summary>
public sealed class NavItem : Control
{
    bool _hover;
    public bool Selected { get; set; }
    public string Glyph { get; }

    public NavItem(string text, string glyph)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Text = text; Glyph = glyph; Font = Theme.Nav; Height = 42; Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Sidebar);
        if (Selected || _hover)
        {
            using var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9);
            using var br = new SolidBrush(Selected ? Theme.Card : Color.FromArgb(24, 27, 33));
            g.FillPath(br, path);
        }
        if (Selected)
        {
            using var path = Theme.RoundedRect(new RectangleF(0, Height / 2f - 9, 3.5f, 18), 1.75f);
            using var br = new SolidBrush(Theme.Accent);
            g.FillPath(br, path);
        }
        var fg = Selected ? Theme.Text : (_hover ? Theme.Text : Theme.Muted);
        TextRenderer.DrawText(g, Glyph, Theme.IconLarge, new Rectangle(14, 0, 26, Height), Selected ? Theme.Accent : fg, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(50, 0, Width - 50, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
}

/// <summary>Mostra um bitmap com cantos arredondados (previa do LCD).</summary>
public sealed class RoundedImage : Control
{
    Image? _image;
    public int Radius { get; set; } = 14;
    public Image? Image
    {
        get => _image;
        set { var old = _image; _image = value; Invalidate(); if (!ReferenceEquals(old, value)) old?.Dispose(); }
    }

    public RoundedImage()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Theme.BackOf(this));
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundedRect(r, Radius);
        g.SetClip(path);
        if (_image != null) g.DrawImage(_image, new Rectangle(0, 0, Width, Height));
        else g.Clear(Color.Black);
        g.ResetClip();
        using var pen = new Pen(Theme.InputBorder);
        g.DrawPath(pen, path);
    }
}

/// <summary>
/// Previa animada das fans: um anel de LEDs com brilho suave, alimentado por um quadro de cores a cada tick.
/// So anima enquanto visivel (custo zero com a janela escondida na bandeja).
/// </summary>
public sealed class FanRingPreview : Control
{
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    Color[] _leds = new Color[24];

    /// <summary>Preenche o vetor de LEDs para o instante t (segundos).</summary>
    public Action<double, Color[]>? Render { get; set; }
    public int LedCount
    {
        get => _leds.Length;
        set { if (value != _leds.Length && value > 0) _leds = new Color[Math.Clamp(value, 6, 120)]; }
    }

    public FanRingPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _timer.Tick += (_, _) => Invalidate();
        VisibleChanged += (_, _) => UpdateTimer();
    }

    void UpdateTimer()
    {
        bool run = Visible && FindForm() is { Visible: true, WindowState: not FormWindowState.Minimized };
        if (run) _timer.Start(); else _timer.Stop();
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        var f = FindForm();
        if (f != null) { f.VisibleChanged += (_, _) => UpdateTimer(); f.Resize += (_, _) => UpdateTimer(); }
        UpdateTimer();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        try { Render?.Invoke(_clock.Elapsed.TotalSeconds, _leds); } catch { }

        // margem para o brilho das LEDs caber dentro do controle
        float size = (Math.Min(Width, Height) - 8) * 0.86f;
        float cx = Width / 2f, cy = Height / 2f, ring = size * 0.40f;

        // carcaca da fan
        using (var body = new SolidBrush(Color.FromArgb(19, 21, 26)))
            g.FillEllipse(body, cx - size / 2, cy - size / 2, size, size);
        // pas estilizadas
        using (var blade = new SolidBrush(Color.FromArgb(30, 33, 40)))
        {
            for (int i = 0; i < 7; i++)
            {
                var st = g.Save();
                g.TranslateTransform(cx, cy);
                g.RotateTransform(i * 360f / 7 + (float)(_clock.Elapsed.TotalSeconds * 40 % 360));
                using var bp = new GraphicsPath();
                bp.AddBezier(0, 0, ring * 0.3f, -ring * 0.15f, ring * 0.75f, -ring * 0.1f, ring * 0.78f, ring * 0.12f);
                bp.AddBezier(ring * 0.78f, ring * 0.12f, ring * 0.5f, ring * 0.15f, ring * 0.2f, ring * 0.12f, 0, 0);
                g.FillPath(blade, bp);
                g.Restore(st);
            }
        }
        using (var hub = new SolidBrush(Color.FromArgb(34, 37, 45)))
            g.FillEllipse(hub, cx - ring * 0.28f, cy - ring * 0.28f, ring * 0.56f, ring * 0.56f);

        // LEDs: brilho difuso + ponto
        int n = _leds.Length;
        float dot = Math.Max(4f, size * 0.035f);
        for (int i = 0; i < n; i++)
        {
            double a = -Math.PI / 2 + i * 2 * Math.PI / n;
            float x = cx + (float)Math.Cos(a) * ring * 1.12f, y = cy + (float)Math.Sin(a) * ring * 1.12f;
            var c = _leds[i];
            int lum = Math.Max(c.R, Math.Max(c.G, c.B));
            if (lum > 8)
            {
                float glow = dot * 3.0f;
                using var gp = new GraphicsPath();
                gp.AddEllipse(x - glow, y - glow, glow * 2, glow * 2);
                using var pgb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(Math.Min(150, lum), c), SurroundColors = new[] { Color.FromArgb(0, c) } };
                g.FillPath(pgb, gp);
            }
            using var db = new SolidBrush(lum > 8 ? Theme.Blend(c, Color.White, 0.25) : Color.FromArgb(40, 44, 52));
            g.FillEllipse(db, x - dot / 2, y - dot / 2, dot, dot);
        }
        using var rim = new Pen(Color.FromArgb(44, 48, 57), 1.5f);
        g.DrawEllipse(rim, cx - size / 2, cy - size / 2, size, size);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>"Chip" que mostra o nome do arquivo escolhido (o caminho completo vai na dica).</summary>
public sealed class FileChip : Control
{
    public FileChip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 36; Font = Theme.Base; Margin = new Padding(0, 4, 8, 4);
    }

    public string? FilePath { get; private set; }

    public void SetFile(string? path)
    {
        FilePath = path;
        Text = string.IsNullOrEmpty(path) ? "Nenhuma imagem (só cor de fundo)" : Path.GetFileName(path);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
        {
            using var br = new SolidBrush(Theme.Input);
            g.FillPath(br, path);
        }
        bool empty = string.IsNullOrEmpty(FilePath);
        TextRenderer.DrawText(g, Theme.Glyph.Picture, Theme.Icon, new Rectangle(10, 0, 20, Height), empty ? Theme.Subtle : Theme.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(36, 0, Width - 44, Height), empty ? Theme.Muted : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}
