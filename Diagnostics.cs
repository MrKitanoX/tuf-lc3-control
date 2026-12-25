using System.Drawing;
using System.Text;
using HidSharp;
using TufLc3Control.Devices;
using TufLc3Control.Imaging;
using TufLc3Control.Sensors;

namespace TufLc3Control;

/// <summary>
/// Modo de linha de comando para testes sem interface:
///   TufLc3Control --diag [--out log.txt] [--fans MODO R G B [save]] [--lcd-brightness N]
///                        [--lcd-image caminho [segundos]] [--make-icon app.ico]
///   TufLc3Control --diag --cpu-temp [--out log.txt]   (so a temperatura, sem abrir os dispositivos USB)
/// Escreve o resultado no arquivo indicado (padrao: diag.txt ao lado do exe).
/// </summary>
public static class Diagnostics
{
    public static int Run(string[] args)
    {
        var sb = new StringBuilder();
        string outPath = Path.Combine(AppContext.BaseDirectory, "diag.txt");
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];

        void Log(string s) { sb.AppendLine(s); }
        Log($"TufLc3Control diag {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--make-icon" && i + 1 < args.Length)
                {
                    IconFactory.SaveIco(args[++i]);
                    Log("icone gravado");
                }
            }

            if (args.Contains("--cpu-temp"))
            {
                Log("--- temperatura da CPU");
                Log($"  administrador={Elevation.IsAdministrator} pawnio={CpuTemperature.IsDriverInstalled()}");
                using var temp = new CpuTemperature();
                for (int i = 0; i < 5; i++)
                {
                    if (i > 0) Thread.Sleep(1100); // a leitura tem cache de 1 s
                    Log($"  {temp.Read()?.ToString("0.0") ?? "--"} °C ({temp.Status})");
                }
                File.WriteAllText(outPath, sb.ToString());
                return 0;
            }

            Log("--- dispositivos HID ASUS");
            foreach (var d in DeviceList.Local.GetHidDevices(0x0B05))
            {
                string name = ""; try { name = d.GetProductName(); } catch { }
                int o = -1, inp = -1; try { o = d.GetMaxOutputReportLength(); inp = d.GetMaxInputReportLength(); } catch { }
                Log($"  PID 0x{d.ProductID:X4} out={o} in={inp} {name} {d.DevicePath}");
            }

            Log("--- Aura");
            using var aura = AuraMainboard.Open();
            if (aura == null) Log("  nao encontrado");
            else
            {
                Log($"  firmware={aura.Firmware} argbHeaders={aura.ArgbHeaders} mbLeds={aura.MainboardLeds} rgbHeaders={aura.RgbHeaders} fromZero={aura.ArgbEffectChannelsFromZero}");
                Log("  config=" + BitConverter.ToString(aura.ConfigTable));
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--fans" && i + 4 < args.Length)
                    {
                        var mode = Enum.Parse<AuraMode>(args[i + 1], true);
                        var c = Color.FromArgb(int.Parse(args[i + 2]), int.Parse(args[i + 3]), int.Parse(args[i + 4]));
                        bool save = i + 5 < args.Length && args[i + 5] == "save";
                        aura.SetEffect(Enumerable.Range(0, aura.ArgbHeaders), mode, c);
                        if (save) aura.Commit();
                        Log($"  efeito {mode} cor {c.R},{c.G},{c.B} enviado para {aura.ArgbHeaders} headers, save={save}");
                        i += 4;
                    }
                }
            }

            Log("--- LCD");
            using var lcd = Lc3Lcd.Open();
            if (lcd == null) Log("  nao encontrado");
            else
            {
                Log($"  serial={lcd.Serial}");
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--lcd-brightness" && i + 1 < args.Length)
                    {
                        int b = int.Parse(args[++i]);
                        lcd.SetBrightness(b);
                        Log($"  brilho {b}% enviado");
                    }
                    else if (args[i] == "--lcd-image" && i + 1 < args.Length)
                    {
                        string path = args[++i];
                        double seconds = 0;
                        if (i + 1 < args.Length && double.TryParse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture, out seconds)) i++;
                        using var content = LcdContent.Load(path, LcdFit.Fill, Color.Black);
                        var jpeg = FrameEncoder.EncodeToFit(content.Frames[0], 85, Lc3Lcd.ObservedMaxPackets, out int q);
                        Log($"  imagem {path}: {content.Frames.Count} quadro(s), jpeg {jpeg.Length} bytes q={q} pacotes={Lc3Lcd.PacketsFor(jpeg.Length)}");
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        bool ack = lcd.SendFrame(jpeg);
                        Log($"  quadro enviado em {sw.ElapsedMilliseconds} ms, ack={ack}");
                        if (seconds > 0)
                        {
                            int sent = 0, acks = 0, idx = 0;
                            var end = DateTime.UtcNow.AddSeconds(seconds);
                            while (DateTime.UtcNow < end)
                            {
                                var f = content.Frames[idx % content.Frames.Count];
                                var j = FrameEncoder.EncodeToFit(f, 85, Lc3Lcd.ObservedMaxPackets, out _);
                                if (lcd.SendFrame(j)) acks++;
                                sent++;
                                idx++;
                                Thread.Sleep(content.IsAnimated ? content.DelaysMs[idx % content.Frames.Count] : 250);
                            }
                            Log($"  stream {seconds}s: {sent} quadros, {acks} acks");
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log("ERRO: " + ex);
        }

        File.WriteAllText(outPath, sb.ToString());
        return 0;
    }
}
