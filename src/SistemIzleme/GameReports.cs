using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SistemIzleme;

public sealed record GameReport(string Game, DateTime Start, DateTime End, float? CpuMax, float? GpuMax, float? CpuAvg, float? GpuAvg, float? PowerAvg, float? PowerMax, double EnergyWh)
{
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
	}

	private void Accumulate(Summary s)
	{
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
		GameReport report = new GameReport(_game!, _start, DateTime.Now, _cpuMax, _gpuMax, Avg(_cpuSum, _cpuN), Avg(_gpuSum, _gpuN), Avg(_powerSum, _powerN), _powerMax, _energyWh);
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

	public static string Describe(GameReport r)
	{
		string F(float? v, string u) => v.HasValue ? MathF.Round(v.Value).ToString(MainForm.Tr) + " " + u : "—";
		return DisplayName(r.Game) + " · " + (int)r.Duration.TotalMinutes + " dk\n" +
			"CPU maks " + F(r.CpuMax, "°C") + " · GPU maks " + F(r.GpuMax, "°C") + "\n" +
			"Ort. " + F(r.PowerAvg, "W") + " · " + (r.EnergyWh / 1000).ToString("0.00", MainForm.Tr) + " kWh";
	}
}
