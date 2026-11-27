using HidSharp;

namespace TufLc3Control.Devices;

/// <summary>
/// LCD de 2,8" do ASUS TUF Gaming LC III 360 ARGB LCD (USB VID 0B05 PID 1C7B).
/// Protocolo levantado de captura USB publica (liquidctl#936 / usb-rea, caso "asus-tuf-lc3"):
///  - Interface 0 (relatorio de 440 bytes): brilho = 12 01 00 80 [pct] 00...
///  - Interface 1 (relatorio de 1024 bytes, entrada de 16): quadro JPEG 320x320 em pacotes de 1024 bytes,
///    cabecalho do 1o pacote 08 [n_pacotes] 00 80, dos seguintes 08 [indice] 00 00, 1020 bytes de dados cada;
///    o dispositivo responde 08 81 00... apos cada quadro.
/// Nenhum outro comando foi observado; nao ha sequencia de inicializacao alem do SET_CONFIGURATION.
/// </summary>
public sealed class Lc3Lcd : IDisposable
{
    public const int Vid = 0x0B05;
    public const int Pid = 0x1C7B;
    public const int Width = 320;
    public const int Height = 320;
    public const int PacketPayload = 1020;
    /// <summary>Maior quadro visto na captura oficial: 10 pacotes (~10 KB). Acima disso e extrapolacao.</summary>
    public const int ObservedMaxPackets = 10;

    const int CtrlReportLength = 441;  // 1 byte de report ID (0) + 440
    const int DataReportLength = 1025; // 1 byte de report ID (0) + 1024
    const int AckReportLength = 17;    // 1 byte de report ID (0) + 16

    readonly HidStream _ctrl;
    readonly HidStream _data;
    readonly object _lock = new();

    public string ControlPath { get; }
    public string DataPath { get; }
    public string Serial { get; }
    public int FramesSent { get; private set; }
    public int AcksReceived { get; private set; }
    public int LastBrightness { get; private set; } = -1;

    Lc3Lcd(HidDevice ctrlDev, HidStream ctrl, HidDevice dataDev, HidStream data)
    {
        _ctrl = ctrl; _data = data;
        ControlPath = ctrlDev.DevicePath; DataPath = dataDev.DevicePath;
        string s = "";
        try { s = dataDev.GetSerialNumber(); } catch { }
        Serial = s;
        _ctrl.WriteTimeout = 1000;
        _data.WriteTimeout = 1000;
        _data.ReadTimeout = 400;
    }

    public static bool IsPresent() => DeviceList.Local.GetHidDevices(Vid, Pid).Any();

    /// <summary>Abre as duas interfaces HID. Retorna null se o cooler nao estiver conectado.</summary>
    public static Lc3Lcd? Open()
    {
        HidDevice? ctrlDev = null, dataDev = null;
        foreach (var dev in DeviceList.Local.GetHidDevices(Vid, Pid))
        {
            int len;
            try { len = dev.GetMaxOutputReportLength(); } catch { continue; }
            if (len == CtrlReportLength) ctrlDev = dev;
            else if (len == DataReportLength) dataDev = dev;
        }
        if (ctrlDev == null || dataDev == null) return null;

        var ctrl = ctrlDev.Open();
        HidStream data;
        try { data = dataDev.Open(); }
        catch { ctrl.Dispose(); throw; }
        return new Lc3Lcd(ctrlDev, ctrl, dataDev, data);
    }

    /// <summary>Brilho do painel em porcentagem (0 a 100).</summary>
    public void SetBrightness(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        var buf = new byte[CtrlReportLength];
        buf[0] = 0x00;        // report ID (o descritor nao usa IDs)
        buf[1] = 0x12; buf[2] = 0x01; buf[3] = 0x00; buf[4] = 0x80;
        buf[5] = (byte)percent;
        lock (_lock) _ctrl.Write(buf, 0, buf.Length);
        LastBrightness = percent;
    }

    public static int PacketsFor(int jpegLength) => (jpegLength + PacketPayload - 1) / PacketPayload;

    /// <summary>
    /// Envia um quadro JPEG (320x320, baseline) e espera o ack "08 81". Retorna true se o ack chegou.
    /// Lanca ArgumentException se o quadro exigir mais pacotes que <paramref name="maxPackets"/>.
    /// </summary>
    public bool SendFrame(ReadOnlySpan<byte> jpeg, int maxPackets = ObservedMaxPackets)
    {
        int packets = PacketsFor(jpeg.Length);
        if (packets == 0) return false;
        if (packets > maxPackets || packets > 255)
            throw new ArgumentException($"Quadro de {jpeg.Length} bytes precisa de {packets} pacotes (limite {maxPackets}).");

        var buf = new byte[DataReportLength];
        lock (_lock)
        {
            for (int i = 0; i < packets; i++)
            {
                Array.Clear(buf);
                buf[0] = 0x00;                       // report ID
                buf[1] = 0x08;
                buf[2] = (byte)(i == 0 ? packets : i);
                buf[3] = 0x00;
                buf[4] = (byte)(i == 0 ? 0x80 : 0x00);
                int off = i * PacketPayload;
                int n = Math.Min(PacketPayload, jpeg.Length - off);
                jpeg.Slice(off, n).CopyTo(buf.AsSpan(5, n));
                _data.Write(buf, 0, buf.Length);
            }
            FramesSent++;

            var ack = new byte[AckReportLength];
            try
            {
                int read = _data.Read(ack, 0, ack.Length);
                bool ok = read >= 3 && ack[1] == 0x08 && ack[2] == 0x81;
                if (ok) AcksReceived++;
                return ok;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }
    }

    public void Dispose()
    {
        try { _ctrl.Dispose(); } catch { }
        try { _data.Dispose(); } catch { }
    }
}
