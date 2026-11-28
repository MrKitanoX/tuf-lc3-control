using System.Drawing;
using System.Drawing.Drawing2D;

namespace TufLc3Control.UI;

/// <summary>Caixa de selecao desenhada no tema (quadrado arredondado, marca branca sobre laranja).</summary>
public sealed class ModernCheck : CheckBox
{
    public ModernCheck()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = true; Cursor = Cursors.Hand; ForeColor = Theme.Text; Font = Theme.Base; BackColor = Color.Transparent;
        Margin = new Padding(3, 4, 14, 4); Padding = new Padding(0);
    }

    public override Size GetPreferredSize(Size proposed)
    {
        var ts = TextRenderer.MeasureText(Text, Font);
        return new Size(ts.Width + 26, Math.Max(22, ts.Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        var box = new RectangleF(1, (Height - 16) / 2f, 16, 16);
        using (var path = Theme.RoundedRect(box, 3.5f))
        {
            if (Checked)
            {
                using var fill = new SolidBrush(Enabled ? Theme.Accent : Theme.InputBorder);
                g.FillPath(fill, path);
                using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(pen, new[] { new PointF(box.X + 4, box.Y + 8.5f), new PointF(box.X + 7, box.Y + 11.5f), new PointF(box.X + 12.5f, box.Y + 5) });
            }
            else
            {
                using var fill = new SolidBrush(Theme.Input);
                g.FillPath(fill, path);
                using var pen = new Pen(Focused ? Theme.Accent : Theme.InputBorder, 1.2f);
                g.DrawPath(pen, path);
            }
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(24, 0, Width - 24, Height), Enabled ? ForeColor : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>Menu suspenso desenhado no tema (botao com seta + lista escura).</summary>
public sealed class ModernDropdown : Control
{
    readonly List<object> _items = new();
    int _selected = -1;
    bool _hover;
    readonly ContextMenuStrip _menu = new() { ShowImageMargin = false, Renderer = new DarkMenuRenderer(), Font = Theme.Base };

    public event EventHandler? SelectedIndexChanged;
    public IReadOnlyList<object> Items => _items;

    public ModernDropdown(int width, params object[] items)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Width = width; Height = 36; Cursor = Cursors.Hand; Font = Theme.Base; Margin = new Padding(0, 2, 8, 2); TabStop = true;
        _items.AddRange(items);
        _menu.Closed += (_, _) => Invalidate();
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < -1 || value >= _items.Count || value == _selected) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public object? SelectedItem => _selected >= 0 ? _items[_selected] : null;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
        {
            using var fill = new SolidBrush(_hover || _menu.Visible ? Theme.InputHover : Theme.Input);
            g.FillPath(fill, path);
            using var pen = new Pen(_menu.Visible ? Theme.Accent : Theme.Input);
            g.DrawPath(pen, path);
        }
        string text = SelectedItem?.ToString() ?? "";
        TextRenderer.DrawText(g, text, Font, new Rectangle(10, 0, Width - 34, Height), Enabled ? Theme.Text : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using var arrow = new Pen(Theme.Muted, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float ax = Width - 17, ay = Height / 2f - 2;
        g.DrawLines(arrow, new[] { new PointF(ax - 4, ay), new PointF(ax, ay + 4), new PointF(ax + 4, ay) });
    }

    void Open()
    {
        _menu.Items.Clear();
        for (int i = 0; i < _items.Count; i++)
        {
            int idx = i;
            var it = new ToolStripMenuItem(_items[i].ToString()) { Checked = i == _selected, ForeColor = Theme.Text };
            it.Click += (_, _) => SelectedIndex = idx;
            _menu.Items.Add(it);
        }
        _menu.Width = Width;
        _menu.Show(this, new Point(0, Height + 2));
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) Open(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Down && _selected < _items.Count - 1) { SelectedIndex = _selected + 1; e.Handled = true; }
        else if (e.KeyCode == Keys.Up && _selected > 0) { SelectedIndex = _selected - 1; e.Handled = true; }
        else if (e.KeyCode is Keys.Space or Keys.Enter) { Open(); e.Handled = true; }
    }

    sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Color.White : Theme.Text;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            using var pen = new Pen(Theme.Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(pen, new[] { new PointF(r.X + 3, r.Y + r.Height / 2f), new PointF(r.X + r.Width / 2.5f, r.Y + r.Height - 5), new PointF(r.Right - 3, r.Y + 4) });
        }
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Color.FromArgb(62, 62, 78);
        public override Color MenuItemBorder => Color.FromArgb(62, 62, 78);
        public override Color MenuBorder => Theme.InputBorder;
        public override Color ToolStripDropDownBackground => Theme.Input;
        public override Color ImageMarginGradientBegin => Theme.Input;
        public override Color ImageMarginGradientMiddle => Theme.Input;
        public override Color ImageMarginGradientEnd => Theme.Input;
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(62, 62, 78);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(62, 62, 78);
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(62, 62, 78);
        public override Color MenuItemPressedGradientEnd => Color.FromArgb(62, 62, 78);
    }
}

/// <summary>Contador numerico: [−] valor [+], desenhado no tema.</summary>
public sealed class ModernStepper : Control
{
    int _value, _min, _max = 100, _inc = 1;
    int _hoverZone; // 0 nada, 1 menos, 2 mais
    readonly System.Windows.Forms.Timer _repeat = new() { Interval = 90 };
    int _repeatDir;

    public event EventHandler? ValueChanged;
    public int Minimum { get => _min; set { _min = value; Value = _value; } }
    public int Maximum { get => _max; set { _max = value; Value = _value; } }
    public int Increment { get => _inc; set => _inc = Math.Max(1, value); }
    public string Suffix { get; set; } = "";
    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, _min, _max);
            if (v == _value) { Invalidate(); return; }
            _value = v; Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ModernStepper(int min, int max, int value, int increment = 1, int width = 110)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        _min = min; _max = max; _inc = increment; _value = Math.Clamp(value, min, max);
        Width = width; Height = 34; Font = Theme.Base; Margin = new Padding(0, 2, 8, 2); TabStop = true;
        _repeat.Tick += (_, _) => Value += _repeatDir * _inc;
    }

    const int Btn = 28;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.BackOf(this));
        using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
        {
            using var fill = new SolidBrush(Theme.Input);
            g.FillPath(fill, path);
            using var pen = new Pen(Focused ? Theme.Accent : Theme.Input);
            g.DrawPath(pen, path);
        }
        if (_hoverZone != 0)
        {
            using var hb = new SolidBrush(Theme.InputHover);
            var hr = _hoverZone == 1 ? new RectangleF(3, 3, Btn - 4, Height - 6) : new RectangleF(Width - Btn + 1, 3, Btn - 4, Height - 6);
            using var hp = Theme.RoundedRect(hr, 6);
            g.FillPath(hb, hp);
        }
        using var sign = new Pen(Theme.Text, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cy = Height / 2f;
        g.DrawLine(sign, 9, cy, Btn - 9, cy);
        float px = Width - Btn / 2f;
        g.DrawLine(sign, px - 5, cy, px + 5, cy);
        g.DrawLine(sign, px, cy - 5, px, cy + 5);
        TextRenderer.DrawText(g, _value + Suffix, Font, new Rectangle(Btn, 0, Width - 2 * Btn, Height), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    int ZoneAt(int x) => x < Btn ? 1 : x > Width - Btn ? 2 : 0;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int z = ZoneAt(e.X);
        if (z != _hoverZone) { _hoverZone = z; Cursor = z == 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
    }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hoverZone = 0; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        int z = ZoneAt(e.X);
        if (z == 0) return;
        _repeatDir = z == 1 ? -1 : 1;
        Value += _repeatDir * _inc;
        _repeat.Interval = 400; _repeat.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _repeat.Stop(); _repeat.Interval = 90; }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Value += Math.Sign(e.Delta) * _inc; }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Up or Keys.Right) { Value += _inc; e.Handled = true; }
        else if (e.KeyCode is Keys.Down or Keys.Left) { Value -= _inc; e.Handled = true; }
    }
}

/// <summary>
/// Dica flutuante no tema: aparece ao passar o mouse sobre a opcao (ou o rotulo dela) e some ao sair.
/// </summary>
public static class HelpPopup
{
    static readonly ToolStripDropDown Popup = new() { AutoClose = false, AutoSize = true, Padding = new Padding(0), Margin = new Padding(0), DropShadowEnabled = true, BackColor = Theme.Input };
    static readonly Label Body = new() { AutoSize = true, MaximumSize = new Size(340, 0), ForeColor = Theme.Text, BackColor = Theme.Input, Font = Theme.Small, Padding = new Padding(12, 9, 12, 9) };
    static readonly System.Windows.Forms.Timer ShowTimer = new() { Interval = 350 };
    static readonly System.Windows.Forms.Timer HideTimer = new() { Interval = 120 };
    static Control? _pending;
    static string _pendingText = "";

    static HelpPopup()
    {
        Popup.Items.Add(new ToolStripControlHost(Body) { Padding = new Padding(0), Margin = new Padding(0), AutoSize = true });
        Popup.Renderer = new ToolStripProfessionalRenderer(new PlainColors()) { RoundedEdges = false };
        ShowTimer.Tick += (_, _) =>
        {
            ShowTimer.Stop();
            if (_pending == null || _pending.IsDisposed || !_pending.Visible) return;
            Body.Text = _pendingText;
            var host = _pending.FindForm();
            if (host == null) return;
            var p = _pending.PointToScreen(new Point(0, _pending.Height + 6));
            var area = Screen.FromControl(_pending).WorkingArea;
            Popup.Show(p);
            if (Popup.Right > area.Right) Popup.Location = new Point(area.Right - Popup.Width - 8, Popup.Top);
            if (Popup.Bottom > area.Bottom) Popup.Location = new Point(Popup.Left, _pending.PointToScreen(Point.Empty).Y - Popup.Height - 6);
        };
        HideTimer.Tick += (_, _) => { HideTimer.Stop(); Popup.Close(); };
    }

    sealed class PlainColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Input;
        public override Color MenuBorder => Theme.InputBorder;
        public override Color ImageMarginGradientBegin => Theme.Input;
        public override Color ImageMarginGradientMiddle => Theme.Input;
        public override Color ImageMarginGradientEnd => Theme.Input;
    }

    /// <summary>Associa a dica ao controle e a todos os descendentes; <paramref name="anchor"/> define onde a dica aparece.</summary>
    public static void Attach(Control c, string text, Control? anchor = null)
    {
        anchor ??= c;
        void Enter(object? s, EventArgs e)
        {
            HideTimer.Stop();
            if (Popup.Visible && _pending == anchor) return;
            _pending = anchor; _pendingText = text;
            if (Popup.Visible) { ShowTimer.Stop(); ShowTimer.Interval = 1; }
            else ShowTimer.Interval = 350;
            ShowTimer.Stop(); ShowTimer.Start();
        }
        void Leave(object? s, EventArgs e)
        {
            ShowTimer.Stop();
            HideTimer.Stop(); HideTimer.Start();
        }
        Walk(c, Enter, Leave);
    }

    static void Walk(Control c, EventHandler enter, EventHandler leave)
    {
        c.MouseEnter += enter;
        c.MouseLeave += leave;
        c.ControlAdded += (_, e) => { if (e.Control != null) Walk(e.Control, enter, leave); };
        foreach (Control child in c.Controls) Walk(child, enter, leave);
    }
}
