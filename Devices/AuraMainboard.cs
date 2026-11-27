using System.Drawing;
using System.Text;
using HidSharp;

namespace TufLc3Control.Devices;

/// <summary>Efeitos do controlador Aura USB (valores do firmware, conforme OpenRGB AsusAuraUSBController.h).</summary>
public enum AuraMode : byte
{
    Off = 0,
    Static = 1,
    Breathing = 2,
    Flashing = 3,
    SpectrumCycle = 4,
    Rainbow = 5,
    SpectrumCycleBreathing = 6,
    ChaseFade = 7,
    SpectrumCycleChaseFade = 8,
    Chase = 9,
    SpectrumCycleChase = 10,
    SpectrumCycleWave = 11,
    ChaseRainbowPulse = 12,
    RandomFlicker = 13,
    GentleTransition = 16,
    WavePropagation = 17,
    WavePropagationPause = 18,
    RedPulse = 19,
    Direct = 0xFF,
}

public sealed record AuraEffectInfo(AuraMode Mode, string Nome, bool UsaCor)
{
    public override string ToString() => Nome;
}

/// <summary>
/// Controlador "AURA LED Controller" da placa-mae (USB VID 0B05 PID 19AF, interface HID com usage page 0xFF72).
/// Protocolo portado do OpenRGB (AsusAuraUSBController / AsusAuraMainboardController, GPL-2.0).
/// Todos os pacotes tem 65 bytes e comecam com o report ID 0xEC.
/// </summary>
public sealed class AuraMainboard : IDisposable
{
    public const int Vid = 0x0B05;
    public const int Pid = 0x19AF;
    const uint VendorUsagePage = 0xFF72;
    const int ReportLength = 65;

    const byte ReportId = 0xEC;
    const byte CmdFirmware = 0x82;
    const byte CmdConfigTable = 0xB0;
    const byte CmdDirect = 0x40;
    const byte CmdEffect = 0x35;
    const byte CmdEffectColor = 0x36;
    const byte CmdCommit = 0x3F;
    const byte DirectApply = 0x80;
    const byte DirectOverflow = 0x10;
    const int LedsPerDirectPacket = 0x14;

    public static readonly AuraEffectInfo[] Effects =
    {
        new(AuraMode.Off, "Desligado", false),
        new(AuraMode.Static, "Cor estática", true),
        new(AuraMode.Breathing, "Respiração", true),
        new(AuraMode.Flashing, "Piscar", true),
        new(AuraMode.SpectrumCycle, "Ciclo de cores", false),
        new(AuraMode.Rainbow, "Arco-íris", false),
        new(AuraMode.SpectrumCycleBreathing, "Respiração arco-íris", false),
        new(AuraMode.ChaseFade, "Perseguição com fade", true),
        new(AuraMode.SpectrumCycleChaseFade, "Perseguição arco-íris com fade", false),
        new(AuraMode.Chase, "Perseguição", true),
        new(AuraMode.SpectrumCycleChase, "Perseguição arco-íris", false),
        new(AuraMode.SpectrumCycleWave, "Onda arco-íris", false),
        new(AuraMode.ChaseRainbowPulse, "Pulso arco-íris", false),
        new(AuraMode.RandomFlicker, "Cintilação aleatória", true),
        new(AuraMode.GentleTransition, "Transição suave", true),
        new(AuraMode.WavePropagation, "Propagação de onda", true),
        new(AuraMode.WavePropagationPause, "Propagação de onda com pausa", true),
        new(AuraMode.RedPulse, "Pulso vermelho", false),
    };

    readonly HidDevice _device;
    readonly HidStream _stream;
    readonly object _lock = new();

    public string DevicePath => _device.DevicePath;
    public string Firmware { get; private set; } = "";
    public byte[] ConfigTable { get; } = new byte[60];
    /// <summary>Quantidade de headers ARGB (endereçáveis) do controlador.</summary>
    public int ArgbHeaders { get; private set; }
    /// <summary>LEDs fixos da placa-mae controlados por este chip (0 na TUF B850-E).</summary>
    public int MainboardLeds { get; private set; }
    public int RgbHeaders { get; private set; }
    /// <summary>Firmware AULA3-AR32: canais de efeito ARGB comecam em 0 (ver OpenRGB).</summary>
    public bool ArgbEffectChannelsFromZero { get; private set; }

    AuraMainboard(HidDevice device, HidStream stream)
    {
        _device = device;
        _stream = stream;
        _stream.ReadTimeout = 1500;
        _stream.WriteTimeout = 1500;
    }

    public static HidDevice? Find()
    {
        foreach (var dev in DeviceList.Local.GetHidDevices(Vid, Pid))
        {
            try
            {
                if (dev.GetMaxOutputReportLength() != ReportLength) continue;
                var rd = dev.GetReportDescriptor();
                bool vendorPage = rd.DeviceItems.Any(di => di.Usages.GetAllValues().Any(u => (u >> 16) == VendorUsagePage));
                if (vendorPage) return dev;
            }
            catch { /* interface sem descritor acessivel */ }
        }
        return null;
    }

    /// <summary>Abre o controlador, le firmware e tabela de configuracao. Retorna null se nao houver dispositivo.</summary>
    public static AuraMainboard? Open()
    {
        var dev = Find();
        if (dev == null) return null;
        var stream = dev.Open();
        var ctl = new AuraMainboard(dev, stream);
        try
        {
            ctl.Initialize();
            return ctl;
        }
        catch
        {
            ctl.Dispose();
            throw;
        }
    }

    void Initialize()
    {
        var fw = Query(CmdFirmware);
        if (fw[1] == 0x02)
            Firmware = Encoding.ASCII.GetString(fw, 2, 16).TrimEnd('\0', ' ');

        var cfg = Query(CmdConfigTable);
        if (cfg[1] != 0x30)
            throw new IOException("O controlador Aura não respondeu à tabela de configuração (resposta 0x" + cfg[1].ToString("X2") + ").");
        Array.Copy(cfg, 4, ConfigTable, 0, 60);

        ArgbHeaders = ConfigTable[0x02];
        MainboardLeds = ConfigTable[0x1B];
        RgbHeaders = ConfigTable[0x1D];
        if (MainboardLeds < RgbHeaders) RgbHeaders = 0;
        ArgbEffectChannelsFromZero = Firmware.StartsWith("AULA3-AR32", StringComparison.Ordinal);

        // Pacote que o OpenRGB envia ao iniciar os controladores de placa-mae ("SetGen1").
        var buf = NewPacket();
        buf[1] = 0x52; buf[2] = 0x53; buf[3] = 0x00; buf[4] = 0x01;
        Write(buf);
    }

    static byte[] NewPacket()
    {
        var b = new byte[ReportLength];
        b[0] = ReportId;
        return b;
    }

    void Write(byte[] packet)
    {
        lock (_lock) _stream.Write(packet, 0, ReportLength);
    }

    byte[] Query(byte cmd)
    {
        var buf = NewPacket();
        buf[1] = cmd;
        lock (_lock)
        {
            _stream.Write(buf, 0, ReportLength);
            var reply = new byte[ReportLength];
            int n = _stream.Read(reply, 0, ReportLength);
            if (n < 2) throw new IOException("Resposta curta do controlador Aura.");
            return reply;
        }
    }

    /// <summary>Canal de efeito do header ARGB i (0-based), seguindo a logica do OpenRGB.</summary>
    int EffectChannel(int header)
    {
        if (MainboardLeds > 0 && !ArgbEffectChannelsFromZero) return header + 1;
        return header;
    }

    /// <summary>Posicao do LED "virtual" do header ARGB no pacote de cor dos efeitos.</summary>
    int LedSlot(int header) => (MainboardLeds > 0 ? MainboardLeds : 0) + header;

    /// <summary>
    /// Define o efeito e a cor de um conjunto de headers ARGB. O efeito e enviado por canal; a cor vai num unico
    /// pacote com a mascara de todos os headers escolhidos. Nao persiste ate <see cref="Commit"/>.
    /// </summary>
    public void SetEffect(IEnumerable<int> headers, AuraMode mode, Color color)
    {
        var list = headers.Where(h => h >= 0 && h < ArgbHeaders).Distinct().OrderBy(h => h).ToArray();
        if (list.Length == 0) return;

        foreach (var h in list)
        {
            var eff = NewPacket();
            eff[1] = CmdEffect;
            eff[2] = (byte)EffectChannel(h);
            eff[3] = 0x00;
            eff[4] = 0x00; // 0x01 = "shutdown effect" (so para LEDs fixos da placa)
            eff[5] = (byte)mode;
            Write(eff);
        }

        if (mode == AuraMode.Direct) return;

        ushort mask = 0;
        var col = NewPacket();
        col[1] = CmdEffectColor;
        col[4] = 0x00;
        foreach (var h in list)
        {
            int slot = LedSlot(h);
            if (slot > 19) continue;
            mask |= (ushort)(1 << slot);
            col[5 + slot * 3] = color.R;
            col[6 + slot * 3] = color.G;
            col[7 + slot * 3] = color.B;
        }
        col[2] = (byte)(mask >> 8);
        col[3] = (byte)(mask & 0xFF);
        Write(col);
    }

    /// <summary>Modo direto: cor individual por LED de um header (nao persiste; precisa do app rodando).</summary>
    public void SetDirect(int header, ReadOnlySpan<Color> colors)
    {
        EnterDirect(header);
        SendDirectColors(header, colors);
    }

    /// <summary>Coloca o canal do header em modo direto (uma vez; depois so <see cref="SendDirectColors"/>).</summary>
    public void EnterDirect(int header)
    {
        if (header < 0 || header >= ArgbHeaders) return;
        var eff = NewPacket();
        eff[1] = CmdEffect; eff[2] = (byte)EffectChannel(header); eff[5] = (byte)AuraMode.Direct;
        Write(eff);
    }

    /// <summary>Envia um quadro de cores por LED para um header ja em modo direto (ate 20 LEDs por pacote).</summary>
    public void SendDirectColors(int header, ReadOnlySpan<Color> colors)
    {
        if (header < 0 || header >= ArgbHeaders || colors.Length == 0) return;
        byte command = (byte)header;
        int offset = 0, configured = 0, total = colors.Length;
        while (configured < total)
        {
            int inPacket = Math.Min(LedsPerDirectPacket, total - configured);
            if (configured + inPacket >= total) command |= DirectApply;
            var buf = NewPacket();
            buf[1] = CmdDirect; buf[2] = command; buf[3] = (byte)offset; buf[4] = (byte)inPacket;
            for (int i = 0; i < inPacket; i++)
            {
                var c = colors[configured + i];
                buf[5 + i * 3] = c.R; buf[6 + i * 3] = c.G; buf[7 + i * 3] = c.B;
            }
            Write(buf);
            configured += inPacket;
            offset += inPacket;
            if (configured > 255) { command |= DirectOverflow; offset = configured - 256; }
        }
    }

    /// <summary>Grava o estado atual na flash do controlador (persiste sem o app e apos reiniciar).</summary>
    public void Commit()
    {
        var buf = NewPacket();
        buf[1] = CmdCommit;
        buf[2] = 0x55;
        Write(buf);
    }

    public void Dispose()
    {
        try { _stream.Dispose(); } catch { }
    }
}
