using System.Drawing;
using System.Drawing.Imaging;

namespace TufLc3Control.Imaging;

/// <summary>Quadros ja ajustados a 320x320 (1 para imagem estatica, N para GIF animado) e seus atrasos.</summary>
public sealed class LcdContent : IDisposable
{
    public const int MaxFrames = 400;
    public List<Bitmap> Frames { get; } = new();
    public List<int> DelaysMs { get; } = new();
    public string? SourcePath { get; private set; }
    public bool IsAnimated => Frames.Count > 1;

    public static LcdContent Solid(Color color)
    {
        var c = new LcdContent();
        c.Frames.Add(FrameEncoder.NewCanvas(color));
        c.DelaysMs.Add(0);
        return c;
    }

    /// <summary>Carrega PNG/JPG/BMP/GIF. Um GIF animado vira uma sequencia de quadros com atraso.</summary>
    public static LcdContent Load(string path, LcdFit fit, Color background) => Load(path, new LcdImageLayout(fit), background);

    public static LcdContent Load(string path, LcdImageLayout fit, Color background)
    {
        var content = new LcdContent { SourcePath = path };
        using var img = Image.FromFile(path);

        var timeDim = img.FrameDimensionsList.Contains(FrameDimension.Time.Guid) ? FrameDimension.Time : null;
        int count = timeDim != null ? img.GetFrameCount(timeDim) : 1;
        if (count <= 1 || timeDim == null)
        {
            content.Frames.Add(FrameEncoder.Prepare(img, fit, background));
            content.DelaysMs.Add(0);
            return content;
        }

        byte[]? delays = null;
        try { delays = img.GetPropertyItem(0x5100)?.Value; } catch { }
        count = Math.Min(count, MaxFrames);
        for (int i = 0; i < count; i++)
        {
            img.SelectActiveFrame(timeDim, i);
            content.Frames.Add(FrameEncoder.Prepare(img, fit, background));
            int d = 100;
            if (delays != null && delays.Length >= (i + 1) * 4)
                d = BitConverter.ToInt32(delays, i * 4) * 10;
            if (d < 20) d = 100; // GIFs com atraso 0 sao exibidos a ~10 fps pelos navegadores
            content.DelaysMs.Add(d);
        }
        return content;
    }

    public void Dispose()
    {
        foreach (var f in Frames) f.Dispose();
        Frames.Clear();
    }
}
