using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace TufLc3Control.Sensors;

/// <summary>
/// Temperatura da CPU via LibreHardwareMonitorLib. Carregado so quando o overlay e ativado.
/// Desde a 0.9.5 a biblioteca le os registradores pelo driver PawnIO (antes: WinRing0, hoje marcado como
/// vulneravel pelo Defender). Precisa do PawnIO instalado e do app como administrador; sem um dos dois o
/// sensor existe mas devolve 0.
/// </summary>
public sealed class CpuTemperature : IDisposable
{
    public const string DriverUrl = "https://pawnio.eu/";

    Computer? _computer;
    IHardware? _cpu;
    ISensor? _sensor;
    bool _initTried;
    DateTime _lastRead = DateTime.MinValue;
    float? _value;

    public string Status { get; private set; } = "não inicializado";

    /// <summary>O driver PawnIO esta instalado? Le o registro a cada chamada, para perceber uma instalacao recente.</summary>
    public static bool IsDriverInstalled()
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
        try
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var key = root.OpenSubKey(path);
                if (key != null) return true;
            }
        }
        catch { }
        return false;
    }

    /// <summary>O que falta para ler a temperatura, ou null se os requisitos estao atendidos.</summary>
    public static string? MissingRequirement() =>
        !IsDriverInstalled() ? "falta o driver PawnIO"
        : !Elevation.IsAdministrator ? "o app precisa rodar como administrador"
        : null;

    void Init()
    {
        _initTried = true;
        try
        {
            _computer = new Computer { IsCpuEnabled = true };
            _computer.Open();
            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType != HardwareType.Cpu) continue;
                hw.Update();
                var temps = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature).ToList();
                if (temps.Count == 0) continue;
                _cpu = hw;
                _sensor = temps.FirstOrDefault(s => s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase))
                       ?? temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                       ?? temps.FirstOrDefault(s => s.Name.Contains("Average", StringComparison.OrdinalIgnoreCase))
                       ?? temps[0];
                break;
            }
            if (_sensor == null) Status = "nenhum sensor de temperatura da CPU encontrado";
        }
        catch (Exception ex)
        {
            Status = "erro ao iniciar sensores: " + ex.Message;
        }
    }

    /// <summary>Le a temperatura (cache de 1 s). Null se indisponivel.</summary>
    public float? Read()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastRead).TotalMilliseconds < 1000) return _value;
        _lastRead = now;
        if (!_initTried)
        {
            // so abre os sensores com os requisitos atendidos: instalar o PawnIO com o app aberto passa a funcionar
            if (MissingRequirement() is { } missing) { Status = missing; return _value = null; }
            Init();
        }
        if (_cpu == null || _sensor == null) return _value = null;
        try
        {
            _cpu.Update();
            var v = _sensor.Value;
            _value = v is > 0 and < 150 ? v : null;
            Status = _value != null
                ? $"{_cpu.Name} / {_sensor.Name}"
                : $"sensor {_sensor.Name} sem leitura (o driver PawnIO não respondeu)";
        }
        catch (Exception ex)
        {
            _value = null;
            Status = "erro ao ler o sensor: " + ex.Message;
        }
        return _value;
    }

    public void Dispose()
    {
        try { _computer?.Close(); } catch { }
        _computer = null;
    }
}
