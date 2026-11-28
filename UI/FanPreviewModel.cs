using System.Drawing;
using TufLc3Control.Devices;

namespace TufLc3Control.UI;

/// <summary>
/// Calcula os quadros da previa das fans. Efeitos multicor usam o mesmo motor que roda nas fans;
/// efeitos do controlador sao aproximados (o firmware anima sozinho e nao devolve o quadro).
/// </summary>
public sealed class FanPreviewModel
{
    static readonly Color[] Rainbow =
    {
        Color.FromArgb(255, 0, 0), Color.FromArgb(255, 128, 0), Color.FromArgb(255, 230, 0), Color.FromArgb(0, 255, 60),
        Color.FromArgb(0, 220, 255), Color.FromArgb(40, 80, 255), Color.FromArgb(190, 0, 255),
    };

    readonly Random _rng = new(7);
    float[] _twinkle = Array.Empty<float>();

    float[] Twinkle(int n)
    {
        if (_twinkle.Length != n) { _twinkle = new float[n]; Array.Fill(_twinkle, -1f); }
        return _twinkle;
    }

    public void RenderMulti(MultiEffect effect, IReadOnlyList<Color> colors, int speed, double brightness, double t, Color[] leds)
    {
        if (colors.Count == 0) { Array.Fill(leds, Color.Black); return; }
        FanEffects.Render(effect, colors, t, speed, brightness, leds, _rng, Twinkle(leds.Length));
    }

    public void RenderHardware(AuraMode mode, Color c, double t, Color[] leds)
    {
        var one = new[] { c };
        void R(MultiEffect e, IReadOnlyList<Color> cols) => FanEffects.Render(e, cols, t, 50, 1.0, leds, _rng, Twinkle(leds.Length));
        switch (mode)
        {
            case AuraMode.Off: Array.Fill(leds, Color.Black); break;
            case AuraMode.Static: case AuraMode.Direct: Array.Fill(leds, c); break;
            case AuraMode.Breathing: R(MultiEffect.Breathing, one); break;
            case AuraMode.Flashing: Array.Fill(leds, (t * 2 % 1) < 0.5 ? c : Color.Black); break;
            case AuraMode.SpectrumCycle: R(MultiEffect.Cycle, Rainbow); break;
            case AuraMode.Rainbow: case AuraMode.SpectrumCycleWave: R(MultiEffect.Wave, Rainbow); break;
            case AuraMode.SpectrumCycleBreathing: R(MultiEffect.Breathing, Rainbow); break;
            case AuraMode.ChaseFade: case AuraMode.Chase: R(MultiEffect.Comet, one); break;
            case AuraMode.SpectrumCycleChaseFade: case AuraMode.SpectrumCycleChase: case AuraMode.ChaseRainbowPulse: R(MultiEffect.Comet, Rainbow); break;
            case AuraMode.RandomFlicker: R(MultiEffect.Twinkle, one); break;
            case AuraMode.GentleTransition: R(MultiEffect.Cycle, new[] { c, Theme.Blend(Color.Black, c, 0.25) }); break;
            case AuraMode.WavePropagation: case AuraMode.WavePropagationPause: R(MultiEffect.Wave, new[] { c, Color.Black }); break;
            case AuraMode.RedPulse: R(MultiEffect.Breathing, new[] { Color.Red }); break;
            default: Array.Fill(leds, c); break;
        }
    }
}
