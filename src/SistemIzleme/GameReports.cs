using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SistemIzleme;

public sealed record GameReport(string Game, DateTime Start, DateTime End, float? CpuMax, float? GpuMax, float? CpuAvg, float? GpuAvg, float? PowerAvg, float? PowerMax, double EnergyWh, float?[]? CpuTrace = null, float?[]? GpuTrace = null)
{
	/// <summary>Seconds per point of <see cref="CpuTrace"/>/<see cref="GpuTrace"/> (peak of each interval).</summary>
	public const int TraceStep = 30;

	public TimeSpan Duration => End - Start;
}

/// <summary>
/// Detects a running game by process name (only reads the process list, never touches the game)
/// and summarizes temperatures and power for the session.
/// </summary>
public sealed class GameWatcher
{
	public static readonly TimeSpan MinimumSession = TimeSpan.FromMinutes(2);

	private static readonly string ReportsFile = Path.Combine(Settings.Folder, "raporlar.json");

	private const int Keep = 50;

	private string? _game;

	private DateTime _start;

	private int _tick;

	private float? _cpuMax, _gpuMax, _powerMax;

	private double _cpuSum, _gpuSum, _powerSum, _energyWh;

	private int _cpuN, _gpuN, _powerN;

	private readonly List<float?> _cpuTrace = new List<float?>(), _gpuTrace = new List<float?>();

	private float? _cpuPeak, _gpuPeak;

	private int _stepN;

	public string? CurrentGame => _game;

	/// <summary>Call once per second. Returns a finished report when the game just closed (and lasted long enough).</summary>
	public GameReport? Tick(Summary s, IReadOnlyList<string> games)
	{
		if (_game != null)
		{
			Accumulate(s);
		}
		if (++_tick % 5 != 1)
		{
			return null; // process list every 5 s is plenty
		}
		string? running = FindRunning(games);
		if (running == _game)
		{
			return null;
		}
		GameReport? finished = _game != null ? Finish() : null;
		if (running != null)
		{
			Begin(running);
		}
		return finished;
	}

	private static string? FindRunning(IReadOnlyList<string> games)
	{
		Process[] all = Process.GetProcesses();
		try
		{
			HashSet<string> names = new HashSet<string>(all.Select(p => p.ProcessName), StringComparer.OrdinalIgnoreCase);
			return games.FirstOrDefault(names.Contains);
		}
		finally
		{
			foreach (Process p in all)
			{
				p.Dispose();
			}
		}
	}

	private void Begin(string game)
	{
		_game = game;
		_start = DateTime.Now;
		_cpuMax = _gpuMax = _powerMax = null;
		_cpuSum = _gpuSum = _powerSum = _energyWh = 0;
		_cpuN = _gpuN = _powerN = 0;
		_cpuTrace.Clear();
		_gpuTrace.Clear();
		_cpuPeak = _gpuPeak = null;
		_stepN = 0;
	}

	private void FlushStep()
	{
		_cpuTrace.Add(_cpuPeak);
		_gpuTrace.Add(_gpuPeak);
		_cpuPeak = _gpuPeak = null;
		_stepN = 0;
	}

	private void Accumulate(Summary s)
	{
		_cpuPeak = s.CpuTemp > (_cpuPeak ?? float.MinValue) ? s.CpuTemp : _cpuPeak;
		_gpuPeak = s.GpuTemp > (_gpuPeak ?? float.MinValue) ? s.GpuTemp : _gpuPeak;
		if (++_stepN == GameReport.TraceStep)
		{
			FlushStep();
		}
		if (s.CpuTemp is float c)
		{
			_cpuMax = Math.Max(_cpuMax ?? c, c);
			_cpuSum += c;
			_cpuN++;
		}
		if (s.GpuTemp is float g)
		{
			_gpuMax = Math.Max(_gpuMax ?? g, g);
			_gpuSum += g;
			_gpuN++;
		}
		if (s.TotalPower is float w)
		{
			_powerMax = Math.Max(_powerMax ?? w, w);
			_powerSum += w;
			_powerN++;
			_energyWh += w / 3600.0; // one sample per second
		}
	}

	private GameReport? Finish()
	{
		if (_stepN > 0)
		{
			FlushStep(); // the last, partial interval
		}
		GameReport report = new GameReport(_game!, _start, DateTime.Now, _cpuMax, _gpuMax, Avg(_cpuSum, _cpuN), Avg(_gpuSum, _gpuN), Avg(_powerSum, _powerN), _powerMax, _energyWh, _cpuTrace.ToArray(), _gpuTrace.ToArray());
		_game = null;
		return report.Duration >= MinimumSession ? report : null;
	}

	/// <summary>Ends a running session (app exiting); saved only if long enough.</summary>
	public GameReport? Stop() => _game != null ? Finish() : null;

	private static float? Avg(double sum, int n) => n == 0 ? null : (float)(sum / n);

	public static List<GameReport> Load()
	{
		try
		{
			return JsonSerializer.Deserialize<List<GameReport>>(File.ReadAllText(ReportsFile)) ?? new List<GameReport>();
		}
		catch
		{
			return new List<GameReport>();
		}
	}

	public static void Save(GameReport report)
	{
		try
		{
			List<GameReport> all = Load();
			all.Insert(0, report);
			Directory.CreateDirectory(Settings.Folder);
			string tmp = ReportsFile + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(all.Take(Keep).ToList(), new JsonSerializerOptions { WriteIndented = true }));
			File.Move(tmp, ReportsFile, overwrite: true);
		}
		catch
		{
		}
	}

	public static string DisplayName(string process) => process.ToLowerInvariant() switch
	{
		"cs2" => "Counter-Strike 2",
		"csgo" => "CS:GO",
		"valorant-win64-shipping" => "VALORANT",
		"r5apex" or "r5apex_dx12" => "Apex Legends",
		"fortniteclient-win64-shipping" => "Fortnite",
		"league of legends" => "League of Legends",
		"dota2" => "Dota 2",
		"overwatch" => "Overwatch 2",
		"rocketleague" => "Rocket League",
		"gta5" or "gta5_enhanced" => "GTA V",
		"eldenring" => "Elden Ring",
		"cod" => "Call of Duty",
		"bf2042" => "Battlefield 2042",
		"rainbowsix" => "Rainbow Six Siege",
		"pubg-win64-shipping" or "tslgame" => "PUBG",
		"minecraft.windows" or "javaw" => "Minecraft",
		"cyberpunk2077" => "Cyberpunk 2077",
		"deadlock" => "Deadlock",
		"marvel-win64-shipping" => "Marvel Rivals",
		_ => process
	};

	/// <summary>Average temperatures against up to 10 earlier sessions of the same game; null with fewer than 3.</summary>
	public static string? Compare(GameReport r, IReadOnlyList<GameReport> all)
	{
		List<GameReport> earlier = all.Where(x => x.Game.Equals(r.Game, StringComparison.OrdinalIgnoreCase) && x.Start < r.Start).OrderByDescending(x => x.Start).Take(10).ToList();
		if (earlier.Count < 3)
		{
			return null;
		}
		string? Part(string label, float? now, Func<GameReport, float?> pick)
		{
			List<float> past = earlier.Select(pick).OfType<float>().ToList();
			if (now is not float n || past.Count < 3)
			{
				return null;
			}
			int diff = (int)MathF.Round(n - past.Average());
			string sign = diff > 0 ? "+" + diff : diff < 0 ? "−" + -diff : "±0";
			return label + " ort. " + MathF.Round(n).ToString(MainForm.Tr) + " °C (son " + earlier.Count + " maça göre " + sign + " °C)";
		}
		string[] parts = new[] { Part("GPU", r.GpuAvg, x => x.GpuAvg), Part("CPU", r.CpuAvg, x => x.CpuAvg) }.OfType<string>().ToArray();
		return parts.Length > 0 ? string.Join(" · ", parts) : null;
	}

	public static string Describe(GameReport r)
	{
		string F(float? v, string u) => v.HasValue ? MathF.Round(v.Value).ToString(MainForm.Tr) + " " + u : "—";
		return DisplayName(r.Game) + " · " + (int)r.Duration.TotalMinutes + " dk\n" +
			"CPU maks " + F(r.CpuMax, "°C") + " · GPU maks " + F(r.GpuMax, "°C") + "\n" +
			"Ort. " + F(r.PowerAvg, "W") + " · " + (r.EnergyWh / 1000).ToString("0.00", MainForm.Tr) + " kWh";
	}
}
