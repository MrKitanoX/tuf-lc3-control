using System.Drawing;
using System.Drawing.Drawing2D;

namespace TufLc3Control.UI;

/// <summary>Slider desenhado em codigo (trilho fino + bolinha), no lugar do TrackBar do sistema.</summary>
public sealed class ModernSlider : Control
{
    int _value, _min, _max = 100;
    bool _dragging, _hover;

    public event EventHandler? ValueChanged;
    public event EventHandler? DragCompleted;

    public int Minimum { get => _min; set { _min = value; Invalidate(); } }
    public int Maximum { get => _max; set { _max = value; Invalidate(); } }
    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, _min, _max);
            if (v == _value) return;
            _value = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ModernSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Height = 28; Width = 260; Cursor = Cursors.Hand; TabStop = true; BackColor = Color.Transparent;
    }

    const int Pad = 9;
    float Ratio => _max > _min ? (float)(_value - _min) / (_max - _min) : 0;
    int ValueAt(int x) => _min + (int)Math.Round(Math.Clamp((x - Pad) / (float)(Width - 2 * Pad), 0, 1) * (_max - _min));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cy = Height / 2f, x0 = Pad, x1 = Width - Pad, xv = x0 + (x1 - x0) * Ratio;
        using (var track = new Pen(Theme.InputBorder, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(track, x0, cy, x1, cy);
        using (var fill = new Pen(Theme.Accent, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            if (xv > x0) g.DrawLine(fill, x0, cy, xv, cy);
        float r = _dragging || _hover ? 8 : 7;
        using (var thumb = new SolidBrush(_dragging ? Theme.AccentHover : Theme.Text))
            g.FillEllipse(thumb, xv - r, cy - r, 2 * r, 2 * r);
        if (Focused)
        {
            using var ring = new Pen(Theme.Accent, 1.5f);
            g.DrawEllipse(ring, xv - r - 2, cy - r - 2, 2 * r + 4, 2 * r + 4);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus(); _dragging = true; Value = ValueAt(e.X); Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) Value = ValueAt(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging) return;
        _dragging = false; Capture = false; Invalidate();
        DragCompleted?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = Math.Max(1, (_max - _min) / 100);
        switch (e.KeyCode)
        {
            case Keys.Left: Value -= step; DragCompleted?.Invoke(this, EventArgs.Empty); break;
            case Keys.Right: Value += step; DragCompleted?.Invoke(this, EventArgs.Empty); break;
            case Keys.Home: Value = _min; DragCompleted?.Invoke(this, EventArgs.Empty); break;
            case Keys.End: Value = _max; DragCompleted?.Invoke(this, EventArgs.Empty); break;
            default: return;
        }
        e.Handled = true;
    }
}
