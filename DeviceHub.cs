using System.Drawing;
using HidSharp;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;

namespace TufLc3Control;

/// <summary>Mantem as conexoes com o Aura e o LCD, reconecta quando o USB muda e aplica as configuracoes.</summary>
public sealed class DeviceHub : IDisposable
{
    readonly object _lock = new();
    readonly System.Threading.Timer _retry;
    public AppSettings Settings { get; }
    public AuraMainboard? Aura { get; private set; }
    public Lc3Lcd? Lcd { get; private set; }
    public LcdPlayer Player { get; }
    public FanEffectPlayer FanPlayer { get; }
    public string AuraError { get; private set; } = "";
    public string LcdError { get; private set; } = "";
    public string LastMessage { get; private set; } = "";

    /// <summary>Disparado em thread de fundo quando algo muda (conexao, mensagem).</summary>
    public event Action? Changed;

    public DeviceHub(AppSettings settings)
    {
        Settings = settings;
        Player = new LcdPlayer(() => Lcd, OnLcdIoError);
        Player.StatusChanged += () => Changed?.Invoke();
        FanPlayer = new FanEffectPlayer(() => Aura, OnAuraIoError);
        FanPlayer.StatusChanged += () => Changed?.Invoke();
        DeviceList.Local.Changed += (_, _) => ThreadPool.QueueUserWorkItem(_ => ConnectMissing());
        _retry = new System.Threading.Timer(_ => ConnectMissing(), null, 15000, 15000);
    }

    void Notify(string? msg = null)
    {
        if (msg != null) { LastMessage = msg; Log.Write("hub: " + msg); }
        Changed?.Invoke();
    }

    public void ConnectMissing()
    {
        bool changed = false;
        lock (_lock)
        {
            if (Aura == null)
            {
                try
                {
                    Aura = AuraMainboard.Open();
                    AuraError = Aura == null ? "controlador Aura (0B05:19AF) não encontrado" : "";
                    Log.Write(Aura != null ? $"aura: conectado fw={Aura.Firmware} headers={Aura.ArgbHeaders}" : "aura: " + AuraError);
                    changed |= Aura != null;
                }
                catch (Exception ex) { AuraError = "falha ao abrir o Aura: " + ex.Message; }
            }
            if (Lcd == null)
            {
                try
                {
                    Lcd = Lc3Lcd.Open();
                    LcdError = Lcd == null ? "LCD do cooler (0B05:1C7B) não encontrado" : "";
                    Log.Write(Lcd != null ? $"lcd: conectado serial={Lcd.Serial}" : "lcd: " + LcdError);
                    changed |= Lcd != null;
                    if (Lcd != null && Settings.LcdApplyBrightnessOnStart)
                    {
                        try { Lcd.SetBrightness(Settings.LcdBrightness); } catch { }
                    }
                }
                catch (Exception ex) { LcdError = "falha ao abrir o LCD: " + ex.Message; }
            }
        }
        if (changed) Notify();
    }

    void OnAuraIoError(Exception ex)
    {
        lock (_lock)
        {
            Aura?.Dispose();
            Aura = null;
            AuraError = "Aura desconectado: " + ex.Message;
        }
        Notify();
    }

    void OnLcdIoError(Exception ex)
    {
        lock (_lock)
        {
            Lcd?.Dispose();
            Lcd = null;
            LcdError = "LCD desconectado: " + ex.Message;
        }
        Notify();
    }

    public void Reconnect()
    {
        lock (_lock)
        {
            Aura?.Dispose(); Aura = null;
            Lcd?.Dispose(); Lcd = null;
        }
        ConnectMissing();
        Notify();
    }

    // ----- Fans ARGB -----

    public Color EffectiveFanColor()
    {
        var c = AppSettings.ParseColor(Settings.FanColor, Color.OrangeRed);
        double k = Settings.FanBrightness / 100.0;
        return Color.FromArgb((int)Math.Round(c.R * k), (int)Math.Round(c.G * k), (int)Math.Round(c.B * k));
    }

    /// <summary>Aplica efeito/cor nas fans (efeito do controlador). Para o efeito multicor se estiver rodando.</summary>
    public string? ApplyFans(bool save)
    {
        if (FanPlayer.IsRunning) FanPlayer.Stop();
        lock (_lock)
        {
            if (Aura == null) ConnectMissing();
            if (Aura == null) return AuraError;
            try
            {
                Aura.SetEffect(Settings.FanHeaders, Settings.FanMode, EffectiveFanColor());
                if (save) Aura.Commit();
                LastMessage = save ? "Efeito aplicado e salvo no controlador." : "Efeito aplicado (não salvo).";
            }
            catch (Exception ex)
            {
                Aura.Dispose(); Aura = null;
                AuraError = "erro ao enviar para o Aura: " + ex.Message;
                Log.Write("aura: " + AuraError);
                return AuraError;
            }
        }
        Notify();
        return null;
    }

    /// <summary>Inicia o efeito multicor (modo direto) com as configuracoes atuais. Retorna erro ou null.</summary>
    public string? StartMultiFans()
    {
        lock (_lock)
        {
            if (Aura == null) ConnectMissing();
            if (Aura == null) return AuraError;
        }
        var colors = Settings.MultiColors.Select(h => AppSettings.ParseColor(h, Color.OrangeRed)).ToList();
        if (colors.Count == 0) return "Escolha pelo menos uma cor.";
        var headers = Settings.FanHeaders.Where(h => h >= 0 && h < (Aura?.ArgbHeaders ?? 3)).ToArray();
        if (headers.Length == 0) return "Marque pelo menos um header ARGB.";
        var opt = new FanEffectOptions(Settings.MultiEffect, colors, Settings.MultiSpeed, Settings.LedsPerHeader, headers, Settings.FanBrightness / 100.0);
        FanPlayer.Start(opt);
        Notify("Efeito multicor iniciado (modo direto).");
        return null;
    }

    /// <summary>Para o efeito multicor e devolve as fans ao efeito do controlador configurado.</summary>
    public void StopMultiFans()
    {
        if (!FanPlayer.IsRunning) return;
        FanPlayer.Stop();
        ApplyFans(false);
        Notify("Efeito multicor parado; efeito do controlador reaplicado.");
    }

    // ----- LCD -----

    public string? SetLcdBrightness(int percent)
    {
        lock (_lock)
        {
            if (Lcd == null) ConnectMissing();
            if (Lcd == null) return LcdError;
            try { Lcd.SetBrightness(percent); }
            catch (Exception ex) { OnLcdIoError(ex); return LcdError; }
        }
        return null;
    }

    public OverlayStyle? OverlayStyleFromSettings() => Settings.OverlayTemperature || Settings.OverlayClock
        ? new OverlayStyle(Settings.OverlayPosition, Settings.OverlayFontSize,
            AppSettings.ParseColor(Settings.OverlayColor, Color.White), Settings.OverlayShowLabel,
            Settings.OverlayTemperature, Settings.OverlayClock, Settings.OverlayClockSeconds, Settings.OverlayDate,
            Settings.OverlayDateSize, Settings.OverlayTempSize, Settings.OverlayOffsetX, Settings.OverlayOffsetY)
        : null;

    public LcdImageLayout ImageLayoutFromSettings() => new(Settings.LcdFit, Settings.LcdZoom, Settings.LcdOffsetX, Settings.LcdOffsetY);

    public FrameTransform TransformFromSettings() => new(Settings.LcdRotation, Settings.LcdFlipHorizontal, Settings.LcdFlipVertical);

    /// <summary>Carrega a imagem/GIF das configuracoes e inicia a exibicao. Retorna erro ou null.</summary>
    public string? StartLcd()
    {
        LcdContent content;
        var bg = AppSettings.ParseColor(Settings.LcdBackgroundColor, Color.Black);
        try
        {
            if (!string.IsNullOrEmpty(Settings.LcdImagePath) && File.Exists(Settings.LcdImagePath))
                content = LcdContent.Load(Settings.LcdImagePath, ImageLayoutFromSettings(), bg);
            else if (Settings.OverlayTemperature || Settings.OverlayClock)
                content = LcdContent.Solid(bg);
            else
                return "Escolha uma imagem ou ative o relógio / a temperatura da CPU.";
        }
        catch (Exception ex) { return "não foi possível carregar a imagem: " + ex.Message; }

        var opt = new LcdPlayOptions(Settings.StaticRefreshMs, Settings.JpegQuality, Settings.MaxPackets,
            Settings.MaxGifFps, OverlayStyleFromSettings(), TransformFromSettings(), Settings.LcdMountRotation ?? 0);
        Player.Start(content, opt);
        Notify("Exibição no LCD iniciada.");
        return null;
    }

    public void StopLcd()
    {
        Player.Stop();
        Notify("Exibição no LCD parada.");
    }

    public void Dispose()
    {
        _retry.Dispose();
        Player.Dispose();
        if (FanPlayer.IsRunning)
        {
            // nao deixar as fans congeladas no ultimo quadro do modo direto
            FanPlayer.Stop();
            try { Aura?.SetEffect(Settings.FanHeaders, Settings.FanMode, EffectiveFanColor()); } catch { }
        }
        FanPlayer.Dispose();
        lock (_lock)
        {
            Aura?.Dispose(); Aura = null;
            Lcd?.Dispose(); Lcd = null;
        }
    }
}
