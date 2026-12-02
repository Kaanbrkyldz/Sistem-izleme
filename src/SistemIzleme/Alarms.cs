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

	/// <summary>Main window banner: red when a threshold is crossed, amber for any other worry, green otherwise.</summary>
	public static (string Text, int Level) Banner(IReadOnlyList<string> hot, IReadOnlyList<string> warn, bool loading)
	{
		static string More(IReadOnlyList<string> l) => l.Count > 1 ? "  (+" + (l.Count - 1) + ")" : "";
		if (loading)
		{
			return ("Yükleniyor", -1);
		}
		if (hot.Count > 0)
		{
			return ("⚠  Çok sıcak: " + hot[0] + More(hot), 2);
		}
		return warn.Count > 0 ? (warn[0] + More(warn), 1) : ("✓  Her şey yolunda", 0);
	}

	/// <summary>Video memory of the main GPU in MB, or null when the card does not report it.</summary>
	public static (float UsedMb, float TotalMb)? Vram(IReadOnlyList<SensorReading> readings, string? gpuName)
	{
		float? Get(string name) => readings.FirstOrDefault(r => r.HardwareName == gpuName && r.SensorType == SensorType.SmallData && r.Name == name)?.Value;
		return Get("GPU Memory Used") is float used && Get("GPU Memory Total") is float total && total > 0 ? (used, total) : null;
	}

	public static string VramText((float UsedMb, float TotalMb) v) => (v.UsedMb / 1024f).ToString("0.0", MainForm.Tr) + " / " + MathF.Round(v.TotalMb / 1024f).ToString(MainForm.Tr) + " GB";
}
