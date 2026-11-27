using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace TufLc3Control;

/// <summary>Icone desenhado em codigo (anel colorido + "tela"), usado na bandeja e gravado como app.ico.</summary>
public static class IconFactory
{
    public static Bitmap Draw(int size, Color accent)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        float pad = size * 0.06f;
        var outer = new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad);
        using (var ring = new Pen(accent, size * 0.11f))
            g.DrawEllipse(ring, outer);
        float inset = size * 0.26f;
        var screen = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);
        using (var fill = new SolidBrush(Color.FromArgb(255, 20, 22, 28)))
            g.FillRectangle(fill, screen);
        using (var line = new Pen(Color.FromArgb(255, 235, 235, 235), Math.Max(1f, size * 0.05f)))
        {
            float y = screen.Top + screen.Height * 0.58f;
            g.DrawLine(line, screen.Left + screen.Width * 0.18f, y, screen.Left + screen.Width * 0.40f, y);
            g.DrawLine(line, screen.Left + screen.Width * 0.40f, y, screen.Left + screen.Width * 0.52f, screen.Top + screen.Height * 0.30f);
            g.DrawLine(line, screen.Left + screen.Width * 0.52f, screen.Top + screen.Height * 0.30f, screen.Left + screen.Width * 0.64f, screen.Top + screen.Height * 0.72f);
            g.DrawLine(line, screen.Left + screen.Width * 0.64f, screen.Top + screen.Height * 0.72f, screen.Left + screen.Width * 0.82f, y);
        }
        return bmp;
    }

    public static Icon CreateTrayIcon(Color accent)
    {
        using var bmp = Draw(32, accent);
        IntPtr h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    static extern bool DestroyIcon(IntPtr handle);

    /// <summary>Grava um .ico com entradas PNG de 16, 32, 48 e 256 px.</summary>
    public static void SaveIco(string path)
    {
        int[] sizes = { 16, 32, 48, 256 };
        var pngs = new List<byte[]>();
        foreach (var s in sizes)
        {
            using var bmp = Draw(s, Color.FromArgb(255, 255, 60, 0));
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            pngs.Add(ms.ToArray());
        }
        using var fs = new FileStream(path, FileMode.Create);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            byte dim = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
            w.Write(dim); w.Write(dim); w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)1); w.Write((ushort)32);
            w.Write(pngs[i].Length); w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
    }
}
