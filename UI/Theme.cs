using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TufLc3Control.UI;

/// <summary>Tema escuro "clean": cores, fontes (Segoe UI Variable no Windows 11) e utilitarios de desenho.</summary>
public static class Theme
{
    // superficies
    public static readonly Color Bg = Color.FromArgb(15, 17, 21);
    public static readonly Color Sidebar = Color.FromArgb(20, 22, 27);
    public static readonly Color Card = Color.FromArgb(26, 29, 35);
    public static readonly Color CardBorder = Color.FromArgb(37, 41, 49);
    public static readonly Color Input = Color.FromArgb(36, 40, 48);
    public static readonly Color InputHover = Color.FromArgb(45, 50, 59);
    public static readonly Color InputBorder = Color.FromArgb(53, 59, 69);
    // texto
    public static readonly Color Text = Color.FromArgb(236, 238, 242);
    public static readonly Color Muted = Color.FromArgb(139, 146, 160);
    public static readonly Color Subtle = Color.FromArgb(94, 101, 114);
    // destaque (laranja TUF)
    public static readonly Color Accent = Color.FromArgb(255, 106, 43);
    public static readonly Color AccentHover = Color.FromArgb(255, 133, 80);
    public static readonly Color AccentPressed = Color.FromArgb(232, 90, 30);
    public static readonly Color AccentSoft = Color.FromArgb(52, 255, 106, 43);
    public static readonly Color Ok = Color.FromArgb(76, 211, 138);
    public static readonly Color Warn = Color.FromArgb(255, 107, 107);

    static readonly HashSet<string> Families = new(new InstalledFontCollection().Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
    static string Pick(params string[] names) => names.FirstOrDefault(Families.Contains) ?? "Segoe UI";

    static readonly string TextFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    static readonly string SemiFamily = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    static readonly string DisplayFamily = Pick("Segoe UI Variable Display Semib", "Segoe UI Semibold");
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    public static readonly Font Base = new(TextFamily, 9.75f);
    public static readonly Font Small = new(TextFamily, 8.75f);
    public static readonly Font Semibold = new(SemiFamily, 9.75f);
    public static readonly Font Heading = new(SemiFamily, 11f);
    public static readonly Font Title = new(DisplayFamily, 18f);
    public static readonly Font Brand = new(DisplayFamily, 13f);
    public static readonly Font Nav = new(SemiFamily, 10f);
    public static readonly Font Icon = new(IconFamily, 11f);
    public static readonly Font IconLarge = new(IconFamily, 14f);

    /// <summary>Glifos da fonte Segoe Fluent Icons / MDL2 Assets.</summary>
    public static class Glyph
    {
        public const string Palette = "";
        public const string Monitor = "";
        public const string Settings = "";
        public const string Play = "";
        public const string Stop = "";
        public const string Save = "";
        public const string Check = "";
        public const string Refresh = "";
        public const string Folder = "";
        public const string Picture = "";
        public const string Delete = "";
        public const string Add = "";
        public const string Remove = "";
        public const string Power = "";
        public const string Link = "";
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    /// <summary>Barra de titulo escura e cantos arredondados (Windows 11).</summary>
    public static void DarkTitleBar(Form f)
    {
        try
        {
            int on = 1;
            if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
            int round = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(f.Handle, 33, ref round, sizeof(int));
            int caption = ColorTranslator.ToWin32(Sidebar); // DWMWA_CAPTION_COLOR
            DwmSetWindowAttribute(f.Handle, 35, ref caption, sizeof(int));
        }
        catch { }
    }

    /// <summary>Barras de rolagem escuras num painel com AutoScroll.</summary>
    public static void DarkScrollbars(Control c)
    {
        void Set() { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }
        if (c.IsHandleCreated) Set(); else c.HandleCreated += (_, _) => Set();
    }

    public static ModernButton PrimaryButton(string text, string? glyph = null) => new(text, ButtonKind.Primary, glyph);
    public static ModernButton FlatButton(string text, string? glyph = null) => new(text, ButtonKind.Secondary, glyph);
    public static ModernButton GhostButton(string text, string? glyph = null) => new(text, ButtonKind.Ghost, glyph);

    public static Label Label(string text, bool muted = false) => new()
    {
        Text = text, AutoSize = true, ForeColor = muted ? Muted : Text, Font = Base, Margin = new Padding(3, 7, 3, 3),
    };

    public static Label Note(string text, int maxWidth = 460) => new()
    {
        Text = text, AutoSize = true, ForeColor = Muted, Font = Small, MaximumSize = new Size(maxWidth, 0),
        Margin = new Padding(3, 6, 3, 3),
    };

    /// <summary>Cartao arredondado que acompanha a altura do conteudo.</summary>
    public static Panel CardPanel(int width, Control content, int padX = 20, int padY = 18)
    {
        var p = new RoundedPanel { Width = width, BackColor = Card, Margin = new Padding(0, 0, 0, 14) };
        content.Location = new Point(padX, padY);
        p.Controls.Add(content);
        void Fit() => p.Height = content.Height + padY * 2 - 4;
        content.SizeChanged += (_, _) => Fit();
        Fit();
        return p;
    }

    public static void Apply(Control root)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case TextBox t:
                    t.BackColor = Input; t.ForeColor = Text; t.BorderStyle = BorderStyle.None; t.Font = Base; break;
                case Label l when l.ForeColor == SystemColors.ControlText:
                    l.ForeColor = Text; break;
            }
            if (c.HasChildren) Apply(c);
        }
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Cor de fundo real atras do controle (pula pais com fundo transparente, como FlowLayoutPanel).</summary>
    public static Color BackOf(Control c)
    {
        for (var p = c.Parent; p != null; p = p.Parent)
            if (p.BackColor.A == 255) return p.BackColor;
        return Bg;
    }

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
}

/// <summary>Painel com cantos arredondados (o fundo fora da curva usa a cor do pai).</summary>
public class RoundedPanel : Panel
{
    public int Radius { get; set; } = 12;
    public Color? BorderColor { get; set; } = Theme.CardBorder;

    public RoundedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.BackOf(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius);
        using var fill = new SolidBrush(BackColor);
        g.FillPath(fill, path);
        if (BorderColor is { } bc)
        {
            using var pen = new Pen(bc);
            g.DrawPath(pen, path);
        }
    }
}
