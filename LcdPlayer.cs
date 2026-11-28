using System.Diagnostics;
using System.Drawing;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;
using TufLc3Control.Sensors;

namespace TufLc3Control;

/// <param name="Transform">Rotacao/espelho escolhidos pelo usuario (aparecem tambem na previa).</param>
/// <param name="MountRotation">Orientacao fisica do cooler, aplicada so ao quadro enviado ao LCD.</param>
public sealed record LcdPlayOptions(int StaticRefreshMs, int JpegQuality, int MaxPackets, int MaxGifFps,
    OverlayStyle? Overlay, FrameTransform Transform, int MountRotation = 0);

/// <summary>
/// Thread que envia quadros ao LCD continuamente: imagem estatica reenviada a cada N ms (o painel volta
/// a animacao padrao se parar de receber), GIF no ritmo dos seus atrasos, com overlay opcional
/// (relogio / temperatura) e rotacao/espelhamento do quadro final.
/// </summary>
public sealed class LcdPlayer : IDisposable
{
    readonly Func<Lc3Lcd?> _lcdProvider;
    readonly Action<Exception> _onDeviceError;
    Thread? _thread;
    ManualResetEventSlim _stop = new(false);
    LcdContent? _content;
    LcdPlayOptions? _options;
    CpuTemperature? _temp;

    public bool IsRunning => _thread is { IsAlive: true };
    public string Status { get; private set; } = "parado";
    public int LastQuality { get; private set; }
    public int LastFrameBytes { get; private set; }
    public long FramesSent { get; private set; }
    public long AcksMissed { get; private set; }
    public string TemperatureStatus => _temp?.Status ?? "";
    public event Action? StatusChanged;

    public LcdPlayer(Func<Lc3Lcd?> lcdProvider, Action<Exception> onDeviceError)
    {
        _lcdProvider = lcdProvider;
        _onDeviceError = onDeviceError;
    }

    public void Start(LcdContent content, LcdPlayOptions options)
    {
        Stop();
        _content = content;
        _options = options;
        _stop = new ManualResetEventSlim(false);
        _thread = new Thread(Loop) { IsBackground = true, Name = "LcdPlayer", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public void Stop()
    {
        if (_thread == null) return;
        _stop.Set();
        if (!_thread.Join(2000)) { /* thread presa em I/O: fica em background */ }
        _thread = null;
        _content?.Dispose();
        _content = null;
        SetStatus("parado");
    }

    void SetStatus(string s)
    {
        Status = s;
        Log.Write($"player: {s} (quadros={FramesSent}, semAck={AcksMissed}, bytes={LastFrameBytes}, q={LastQuality})");
        StatusChanged?.Invoke();
    }

    void Loop()
    {
        var content = _content!;
        var opt = _options!;
        var cache = new Dictionary<(int, string), byte[]>();
        string lastKey = "";
        string lastTemp = "";
        var mount = new FrameTransform(opt.MountRotation, false, false);
        bool needsScratch = opt.Overlay != null || !opt.Transform.IsIdentity || !mount.IsIdentity;
        Bitmap? scratch = needsScratch ? new Bitmap(Lc3Lcd.Width, Lc3Lcd.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb) : null;
        if (opt.Overlay is { ShowTemperature: true }) _temp ??= new CpuTemperature();
        int idx = 0, misses = 0;
        var sw = Stopwatch.StartNew();
        SetStatus("exibindo");

        try
        {
            while (!_stop.IsSet)
            {
                sw.Restart();
                var lcd = _lcdProvider();
                if (lcd == null)
                {
                    SetStatus("aguardando o LCD...");
                    if (_stop.Wait(1000)) break;
                    continue;
                }

                OverlayText? text = null;
                string key = "";
                if (opt.Overlay != null)
                {
                    float? t = opt.Overlay.ShowTemperature ? _temp!.Read() : null;
                    text = FrameEncoder.CurrentText(opt.Overlay, t);
                    key = text.Key;
                    if (key != lastKey) { cache.Clear(); lastKey = key; }
                    if (opt.Overlay.ShowTemperature && text.Temperature != lastTemp)
                    {
                        lastTemp = text.Temperature;
                        Log.Write($"temperatura: {text.Temperature} ({_temp!.Status})");
                    }
                }

                if (!cache.TryGetValue((idx, key), out var jpeg))
                {
                    Bitmap src = content.Frames[idx];
                    if (scratch != null)
                    {
                        using (var g = Graphics.FromImage(scratch)) g.DrawImageUnscaled(src, 0, 0);
                        if (text != null) FrameEncoder.DrawOverlay(scratch, text, opt.Overlay!);
                        opt.Transform.Apply(scratch);
                        mount.Apply(scratch);
                        src = scratch;
                    }
                    jpeg = FrameEncoder.EncodeToFit(src, opt.JpegQuality, opt.MaxPackets, out int q);
                    LastQuality = q;
                    if (cache.Count > LcdContent.MaxFrames) cache.Clear();
                    cache[(idx, key)] = jpeg;
                }
                LastFrameBytes = jpeg.Length;

                bool ok;
                try { ok = lcd.SendFrame(jpeg, opt.MaxPackets); }
                catch (IOException ex) { _onDeviceError(ex); SetStatus("LCD desconectado, tentando de novo..."); if (_stop.Wait(1500)) break; continue; }
                catch (ObjectDisposedException) { if (_stop.Wait(500)) break; continue; }

                FramesSent++;
                if (ok) misses = 0; else { AcksMissed++; misses++; }
                if (misses == 10) SetStatus("LCD não confirma os quadros (sem ack)");
                else if (misses == 0 && FramesSent % 20 == 1) SetStatus(content.IsAnimated ? $"exibindo GIF ({content.Frames.Count} quadros)" : "exibindo imagem");

                int delay = content.IsAnimated
                    ? Math.Max(content.DelaysMs[idx], 1000 / Math.Max(1, opt.MaxGifFps))
                    : opt.StaticRefreshMs;
                // relogio com segundos: nao deixa o reenvio passar de 1 s para o texto nao atrasar
                if (opt.Overlay is { ShowClock: true, ClockSeconds: true } && delay > 1000) delay = 1000;
                idx = (idx + 1) % content.Frames.Count;

                int remaining = delay - (int)sw.ElapsedMilliseconds;
                if (remaining > 0 && _stop.Wait(remaining)) break;
            }
        }
        catch (Exception ex)
        {
            SetStatus("erro: " + ex.Message);
        }
        finally
        {
            scratch?.Dispose();
        }
    }

    public void Dispose()
    {
        Stop();
        _temp?.Dispose();
        _temp = null;
    }
}
