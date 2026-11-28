namespace SistemIzleme;

public sealed record Summary(string? CpuName, float? CpuTemp, float? CpuPower, string? GpuName, float? GpuTemp, float? GpuPower, float? TotalPower, bool CpuHasNoTemperature);
