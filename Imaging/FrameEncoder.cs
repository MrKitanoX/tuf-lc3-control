using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using TufLc3Control.Devices;

namespace TufLc3Control.Imaging;

public enum LcdFit
{
    /// <summary>Preenche o painel cortando as bordas (mantem proporcao).</summary>
    Fill,
    /// <summary>Cabe inteira no painel, com bordas na cor de fundo.</summary>
    Fit,
    /// <summary>Estica para 320x320.</summary>
    Stretch,
}

public enum OverlayPosition { Center, Top, Bottom }

/// <summary>Texto sobreposto ao quadro: relogio e/ou temperatura da CPU, com tamanhos e deslocamento proprios.</summary>
public sealed record OverlayStyle(
    OverlayPosition Position, int FontSize, Color Color, bool ShowLabel,
    bool ShowTemperature, bool ShowClock, bool ClockSeconds, bool ShowDate,
    int DateSize = 28, int TempSize = 50, int OffsetX = 0, int OffsetY = 0);

/// <summary>Como a imagem e colocada no painel: modo de ajuste, zoom (%) e deslocamento em pixels.</summary>
public sealed record LcdImageLayout(LcdFit Fit, int Zoom = 100, int OffsetX = 0, int OffsetY = 0);

/// <summary>Rotacao (0/90/180/270) e espelhamento aplicados ao quadro final, texto incluido.</summary>
public sealed record FrameTransform(int Rotation, bool FlipHorizontal, bool FlipVertical)
{
    public bool IsIdentity => Rotation % 360 == 0 && !FlipHorizontal && !FlipVertical;

    public void Apply(Bitmap bmp)
    {
        int rot = ((Rotation % 360) + 360) % 360;
        RotateFlipType t = (rot, FlipHorizontal, FlipVertical) switch
        {
            (0, false, false) => RotateFlipType.RotateNoneFlipNone,
            (0, true, false) => RotateFlipType.RotateNoneFlipX,
            (0, false, true) => RotateFlipType.RotateNoneFlipY,
            (0, true, true) => RotateFlipType.RotateNoneFlipXY,
            (90, false, false) => RotateFlipType.Rotate90FlipNone,
            (90, true, false) => RotateFlipType.Rotate90FlipX,
            (90, false, true) => RotateFlipType.Rotate90FlipY,
            (90, true, true) => RotateFlipType.Rotate90FlipXY,
            (180, false, false) => RotateFlipType.Rotate180FlipNone,
            (180, true, false) => RotateFlipType.Rotate180FlipX,
            (180, false, true) => RotateFlipType.Rotate180FlipY,
            (180, true, true) => RotateFlipType.Rotate180FlipXY,
            (270, false, false) => RotateFlipType.Rotate270FlipNone,
            (270, true, false) => RotateFlipType.Rotate270FlipX,
            (270, false, true) => RotateFlipType.Rotate270FlipY,
            _ => RotateFlipType.Rotate270FlipXY,
        };
        if (t != RotateFlipType.RotateNoneFlipNone) bmp.RotateFlip(t);
    }
}

/// <summary>Redimensiona para 320x320 e codifica JPEG baseline dentro do limite de pacotes do LCD.</summary>
public static class FrameEncoder
{
    static readonly ImageCodecInfo JpegCodec =
        ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);

    public static Bitmap NewCanvas(Color background)
    {
        var bmp = new Bitmap(Lc3Lcd.Width, Lc3Lcd.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(background);
        return bmp;
    }

    public static Bitmap Prepare(Image src, LcdFit fit, Color background) => Prepare(src, new LcdImageLayout(fit), background);

    /// <summary>Desenha <paramref name="src"/> num canvas 320x320 conforme ajuste, zoom e deslocamento.</summary>
    public static Bitmap Prepare(Image src, LcdImageLayout layout, Color background)
    {
        var fit = layout.Fit;
        var bmp = NewCanvas(background);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        int W = Lc3Lcd.Width, H = Lc3Lcd.Height;
        Rectangle dest;
        switch (fit)
        {
            case LcdFit.Stretch:
                dest = new Rectangle(0, 0, W, H);
                break;
            case LcdFit.Fit:
            {
                double s = Math.Min((double)W / src.Width, (double)H / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * s)), h = Math.Max(1, (int)Math.Round(src.Height * s));
                dest = new Rectangle((W - w) / 2, (H - h) / 2, w, h);
                break;
            }
            default:
            {
                double s = Math.Max((double)W / src.Width, (double)H / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * s)), h = Math.Max(1, (int)Math.Round(src.Height * s));
                dest = new Rectangle((W - w) / 2, (H - h) / 2, w, h);
                break;
            }
        }
        if (layout.Zoom != 100)
        {
            double z = Math.Clamp(layout.Zoom, 10, 400) / 100.0;
            int w = Math.Max(1, (int)Math.Round(dest.Width * z)), h = Math.Max(1, (int)Math.Round(dest.Height * z));
            dest = new Rectangle(dest.X + (dest.Width - w) / 2, dest.Y + (dest.Height - h) / 2, w, h);
        }
        dest.Offset(layout.OffsetX, layout.OffsetY);
        g.DrawImage(src, dest, 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
        return bmp;
    }

    public static byte[] Encode(Bitmap bmp, int quality)
    {
        using var ep = new EncoderParameters(1);
        ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)Math.Clamp(quality, 1, 100));
        using var ms = new MemoryStream(12 * 1024);
        bmp.Save(ms, JpegCodec, ep);
        return ms.ToArray();
    }

    /// <summary>
    /// Codifica reduzindo a qualidade ate o JPEG caber em <paramref name="maxPackets"/> pacotes de 1020 bytes.
    /// </summary>
    public static byte[] EncodeToFit(Bitmap bmp, int startQuality, int maxPackets, out int usedQuality)
    {
        int limit = maxPackets * Lc3Lcd.PacketPayload;
        int q = Math.Clamp(startQuality, 10, 100);
        byte[] data = Encode(bmp, q);
        while (data.Length > limit && q > 10)
        {
            q = Math.Max(10, q - (q > 50 ? 10 : 5));
            data = Encode(bmp, q);
        }
        usedQuality = q;
        if (data.Length > limit)
            throw new InvalidOperationException(
                $"Imagem complexa demais: {data.Length} bytes mesmo com qualidade {q} (limite {limit}). Aumente o máximo de pacotes.");
        return data;
    }

    /// <summary>Textos do overlay no instante atual (relogio, data, temperatura).</summary>
    public static OverlayText CurrentText(OverlayStyle style, float? cpuTemp)
    {
        var now = DateTime.Now;
        string clock = style.ShowClock ? now.ToString(style.ClockSeconds ? "HH:mm:ss" : "HH:mm") : "";
        string date = style.ShowDate ? now.ToString("ddd, dd/MM") : "";
        string temp = style.ShowTemperature ? (cpuTemp.HasValue ? $"{Math.Round(cpuTemp.Value)}°C" : "--°C") : "";
        return new OverlayText(clock, date, temp);
    }

    /// <summary>Desenha o bloco de texto (com sombra) sobre o quadro: relogio grande, data e temperatura menores.</summary>
    public static void DrawOverlay(Bitmap target, OverlayText text, OverlayStyle style)
    {
        var lines = new List<(string text, float size, bool bold)>();
        if (text.Clock != "") lines.Add((text.Clock, style.FontSize, true));
        if (text.Date != "") lines.Add((text.Date, style.DateSize, false));
        if (text.Temperature != "")
        {
            if (style.ShowLabel) lines.Add(("CPU", Math.Max(8f, style.TempSize * 0.45f), false));
            lines.Add((text.Temperature, style.TempSize, true));
        }
        if (lines.Count == 0) return;

        using var g = Graphics.FromImage(target);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fonts = lines.Select(l => new Font("Segoe UI", l.size, l.bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel)).ToList();
        try
        {
            var sizes = lines.Select((l, i) => g.MeasureString(l.text, fonts[i])).ToList();
            float totalH = sizes.Sum(s => s.Height) - lines.Count * 2;
            float y = style.Position switch
            {
                OverlayPosition.Top => 12,
                OverlayPosition.Bottom => target.Height - totalH - 12,
                _ => (target.Height - totalH) / 2f,
            } + style.OffsetY;
            using var shadow = new SolidBrush(Color.FromArgb(170, 0, 0, 0));
            using var brush = new SolidBrush(style.Color);
            for (int i = 0; i < lines.Count; i++)
            {
                float x = (target.Width - sizes[i].Width) / 2f + style.OffsetX;
                float off = Math.Max(1.5f, lines[i].size / 28f);
                g.DrawString(lines[i].text, fonts[i], shadow, x + off, y + off);
                g.DrawString(lines[i].text, fonts[i], brush, x, y);
                y += sizes[i].Height - 2;
            }
        }
        finally
        {
            foreach (var f in fonts) f.Dispose();
        }
    }
}

public sealed record OverlayText(string Clock, string Date, string Temperature)
{
    public string Key => Clock + "|" + Date + "|" + Temperature;
}
