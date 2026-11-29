using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace SistemIzleme;

/// <summary>
/// One CSV row per minute in %AppData%\SistemIzleme\gecmis\yyyy-MM-dd.csv (Turkish Excel format: ';' and decimal comma).
/// Temperatures are the minute's peak, power and RAM its average. Files older than 30 days are removed.
/// </summary>
public sealed class HistoryLog
{
	public static readonly string Folder = Path.Combine(Settings.Folder, "gecmis");

	private const string Header = "zaman;cpu_c;gpu_c;cpu_w;gpu_w;toplam_w;ram_yuzde";

	private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

	private DateTime _minute = Truncate(DateTime.Now);

	private float? _cpuT, _gpuT;

	private float _cpuW, _gpuW, _totW, _ram;

	private int _nCpuW, _nGpuW, _nTotW, _nRam;

	public readonly record struct Row(DateTime Time, float? CpuTemp, float? GpuTemp, float? CpuPower, float? GpuPower, float? TotalPower, float? Ram);

	private static DateTime Truncate(DateTime t) => new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

	/// <summary>Called every second; writes the previous minute when a new one starts.</summary>
	public void Add(Summary s, float? ramPercent)
	{
		DateTime now = Truncate(DateTime.Now);
		if (now != _minute)
		{
			Flush();
			_minute = now;
		}
		_cpuT = Max(_cpuT, s.CpuTemp);
		_gpuT = Max(_gpuT, s.GpuTemp);
		Sum(ref _cpuW, ref _nCpuW, s.CpuPower);
		Sum(ref _gpuW, ref _nGpuW, s.GpuPower);
		Sum(ref _totW, ref _nTotW, s.TotalPower);
		Sum(ref _ram, ref _nRam, ramPercent);
	}

	private static float? Max(float? a, float? b) => !a.HasValue ? b : !b.HasValue ? a : Math.Max(a.Value, b.Value);

	private static void Sum(ref float acc, ref int n, float? v)
	{
		if (v.HasValue)
		{
			acc += v.Value;
			n++;
		}
	}

	private static float? Avg(float acc, int n) => n == 0 ? null : acc / n;

	public void Flush()
	{
		if (_nTotW == 0 && !_cpuT.HasValue && !_gpuT.HasValue)
		{
			return; // nothing measured this minute
		}
		string F(float? v) => v.HasValue ? v.Value.ToString("0.0", Tr) : "";
		string line = string.Join(";", _minute.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), F(_cpuT), F(_gpuT), F(Avg(_cpuW, _nCpuW)), F(Avg(_gpuW, _nGpuW)), F(Avg(_totW, _nTotW)), F(Avg(_ram, _nRam)));
		try
		{
			Directory.CreateDirectory(Folder);
			string file = Path.Combine(Folder, _minute.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
			File.AppendAllText(file, (File.Exists(file) ? "" : Header + Environment.NewLine) + line + Environment.NewLine);
		}
		catch
		{
			// disk full / folder not writable: history is a nice-to-have, never crash the monitor
		}
		_cpuT = _gpuT = null;
		_cpuW = _gpuW = _totW = _ram = 0;
		_nCpuW = _nGpuW = _nTotW = _nRam = 0;
	}

	/// <summary>Rows of the last <paramref name="span"/> from today's and yesterday's files.</summary>
	public static List<Row> ReadRecent(TimeSpan span)
	{
		DateTime from = DateTime.Now - span;
		List<Row> rows = new List<Row>();
		foreach (DateTime day in new[] { from.Date, DateTime.Now.Date }.Distinct())
		{
			string file = Path.Combine(Folder, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
			if (!File.Exists(file))
			{
				continue;
			}
			try
			{
				foreach (string line in File.ReadLines(file).Skip(1))
				{
					string[] p = line.Split(';');
					if (p.Length < 7 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t) || t < from)
					{
						continue;
					}
					float? P(string s) => float.TryParse(s, NumberStyles.Float, Tr, out float v) ? v : null;
					rows.Add(new Row(t, P(p[1]), P(p[2]), P(p[3]), P(p[4]), P(p[5]), P(p[6])));
				}
			}
			catch
			{
			}
		}
		return rows;
	}

	/// <summary>Value per minute for the last 24 h, oldest first; null where nothing was recorded.</summary>
	public static List<float?> Minutes(List<Row> rows, Func<Row, float?> pick)
	{
		DateTime start = Truncate(DateTime.Now).AddMinutes(-1440);
		float?[] minutes = new float?[1440];
		foreach (Row r in rows)
		{
			int i = (int)(r.Time - start).TotalMinutes;
			if (i >= 0 && i < minutes.Length)
			{
				minutes[i] = pick(r);
			}
		}
		return minutes.ToList();
	}

	public static void DeleteOld(int days = 30)
	{
		try
		{
			foreach (string file in Directory.EnumerateFiles(Folder, "*.csv"))
			{
				if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d) && d < DateTime.Now.Date.AddDays(-days))
				{
					File.Delete(file);
				}
			}
		}
		catch
		{
		}
	}
}
