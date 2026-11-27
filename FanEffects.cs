using System.Diagnostics;
using System.Drawing;
using TufLc3Control.Devices;

namespace TufLc3Control;

/// <summary>Efeitos multicor calculados pelo app e enviados em modo direto (LED a LED).</summary>
public enum MultiEffect
{
    Gradient,        // gradiente fixo ao longo das fans
    Segments,        // blocos de cor
    Breathing,       // respira alternando as cores
    Cycle,           // todas as LEDs fazem fade entre as cores
    Comet,           // cometa com cauda, cabeca troca de cor a cada volta
    Wave,            // gradiente ciclico que percorre a fita
    Twinkle,         // pontos que acendem/apagam nas cores escolhidas
    StarryNight,     // ceu (1a cor) com estrelas (demais cores) acendendo e apagando
}

public sealed record MultiEffectInfo(MultiEffect Effect, string Nome, string Dica)
{
    public override string ToString() => Nome;
}

public static class FanEffects
{
    public static readonly MultiEffectInfo[] All =
    {
        new(MultiEffect.Gradient, "Gradiente", "Degradê fixo da primeira à última cor ao longo das LEDs."),
        new(MultiEffect.Segments, "Segmentos", "Divide as LEDs em blocos, um por cor."),
        new(MultiEffect.Breathing, "Respiração multicor", "Acende e apaga suavemente, trocando de cor a cada respiração."),
        new(MultiEffect.Cycle, "Ciclo de cores", "Todas as LEDs fazem fade de uma cor para a próxima, em loop."),
        new(MultiEffect.Comet, "Cometa", "Um ponto com cauda percorre as LEDs; a cor muda a cada volta."),
        new(MultiEffect.Wave, "Onda", "Degradê cíclico com as cores escolhidas correndo pela fita."),
        new(MultiEffect.Twinkle, "Cintilação", "Pontos aleatórios acendem e apagam nas cores escolhidas."),
        new(MultiEffect.StarryNight, "Céu estrelado", "A primeira cor é o céu (fundo); as demais são estrelas que acendem e apagam aleatoriamente, como o Starry-Night do Armoury."),
    };

    static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (int)Math.Round(a.R + (b.R - a.R) * t),
            (int)Math.Round(a.G + (b.G - a.G) * t),
            (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    static Color Scale(Color c, double k)
    {
        k = Math.Clamp(k, 0, 1);
        return Color.FromArgb((int)Math.Round(c.R * k), (int)Math.Round(c.G * k), (int)Math.Round(c.B * k));
    }

    /// <summary>Cor numa paleta linear (0 = primeira cor, 1 = ultima).</summary>
    static Color Palette(IReadOnlyList<Color> colors, double p)
    {
        if (colors.Count == 1) return colors[0];
        p = Math.Clamp(p, 0, 1) * (colors.Count - 1);
        int i = Math.Min((int)Math.Floor(p), colors.Count - 2);
        return Lerp(colors[i], colors[i + 1], p - i);
    }

    /// <summary>Cor numa paleta ciclica (volta da ultima para a primeira).</summary>
    static Color CyclicPalette(IReadOnlyList<Color> colors, double p)
    {
        if (colors.Count == 1) return colors[0];
        p = (p % 1 + 1) % 1 * colors.Count;
        int i = (int)Math.Floor(p) % colors.Count;
        return Lerp(colors[i], colors[(i + 1) % colors.Count], p - Math.Floor(p));
    }

    /// <summary>Periodo em segundos a partir da velocidade (1 lento ... 100 rapido).</summary>
    public static double Period(int speed) => 8.0 * Math.Pow(0.08, Math.Clamp(speed, 1, 100) / 100.0);

    /// <summary>Calcula o quadro: <paramref name="t"/> em segundos desde o inicio.</summary>
    public static void Render(MultiEffect effect, IReadOnlyList<Color> colors, double t, int speed, double brightness, Span<Color> leds, Random rng, float[] twinkle)
    {
        int n = leds.Length;
        if (n == 0 || colors.Count == 0) return;
        double P = Period(speed);

        switch (effect)
        {
            case MultiEffect.Gradient:
                for (int i = 0; i < n; i++) leds[i] = Palette(colors, n == 1 ? 0 : (double)i / (n - 1));
                break;

            case MultiEffect.Segments:
                for (int i = 0; i < n; i++) leds[i] = colors[Math.Min(colors.Count - 1, i * colors.Count / n)];
                break;

            case MultiEffect.Breathing:
            {
                double cycle = t / P;
                int k = (int)Math.Floor(cycle) % colors.Count;
                double phase = cycle - Math.Floor(cycle);
                double k2 = 0.5 - 0.5 * Math.Cos(phase * 2 * Math.PI); // 0 -> 1 -> 0
                var c = Scale(colors[k], 0.03 + 0.97 * k2);
                for (int i = 0; i < n; i++) leds[i] = c;
                break;
            }

            case MultiEffect.Cycle:
            {
                var c = CyclicPalette(colors, t / (P * colors.Count));
                for (int i = 0; i < n; i++) leds[i] = c;
                break;
            }

            case MultiEffect.Comet:
            {
                int tail = Math.Max(3, n / 4);
                double span = n + tail;
                double pos = t / P * span;
                int lap = (int)Math.Floor(pos / span);
                double head = pos % span;
                var c = colors[lap % colors.Count];
                for (int i = 0; i < n; i++)
                {
                    double d = head - i;
                    leds[i] = d >= 0 && d < tail ? Scale(c, Math.Pow(1 - d / tail, 2)) : Color.Black;
                }
                break;
            }

            case MultiEffect.Wave:
                for (int i = 0; i < n; i++) leds[i] = CyclicPalette(colors, (double)i / n - t / (P * 2));
                break;

            case MultiEffect.StarryNight:
            {
                // ceu escurecido de fundo; estrelas nascem aleatoriamente e fazem um pulso de brilho
                var sky = Scale(colors[0], 0.35);
                var stars = colors.Count > 1 ? colors.Skip(1).ToList() : new List<Color> { Color.White };
                double dt = 1.0 / Math.Max(1, FanEffectPlayer.Fps) / (P * 0.6);
                double birth = 0.012 * (8.0 / P); // mais rapido = mais estrelas por segundo
                for (int i = 0; i < n; i++)
                {
                    if (twinkle[i] < 0)
                    {
                        if (rng.NextDouble() < birth) twinkle[i] = 0;
                        leds[i] = sky;
                        continue;
                    }
                    twinkle[i] += (float)dt;
                    if (twinkle[i] >= 1) { twinkle[i] = -1; leds[i] = sky; continue; }
                    double k = Math.Sin(twinkle[i] * Math.PI);
                    leds[i] = Lerp(sky, stars[(i * 13) % stars.Count], k);
                }
                break;
            }

            case MultiEffect.Twinkle:
            {
                // twinkle[i]: fase 0..1 de cada LED; valor negativo = apagada
                double dt = 1.0 / Math.Max(1, FanEffectPlayer.Fps) / (P * 0.5);
                for (int i = 0; i < n; i++)
                {
                    if (twinkle[i] < 0)
                    {
                        if (rng.NextDouble() < 0.02 * (100.0 / P)) twinkle[i] = 0;
                        leds[i] = Color.Black;
                        continue;
                    }
                    twinkle[i] += (float)dt;
                    if (twinkle[i] >= 1) { twinkle[i] = -1; leds[i] = Color.Black; continue; }
                    double k = Math.Sin(twinkle[i] * Math.PI);
                    leds[i] = Scale(colors[(i * 7 + (int)(t / P)) % colors.Count], k);
                }
                break;
            }
        }

        if (brightness < 0.999)
            for (int i = 0; i < n; i++) leds[i] = Scale(leds[i], brightness);
    }
}

public sealed record FanEffectOptions(MultiEffect Effect, IReadOnlyList<Color> Colors, int Speed, int LedsPerHeader, int[] Headers, double Brightness);

/// <summary>Thread que calcula e envia os quadros do efeito multicor ao controlador Aura em modo direto.</summary>
public sealed class FanEffectPlayer : IDisposable
{
    public const int Fps = 20;
    readonly Func<AuraMainboard?> _aura;
    readonly Action<Exception> _onError;
    Thread? _thread;
    ManualResetEventSlim _stop = new(false);
    FanEffectOptions? _opt;

    public bool IsRunning => _thread is { IsAlive: true };
    public string Status { get; private set; } = "parado";
    public long FramesSent { get; private set; }
    public event Action? StatusChanged;

    public FanEffectPlayer(Func<AuraMainboard?> aura, Action<Exception> onError)
    {
        _aura = aura; _onError = onError;
    }

    public void Start(FanEffectOptions opt)
    {
        Stop();
        _opt = opt;
        _stop = new ManualResetEventSlim(false);
        _thread = new Thread(Loop) { IsBackground = true, Name = "FanEffects", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public void Stop()
    {
        if (_thread == null) return;
        _stop.Set();
        _thread.Join(1500);
        _thread = null;
        SetStatus("parado");
    }

    void SetStatus(string s)
    {
        Status = s;
        Log.Write($"fans: {s} (quadros={FramesSent})");
        StatusChanged?.Invoke();
    }

    void Loop()
    {
        var opt = _opt!;
        var leds = new Color[opt.LedsPerHeader];
        var twinkle = new float[opt.LedsPerHeader];
        Array.Fill(twinkle, -1f);
        var rng = new Random();
        var sw = Stopwatch.StartNew();
        AuraMainboard? entered = null;
        SetStatus("rodando");
        int frameMs = 1000 / Fps;
        try
        {
            while (!_stop.IsSet)
            {
                long frameStart = sw.ElapsedMilliseconds;
                var aura = _aura();
                if (aura == null)
                {
                    entered = null;
                    SetStatus("aguardando o controlador Aura...");
                    if (_stop.Wait(1000)) break;
                    continue;
                }
                try
                {
                    if (!ReferenceEquals(entered, aura))
                    {
                        foreach (var h in opt.Headers) aura.EnterDirect(h);
                        entered = aura;
                        if (FramesSent > 0) SetStatus("rodando");
                    }
                    FanEffects.Render(opt.Effect, opt.Colors, sw.Elapsed.TotalSeconds, opt.Speed, opt.Brightness, leds, rng, twinkle);
                    foreach (var h in opt.Headers) aura.SendDirectColors(h, leds);
                    FramesSent++;
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException)
                {
                    entered = null;
                    _onError(ex);
                    if (_stop.Wait(1500)) break;
                    continue;
                }
                int remaining = frameMs - (int)(sw.ElapsedMilliseconds - frameStart);
                if (remaining > 0 && _stop.Wait(remaining)) break;
            }
        }
        catch (Exception ex)
        {
            SetStatus("erro: " + ex.Message);
        }
    }

    public void Dispose() => Stop();
}
