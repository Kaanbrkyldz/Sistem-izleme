using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

public sealed record SensorReading(string Key, string HardwareName, HardwareType HardwareType, bool IsSubHardware, SensorType SensorType, string Name, float? Value, float? Min, float? Max);
