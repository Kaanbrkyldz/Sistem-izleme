using System;
using System.Collections.Generic;
using System.Linq;

namespace SistemIzleme;

/// <summary>
/// Compares the last 7 days with days 14-30 ago at the same power draw (10 W bins),
/// so a heavier gaming week does not look like dust. A rise of a few °C at equal load
/// usually means dust, dried thermal paste or a slower fan (or a warmer room).
/// </summary>
public static class ThermalTrend
{
	public const float WarnRise = 5f;

	private const int BinWatts = 10, MinPerBin = 30, MinTotal = 120;

	/// <summary>Average °C rise at equal power; null when there is not enough comparable data yet.</summary>
	public static float? Rise(IEnumerable<HistoryLog.Row> rows, DateTime now, Func<HistoryLog.Row, float?> temp, Func<HistoryLog.Row, float?> power)
	{
		Dictionary<int, (double Sum, int N)> Bins(IEnumerable<HistoryLog.Row> part) => part
			.Where(r => temp(r).HasValue && power(r) >= 5f) // idle minutes mostly reflect the room, not the cooler
			.GroupBy(r => (int)(power(r)!.Value / BinWatts))
			.ToDictionary(g => g.Key, g => (g.Sum(r => (double)temp(r)!.Value), g.Count()));

		List<HistoryLog.Row> list = rows.ToList();
		var recent = Bins(list.Where(r => r.Time >= now.AddDays(-7)));
		var baseline = Bins(list.Where(r => r.Time < now.AddDays(-14) && r.Time >= now.AddDays(-30)));
		double diff = 0;
		int weight = 0;
		foreach ((int bin, (double sum, int n)) in recent)
		{
			if (n >= MinPerBin && baseline.TryGetValue(bin, out var b) && b.N >= MinPerBin)
			{
				int w = Math.Min(n, b.N);
				diff += (sum / n - b.Sum / b.N) * w;
				weight += w;
			}
		}
		return weight >= MinTotal ? (float)(diff / weight) : null;
	}

	/// <summary>Turkish warning text, or null when temperatures are stable.</summary>
	public static string? Warning(IEnumerable<HistoryLog.Row> rows, DateTime now)
	{
		List<HistoryLog.Row> list = rows.ToList();
		List<string> parts = new List<string>();
		if (Rise(list, now, r => r.CpuTemp, r => r.CpuPower) is float cpu && cpu >= WarnRise)
		{
			parts.Add("CPU +" + cpu.ToString("0") + " °C");
		}
		if (Rise(list, now, r => r.GpuTemp, r => r.GpuPower) is float gpu && gpu >= WarnRise)
		{
			parts.Add("GPU +" + gpu.ToString("0") + " °C");
		}
		return parts.Count == 0 ? null
			: "Isınma eğilimi: aynı güçte 2-4 hafta öncesine göre " + string.Join(", ", parts) + ". Toz, fan ve termal macunu kontrol etmenin zamanı olabilir (oda sıcaklığı da etkiler).";
	}
}
