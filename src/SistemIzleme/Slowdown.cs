using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace SistemIzleme;

/// <summary>
/// Guesses thermal throttling: LHM has no "performance limit" sensor, so a hot GPU under full load whose clock
/// fell well below its own recent full-load peak is the signal.
/// </summary>
public sealed class GpuThrottle
{
	public const float MinLoad = 90f, MinTemp = 83f, ClockDrop = 0.9f; // 83 °C = NVIDIA's default temperature target

	private static readonly TimeSpan Window = TimeSpan.FromMinutes(2);

	private readonly Queue<(DateTime At, float Clock)> _clocks = new Queue<(DateTime, float)>();

	public bool Push(DateTime now, float? load, float? temp, float? clockMhz)
	{
		while (_clocks.Count > 0 && now - _clocks.Peek().At > Window)
		{
			_clocks.Dequeue();
		}
		if (load < MinLoad || load == null || clockMhz is not float clock)
		{
			return false; // clocks also drop in menus and loading screens: only full-load samples count
		}
		float peak = _clocks.Count > 0 ? _clocks.Max(c => c.Clock) : clock;
		_clocks.Enqueue((now, clock));
		return temp >= MinTemp && clock < peak * ClockDrop;
	}
}

/// <summary>Finds the background program eating the CPU while a game runs (read-only: the process list and CPU times).</summary>
public sealed class BackgroundCpu
{
	public const double MinPercent = 10;

	private Dictionary<int, (string Name, TimeSpan Cpu)>? _before;

	private DateTime _beforeAt;

	private Dictionary<string, double>? _last;

	/// <summary>CPU use per program name between two snapshots, in percent of all cores (like Task Manager).</summary>
	public static Dictionary<string, double> Pick(IReadOnlyDictionary<int, (string Name, TimeSpan Cpu)> before, IReadOnlyDictionary<int, (string Name, TimeSpan Cpu)> after, double seconds, int cores, ISet<string> exclude)
	{
		Dictionary<string, double> use = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
		foreach ((int pid, (string name, TimeSpan cpu)) in after)
		{
			// a PID missing from the first snapshot (new, or reused by another program) has no usable difference
			if (exclude.Contains(name) || !before.TryGetValue(pid, out var old) || old.Name != name)
			{
				continue;
			}
			double pct = (cpu - old.Cpu).TotalSeconds / seconds / cores * 100;
			if (pct > 0)
			{
				use[name] = use.GetValueOrDefault(name) + pct;
			}
		}
		return use;
	}

	/// <summary>Call every ~5 s while a game runs; the top program when its average over the last two intervals is at least <see cref="MinPercent"/>.</summary>
	public Task<(string Name, double Percent)?> SampleAsync(string game) => Task.Run(() => Sample(game, DateTime.UtcNow));

	public void Reset()
	{
		_before = null;
		_last = null;
	}

	private (string Name, double Percent)? Sample(string game, DateTime now)
	{
		Dictionary<int, (string Name, TimeSpan Cpu)> snapshot = Snapshot();
		Dictionary<int, (string Name, TimeSpan Cpu)>? before = _before;
		DateTime at = _beforeAt;
		(_before, _beforeAt) = (snapshot, now);
		if (before == null)
		{
			return null;
		}
		using Process self = Process.GetCurrentProcess();
		HashSet<string> exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { game, self.ProcessName, "Idle" };
		Dictionary<string, double> current = Pick(before, snapshot, (now - at).TotalSeconds, Environment.ProcessorCount, exclude);
		Dictionary<string, double>? previous = _last;
		_last = current;
		if (previous == null)
		{
			return null;
		}
		(string Name, double Percent) top = current.Keys.Union(previous.Keys, StringComparer.OrdinalIgnoreCase)
			.Select(n => (n, (current.GetValueOrDefault(n) + previous.GetValueOrDefault(n)) / 2))
			.OrderByDescending(x => x.Item2)
			.FirstOrDefault();
		return top.Percent >= MinPercent ? top : null;
	}

	private static Dictionary<int, (string Name, TimeSpan Cpu)> Snapshot()
	{
		Dictionary<int, (string, TimeSpan)> all = new Dictionary<int, (string, TimeSpan)>();
		foreach (Process p in Process.GetProcesses())
		{
			try
			{
				all[p.Id] = (p.ProcessName, p.TotalProcessorTime);
			}
			catch
			{
				// protected or already exited processes cannot be read: skip them
			}
			finally
			{
				p.Dispose();
			}
		}
		return all;
	}
}
