using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;

namespace TufLc3Control;

public sealed class AppSettings
{
    public static string Directory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TufLc3Control");
    /// <summary>Caminho alternativo do settings.json (argumento --settings), para testes ou perfis.</summary>
    public static string? OverridePath { get; set; }
    public static string FilePath => OverridePath ?? Path.Combine(Directory, "settings.json");

    // Geral
    public bool StartMinimized { get; set; } = true;

    // Fans ARGB (controlador Aura da placa-mae)
    public int[] FanHeaders { get; set; } = { 0, 1, 2 };
    public AuraMode FanMode { get; set; } = AuraMode.Static;
    public string FanColor { get; set; } = "#FF3C00";
    public int FanBrightness { get; set; } = 100;
    public bool FansAutoApply { get; set; } = false;
    /// <summary>Modo das fans: false = efeito gravado no controlador, true = multicor animado pelo app.</summary>
    public bool? FanUseMulti { get; set; }

    // Efeitos multicor (modo direto, calculados pelo app)
    public MultiEffect MultiEffect { get; set; } = MultiEffect.Wave;
    public string[] MultiColors { get; set; } = { "#FF3C00", "#FFC800", "#0080FF" };
    public int MultiSpeed { get; set; } = 50;
    public int LedsPerHeader { get; set; } = 36;
    public bool MultiAutoStart { get; set; } = false;

    // LCD
    public int LcdBrightness { get; set; } = 80;
    public string? LcdImagePath { get; set; }
    public LcdFit LcdFit { get; set; } = LcdFit.Fill;
    /// <summary>Zoom da imagem em porcentagem (100 = conforme o ajuste).</summary>
    public int LcdZoom { get; set; } = 100;
    public int LcdOffsetX { get; set; } = 0;
    public int LcdOffsetY { get; set; } = 0;
    public int OverlayDateSize { get; set; } = 28;
    public int OverlayTempSize { get; set; } = 50;
    public int OverlayOffsetX { get; set; } = 0;
    public int OverlayOffsetY { get; set; } = 0;
    public bool LcdAutoStart { get; set; } = false;
    public bool LcdApplyBrightnessOnStart { get; set; } = true;
    public bool OverlayTemperature { get; set; } = false;
    public bool OverlayClock { get; set; } = false;
    public bool OverlayClockSeconds { get; set; } = false;
    public bool OverlayDate { get; set; } = false;
    /// <summary>Rotacao do quadro final em graus (0, 90, 180, 270), para coolers montados girados.</summary>
    public int LcdRotation { get; set; } = 0;
    /// <summary>
    /// Orientacao fisica do cooler (0/90/180/270): aplicada SO ao quadro enviado ao LCD, para a previa mostrar
    /// a imagem exatamente como aparece no cooler. No TUF LC III testado o painel precisa de 180.
    /// </summary>
    public int? LcdMountRotation { get; set; }
    public bool LcdFlipHorizontal { get; set; } = false;
    public bool LcdFlipVertical { get; set; } = false;
    public OverlayPosition OverlayPosition { get; set; } = OverlayPosition.Center;
    public int OverlayFontSize { get; set; } = 84;
    public string OverlayColor { get; set; } = "#FFFFFF";
    public bool OverlayShowLabel { get; set; } = true;
    public string LcdBackgroundColor { get; set; } = "#000000";
    public int StaticRefreshMs { get; set; } = 250;
    public int JpegQuality { get; set; } = 85;
    public int MaxPackets { get; set; } = Lc3Lcd.ObservedMaxPackets;
    public int MaxGifFps { get; set; } = 25;

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts);
                if (s != null) return s.Sanitize();
            }
        }
        catch { /* arquivo corrompido: volta ao padrao */ }
        // instalacao nova: o painel do TUF LC III aparece invertido sem a correcao de 180 graus
        return new AppSettings { LcdMountRotation = 180, FanUseMulti = false };
    }

    static int NormRotation(int r) => ((r % 360) + 360) % 360 / 90 * 90;

    public void Save()
    {
        System.IO.Directory.CreateDirectory(Directory);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
    }

    AppSettings Sanitize()
    {
        FanBrightness = Math.Clamp(FanBrightness, 0, 100);
        LcdBrightness = Math.Clamp(LcdBrightness, 0, 100);
        StaticRefreshMs = Math.Clamp(StaticRefreshMs, 50, 10000);
        JpegQuality = Math.Clamp(JpegQuality, 10, 100);
        MaxPackets = Math.Clamp(MaxPackets, 1, 64);
        MaxGifFps = Math.Clamp(MaxGifFps, 1, 60);
        OverlayFontSize = Math.Clamp(OverlayFontSize, 8, 240);
        OverlayDateSize = Math.Clamp(OverlayDateSize, 8, 240);
        OverlayTempSize = Math.Clamp(OverlayTempSize, 8, 240);
        OverlayOffsetX = Math.Clamp(OverlayOffsetX, -320, 320);
        OverlayOffsetY = Math.Clamp(OverlayOffsetY, -320, 320);
        LcdZoom = Math.Clamp(LcdZoom, 10, 400);
        LcdOffsetX = Math.Clamp(LcdOffsetX, -320, 320);
        LcdOffsetY = Math.Clamp(LcdOffsetY, -320, 320);
        LcdRotation = NormRotation(LcdRotation);
        if (LcdMountRotation == null)
        {
            // versao 0.1: a "rotacao" girava tambem a previa. Ela vira a orientacao do cooler (o LCD continua
            // mostrando exatamente o mesmo) e a previa passa a mostrar a imagem como no cooler.
            LcdMountRotation = LcdRotation;
            LcdRotation = 0;
        }
        LcdMountRotation = NormRotation(LcdMountRotation.Value);
        FanUseMulti ??= MultiAutoStart;
        FanHeaders ??= new[] { 0, 1, 2 };
        MultiSpeed = Math.Clamp(MultiSpeed, 1, 100);
        LedsPerHeader = Math.Clamp(LedsPerHeader, 1, 240);
        if (MultiColors == null || MultiColors.Length == 0) MultiColors = new[] { "#FF3C00", "#0080FF" };
        if (MultiColors.Length > 8) MultiColors = MultiColors.Take(8).ToArray();
        return this;
    }

    public static Color ParseColor(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                var c = ColorTranslator.FromHtml(hex.Trim());
                return Color.FromArgb(255, c.R, c.G, c.B);
            }
        }
        catch { }
        return fallback;
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
