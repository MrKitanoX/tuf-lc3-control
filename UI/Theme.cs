using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace TufLc3Control.UI;

/// <summary>Tema escuro: cores, fontes e estilizacao recursiva dos controles WinForms.</summary>
public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(22, 22, 28);
    public static readonly Color Sidebar = Color.FromArgb(28, 28, 36);
    public static readonly Color Card = Color.FromArgb(36, 36, 46);
    public static readonly Color CardBorder = Color.FromArgb(52, 52, 64);
    public static readonly Color Input = Color.FromArgb(46, 46, 58);
    public static readonly Color InputBorder = Color.FromArgb(70, 70, 86);
    public static readonly Color Text = Color.FromArgb(236, 236, 242);
    public static readonly Color Muted = Color.FromArgb(150, 152, 168);
    public static readonly Color Accent = Color.FromArgb(255, 92, 32);
    public static readonly Color AccentHover = Color.FromArgb(255, 120, 70);
    public static readonly Color Ok = Color.FromArgb(90, 210, 130);
    public static readonly Color Warn = Color.FromArgb(255, 110, 100);

    public static readonly Font Base = new("Segoe UI", 9.75f);
    public static readonly Font Small = new("Segoe UI", 8.75f);
    public static readonly Font Title = new("Segoe UI Semibold", 15f);
    public static readonly Font Heading = new("Segoe UI Semibold", 10.5f);
    public static readonly Font Nav = new("Segoe UI Semibold", 10.5f);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Barra de titulo escura (Windows 10 20H1+ / 11).</summary>
    public static void DarkTitleBar(Form f)
    {
        try
        {
            int on = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
        }
        catch { }
    }

    public static Button PrimaryButton(string text)
    {
        var b = FlatButton(text);
        b.BackColor = Accent;
        b.FlatAppearance.MouseOverBackColor = AccentHover;
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(220, 70, 20);
        return b;
    }

    public static Button FlatButton(string text)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Input, ForeColor = Text,
            Font = Base, Padding = new Padding(10, 4, 10, 4), Margin = new Padding(3, 3, 8, 3), Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 74);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(70, 70, 86);
        return b;
    }

    public static ComboBox Combo(int width, params object[] items)
    {
        var c = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Width = width, FlatStyle = FlatStyle.Flat,
            BackColor = Input, ForeColor = Text, Font = Base, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20,
        };
        c.Items.AddRange(items);
        c.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using var bg = new SolidBrush(sel ? Color.FromArgb(70, 70, 86) : Input);
            e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, c.Items[e.Index]?.ToString() ?? "", Base, e.Bounds, Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        return c;
    }

    public static CheckBox Check(string text, bool isChecked = false)
    {
        var c = new CheckBox
        {
            Text = text, AutoSize = true, Checked = isChecked, ForeColor = Text, Font = Base,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(3, 5, 10, 3),
        };
        c.FlatAppearance.BorderSize = 0;
        c.FlatAppearance.CheckedBackColor = Color.Transparent;
        return c;
    }

    public static NumericUpDown Number(int min, int max, int width, int increment = 1) => new()
    {
        Minimum = min, Maximum = max, Width = width, Increment = increment, BackColor = Input, ForeColor = Text,
        BorderStyle = BorderStyle.FixedSingle, Font = Base, Margin = new Padding(3, 3, 8, 3),
    };

    public static Label Label(string text, bool muted = false) => new()
    {
        Text = text, AutoSize = true, ForeColor = muted ? Muted : Text, Font = Base, Margin = new Padding(3, 7, 3, 3),
    };

    public static Label Note(string text, int maxWidth = 560) => new()
    {
        Text = text, AutoSize = true, ForeColor = Muted, Font = Small, MaximumSize = new Size(maxWidth, 0),
        Margin = new Padding(3, 6, 3, 3),
    };

    /// <summary>Painel "cartao" com fundo levemente mais claro e borda sutil.</summary>
    public static Panel CardPanel(int width, Control content)
    {
        var p = new Panel { Width = width, BackColor = Card, Margin = new Padding(0, 0, 0, 12) };
        content.Location = new Point(14, 10);
        p.Controls.Add(content);
        void Fit() => p.Height = content.Height + 22;
        content.SizeChanged += (_, _) => Fit();
        Fit();
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    static readonly ToolTip Tip = new() { AutoPopDelay = 25000, InitialDelay = 150, ReshowDelay = 100, BackColor = Input, ForeColor = Text };

    /// <summary>Badge "!" que mostra a explicacao da opcao ao passar o mouse ou clicar.</summary>
    public static Control Help(string text)
    {
        var b = new Label
        {
            Text = "", Width = 18, Height = 18, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            BackColor = Card, Cursor = Cursors.Help, Margin = new Padding(2, 7, 3, 3),
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var br = new SolidBrush(Accent);
            e.Graphics.FillEllipse(br, 0, 0, 17, 17);
            TextRenderer.DrawText(e.Graphics, "!", b.Font, new Rectangle(0, 0, 18, 18), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        Tip.SetToolTip(b, text);
        b.Click += (_, _) => Tip.Show(text, b, 12, 20, 12000);
        return b;
    }

    /// <summary>Controle seguido do badge de ajuda.</summary>
    public static Control WithHelp(Control c, string text)
    {
        var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        f.Controls.Add(c); f.Controls.Add(Help(text));
        return f;
    }

    public static void Apply(Control root)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case TextBox t:
                    t.BackColor = Input; t.ForeColor = Text; t.BorderStyle = BorderStyle.FixedSingle; t.Font = Base; break;
                case Label l when l.ForeColor == SystemColors.ControlText:
                    l.ForeColor = Text; break;
            }
            if (c.HasChildren) Apply(c);
        }
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
