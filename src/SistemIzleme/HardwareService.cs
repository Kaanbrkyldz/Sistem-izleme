using System.Security.Principal;
using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

/// <summary>Tek bir sensörün o anki okuması.</summary>
public sealed record SensorReading(
    string Key,
    string HardwareName,
    HardwareType HardwareType,
    bool IsSubHardware,
    SensorType SensorType,
    string Name,
    float? Value,
    float? Min,
    float? Max);

/// <summary>Üstteki özet kutuları için seçilmiş değerler.</summary>
public sealed record Summary(
    string? CpuName,
    float? CpuTemp,
    float? CpuPower,
    string? GpuName,
    float? GpuTemp,
    float? GpuPower,
    float? TotalPower,
    bool CpuHasNoTemperature);

public sealed record Snapshot(IReadOnlyList<SensorReading> Readings, Summary Summary);

/// <summary>
/// LibreHardwareMonitor üzerinden donanım sensörlerini okur.
/// Tüm çağrılar kilitlidir; arka plan iş parçacığından güvenle çağrılabilir.
/// </summary>
public sealed class HardwareService : IDisposable
{
    private readonly object _lock = new();
    private Computer? _computer;
    private bool _disposed;

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>Sensörleri günceller ve okur. Servis kapatıldıysa null döner.</summary>
    public Snapshot? Read()
    {
        lock (_lock)
        {
            if (_disposed) return null;

            if (_computer == null)
            {
                var computer = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMemoryEnabled = true,
                    IsMotherboardEnabled = true,
                    IsControllerEnabled = true,
                    IsStorageEnabled = true,
                    IsPsuEnabled = true,
                    IsBatteryEnabled = true,
                    IsNetworkEnabled = false,
                };
                computer.Open();
                _computer = computer;
            }

            var readings = new List<SensorReading>();
            foreach (var hardware in _computer.Hardware)
            {
                UpdateSafe(hardware);
                Collect(hardware, hardware.Name, hardware.HardwareType, false, readings);
                foreach (var sub in hardware.SubHardware)
                {
                    UpdateSafe(sub);
                    Collect(sub, hardware.Name + " / " + sub.Name, hardware.HardwareType, true, readings);
                }
            }

            return new Snapshot(readings, BuildSummary(readings));
        }
    }

    private static void UpdateSafe(IHardware hardware)
    {
        try { hardware.Update(); }
        catch { /* Tek bir donanımın hatası tüm okumayı durdurmasın. */ }
    }

    private static void Collect(IHardware hardware, string displayName, HardwareType rootType, bool isSub, List<SensorReading> into)
    {
        foreach (var s in hardware.Sensors)
        {
            into.Add(new SensorReading(
                s.Identifier.ToString(),
                displayName,
                rootType,
                isSub,
                s.SensorType,
                s.Name,
                Clean(s.Value),
                Clean(s.Min),
                Clean(s.Max)));
        }
    }

    private static float? Clean(float? v) =>
        v is { } f && !float.IsNaN(f) && !float.IsInfinity(f) ? f : null;

    // ---------------- Özet seçimi ----------------

    private static bool IsGpu(HardwareType t) =>
        t is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel;

    private static bool IsDiscreteGpu(HardwareType t) =>
        t is HardwareType.GpuNvidia or HardwareType.GpuAmd;

    private static float? Pick(IEnumerable<SensorReading> sensors, params string[] preferredNames)
    {
        var list = sensors.Where(s => s.Value.HasValue).ToList();
        foreach (var name in preferredNames)
        {
            var hit = list.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
            if (hit != null) return hit.Value;
        }
        return null;
    }

    public static Summary BuildSummary(IReadOnlyList<SensorReading> readings)
    {
        // CPU: sadece ana CPU donanımının kendi sensörleri (alt donanımlar hariç)
        var cpuSensors = readings.Where(r => r.HardwareType == HardwareType.Cpu && !r.IsSubHardware).ToList();
        var cpuName = cpuSensors.Select(r => r.HardwareName).FirstOrDefault();

        var cpuTemps = cpuSensors.Where(r => r.SensorType == SensorType.Temperature).ToList();
        // Intel'in "Distance to TjMax" sensörleri sıcaklık değil, kalan pay; bunları dışla.
        var realCpuTemps = cpuTemps.Where(r => !r.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase)).ToList();
        float? cpuTemp =
            Pick(realCpuTemps, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Package", "Core Max", "Core Average")
            ?? realCpuTemps.Where(r => r.Value.HasValue).Select(r => r.Value).Max();

        var cpuPowers = cpuSensors.Where(r => r.SensorType == SensorType.Power).ToList();
        float? cpuPower =
            Pick(cpuPowers, "CPU Package", "Package")
            ?? cpuPowers.FirstOrDefault(r => r.Value.HasValue && r.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))?.Value;

        bool cpuHasNoTemperature = cpuName != null && cpuTemp == null;

        // GPU: tercihen harici ekran kartı
        var gpuGroups = readings
            .Where(r => IsGpu(r.HardwareType) && !r.IsSubHardware)
            .GroupBy(r => r.HardwareName)
            .Select(g => new
            {
                Name = g.Key,
                Discrete = IsDiscreteGpu(g.First().HardwareType),
                Temp = Pick(g.Where(r => r.SensorType == SensorType.Temperature), "GPU Core", "GPU Edge", "GPU Package")
                       ?? g.Where(r => r.SensorType == SensorType.Temperature && r.Value.HasValue).Select(r => r.Value).FirstOrDefault(),
                Power = Pick(g.Where(r => r.SensorType == SensorType.Power), "GPU Package", "GPU PPT", "GPU Power", "GPU Core")
                        ?? g.Where(r => r.SensorType == SensorType.Power && r.Value.HasValue).Select(r => r.Value).Max(),
            })
            .ToList();

        var mainGpu = gpuGroups.Where(g => g.Discrete).OrderByDescending(g => g.Power ?? -1).FirstOrDefault()
                      ?? gpuGroups.FirstOrDefault();

        // Toplam: CPU paketi + harici GPU'lar. (Dahili GPU'nun gücü zaten CPU paketine dahildir.)
        float? total = null;
        if (cpuPower.HasValue) total = cpuPower.Value;
        foreach (var g in gpuGroups.Where(g => g.Discrete && g.Power.HasValue))
            total = (total ?? 0) + g.Power!.Value;

        return new Summary(cpuName, cpuTemp, cpuPower, mainGpu?.Name, mainGpu?.Temp, mainGpu?.Power, total, cpuHasNoTemperature);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            try { _computer?.Close(); } catch { }
            _computer = null;
        }
    }
}
