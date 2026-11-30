using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

/// <summary>Alarms beyond the CPU/GPU core thresholds; a threshold of 0 turns that check off.</summary>
public static class Alarms
{
	public static List<string> Extra(IReadOnlyList<SensorReading> readings, string? gpuName, Settings st)
	{
		List<SensorReading> temps = readings.Where(r => r.SensorType == SensorType.Temperature && r.Value.HasValue && !HardwareService.IsThreshold(r)).ToList();
		List<string> hot = new List<string>();
		void Check(string label, SensorReading? r, int limit)
		{
			if (r != null && limit > 0 && r.Value >= limit)
			{
				hot.Add(label + " " + r.Value!.Value.ToString("0") + " °C");
			}
		}
		List<SensorReading> gpu = temps.Where(r => r.HardwareName == gpuName).ToList();
		Check("GPU sıcak nokta", gpu.FirstOrDefault(r => r.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)), st.GpuHotspotAlarm);
		Check("GPU bellek", gpu.FirstOrDefault(r => r.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase)), st.GpuMemoryAlarm);
		Check("VRM", temps.FirstOrDefault(r => r.HardwareType == HardwareType.Motherboard && r.Name.Contains("VRM", StringComparison.OrdinalIgnoreCase)), st.VrmAlarm);
		foreach (IGrouping<string, SensorReading> drive in temps.Where(r => r.HardwareType == HardwareType.Storage).GroupBy(r => r.HardwareName))
		{
			Check("SSD " + drive.Key.Split(' ')[0], drive.FirstOrDefault(r => r.Name.StartsWith("Composite", StringComparison.OrdinalIgnoreCase)) ?? drive.First(), st.SsdAlarm);
		}
		return hot;
	}

	/// <summary>Main window banner text for the level from ApplyTrayAndAlarm (-1 loading, 0 ok, 1 warm, 2 alarm).</summary>
	public static string Banner(int level, IReadOnlyList<string> hot, float? cpu, float? gpu, bool cpuUnread)
	{
		if (level == 2 && hot.Count > 0)
		{
			return "⚠  Çok sıcak: " + hot[0] + (hot.Count > 1 ? "  (+" + (hot.Count - 1) + ")" : "");
		}
		if (level == 1)
		{
			if (cpuUnread)
			{
				return "CPU okunamıyor";
			}
			bool gpuHotter = gpu > (cpu ?? float.MinValue);
			return "Sıcak: " + (gpuHotter ? "GPU " : "CPU ") + (gpuHotter ? gpu : cpu)!.Value.ToString("0") + " °C";
		}
		return level < 0 ? "Yükleniyor" : "✓  Her şey yolunda";
	}
}
