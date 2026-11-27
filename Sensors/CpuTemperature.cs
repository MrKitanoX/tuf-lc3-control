using System.Security.Principal;
using LibreHardwareMonitor.Hardware;

namespace TufLc3Control.Sensors;

/// <summary>
/// Temperatura da CPU via LibreHardwareMonitorLib. Carregado so quando o overlay e ativado.
/// Sem privilegios de administrador o driver ring0 nao sobe e a CPU (AMD/Intel) nao expoe o sensor.
/// </summary>
public sealed class CpuTemperature : IDisposable
{
    Computer? _computer;
    IHardware? _cpu;
    ISensor? _sensor;
    bool _initTried;
    DateTime _lastRead = DateTime.MinValue;
    float? _value;

    public string Status { get; private set; } = "não inicializado";
    public string SensorName => _sensor?.Name ?? "";

    public static bool IsAdministrator()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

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
            Status = _sensor != null
                ? $"sensor: {_cpu!.Name} / {_sensor.Name}"
                : IsAdministrator()
                    ? "nenhum sensor de temperatura da CPU encontrado"
                    : "sem sensor: execute o app como administrador para ler a temperatura";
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
        if (!_initTried) Init();
        if (_cpu == null || _sensor == null) return _value = null;
        try
        {
            _cpu.Update();
            var v = _sensor.Value;
            // Sem o driver ring0 (processo sem administrador) o sensor existe mas devolve 0.
            _value = v.HasValue && v.Value > 0 && v.Value < 150 ? v : null;
            if (_value == null && !IsAdministrator())
                Status = $"sensor {_sensor.Name} sem leitura: execute o app como administrador";
        }
        catch { _value = null; }
        return _value;
    }

    public void Dispose()
    {
        try { _computer?.Close(); } catch { }
        _computer = null;
    }
}
