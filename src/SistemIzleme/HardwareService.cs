using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

public sealed class HardwareService : IDisposable
{
	private readonly object _lock = new object();

	private Computer? _computer;

	private bool _disposed;

	private int _reads;

	/// <summary>A game from the list is running: poll the GPU and motherboard every 2 s instead of every second.</summary>
	public volatile bool Gaming;

	public static bool IsAdministrator()
	{
		using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
		return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
	}

	public Snapshot? Read()
	{
		lock (_lock)
		{
			if (_disposed)
			{
				return null;
			}
			if (_computer == null)
			{
				Computer computer = new Computer
				{
					IsCpuEnabled = true,
					IsGpuEnabled = true,
					IsMemoryEnabled = true,
					IsMotherboardEnabled = true,
					IsControllerEnabled = true,
					IsStorageEnabled = true,
					IsPsuEnabled = true,
					IsBatteryEnabled = true,
					IsNetworkEnabled = false
				};
				computer.Open();
				_computer = computer;
			}
			List<SensorReading> list = new List<SensorReading>();
			bool slowTick = _reads % 5 == 0, evenTick = _reads % 2 == 0;
			_reads++;
			bool gaming = Gaming;
			foreach (IHardware item in _computer.Hardware)
			{
				bool update = item.HardwareType switch
				{
					// disks (SMART), RAM modules (SPD over SMBus) and the unused-for-tiles iGPU change slowly
					HardwareType.Storage or HardwareType.Memory => slowTick,
					HardwareType.GpuAmd or HardwareType.GpuIntel when !IsDiscreteGpu(item.HardwareType, item.Name) => slowTick,
					// in a game, ask the GPU driver (~50 ms of NVAPI/NVML calls) and the Super I/O chip half as often
					HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel or HardwareType.Motherboard when gaming => evenTick,
					_ => true
				};
				if (update)
				{
					UpdateSafe(item);
				}
				Collect(item, item.Name, item.HardwareType, isSub: false, list);
				foreach (IHardware hardware in item.SubHardware)
				{
					if (update)
					{
						UpdateSafe(hardware);
					}
					Collect(hardware, item.Name + " / " + hardware.Name, item.HardwareType, isSub: true, list);
				}
			}
			// Without the PawnIO driver LHM reports every CPU sensor as 0: show them as unread instead of a fake 0.
			bool cpuUnread = list.Any(r => r.HardwareType == HardwareType.Cpu) && !list.Any(r => r.HardwareType == HardwareType.Cpu && r.SensorType == SensorType.Temperature && r.Value > 0f);
			if (cpuUnread)
			{
				list = list.Select(r => r.HardwareType == HardwareType.Cpu && (r.SensorType == SensorType.Power || r.SensorType == SensorType.Temperature) ? r with { Value = null, Min = null, Max = null } : r).ToList();
			}
			return new Snapshot(list, BuildSummary(list));
		}
	}

	private static void UpdateSafe(IHardware hardware)
	{
		try
		{
			hardware.Update();
		}
		catch
		{
		}
	}

	// Own min/max: LHM seeds Min with the first (often 0) reading, e.g. SSDs showed Min 0,0 °C.
	private readonly Dictionary<string, (float Min, float Max)> _range = new Dictionary<string, (float, float)>();

	private void Collect(IHardware hardware, string displayName, HardwareType rootType, bool isSub, List<SensorReading> into)
	{
		ISensor[] sensors = hardware.Sensors;
		foreach (ISensor sensor in sensors)
		{
			string key = sensor.Identifier.ToString();
			float? value = Clean(sensor.Value);
			if (sensor.SensorType == SensorType.Temperature && value <= 0f)
			{
				value = null; // 0 °C or below is never a real PC component reading
			}
			float? min = null, max = null;
			if (value.HasValue)
			{
				float v = value.Value;
				(float Min, float Max) r = _range.TryGetValue(key, out var old) ? (Math.Min(old.Min, v), Math.Max(old.Max, v)) : (v, v);
				_range[key] = r;
				(min, max) = (r.Min, r.Max);
			}
			else if (_range.TryGetValue(key, out var old2))
			{
				(min, max) = (old2.Min, old2.Max);
			}
			into.Add(new SensorReading(key, displayName, rootType, isSub, sensor.SensorType, sensor.Name, value, min, max));
		}
	}

	// Drive "Warning/Critical Temperature" are vendor thresholds, not measurements.
	public static bool IsThreshold(SensorReading r)
	{
		return r.SensorType == SensorType.Temperature && (r.Name.Contains("Warning", StringComparison.OrdinalIgnoreCase) || r.Name.Contains("Critical", StringComparison.OrdinalIgnoreCase) || r.Name.Contains("Limit", StringComparison.OrdinalIgnoreCase));
	}

	private static float? Clean(float? v)
	{
		if (v.HasValue)
		{
			float valueOrDefault = v.GetValueOrDefault();
			if (!float.IsNaN(valueOrDefault) && !float.IsInfinity(valueOrDefault))
			{
				return valueOrDefault;
			}
		}
		return null;
	}

	private static bool IsGpu(HardwareType t)
	{
		if (t != HardwareType.GpuNvidia && t != HardwareType.GpuAmd)
		{
			return t == HardwareType.GpuIntel;
		}
		return true;
	}

	// AMD integrated GPUs ("AMD Radeon(TM) Graphics", "Radeon 780M Graphics") report as GpuAmd too;
	// their power is already inside the CPU package, so they must not count as a discrete card.
	internal static bool IsDiscreteGpu(HardwareType t, string name)
	{
		return t == HardwareType.GpuNvidia || (t == HardwareType.GpuAmd && !name.EndsWith("Graphics", StringComparison.OrdinalIgnoreCase));
	}

	private static float? Pick(IEnumerable<SensorReading> sensors, params string[] preferredNames)
	{
		List<SensorReading> source = sensors.Where((SensorReading s) => s.Value.HasValue).ToList();
		foreach (string name in preferredNames)
		{
			SensorReading sensorReading = source.FirstOrDefault((SensorReading s) => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
			if (sensorReading != null)
			{
				return sensorReading.Value;
			}
		}
		return null;
	}

	public static Summary BuildSummary(IReadOnlyList<SensorReading> readings)
	{
		List<SensorReading> source = readings.Where((SensorReading r) => r.HardwareType == HardwareType.Cpu && !r.IsSubHardware).ToList();
		string text = source.Select((SensorReading r) => r.HardwareName).FirstOrDefault();
		List<SensorReading> list = (from r in source.Where((SensorReading r) => r.SensorType == SensorType.Temperature).ToList()
			where !r.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase)
			select r).ToList();
		float? cpuTemp = Pick(list, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Package", "Core Max", "Core Average") ?? (from r in list
			where r.Value.HasValue
			select r.Value).Max();
		List<SensorReading> list2 = source.Where((SensorReading r) => r.SensorType == SensorType.Power).ToList();
		float? cpuPower = Pick(list2, "CPU Package", "Package") ?? list2.FirstOrDefault((SensorReading r) => r.Value.HasValue && r.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))?.Value;
		bool cpuHasNoTemperature = text != null && !cpuTemp.HasValue;
		var source2 = (from r in readings
			where IsGpu(r.HardwareType) && !r.IsSubHardware
			group r by r.HardwareName into g
			select new
			{
				Name = g.Key,
				Discrete = IsDiscreteGpu(g.First().HardwareType, g.Key),
				Temp = (Pick(g.Where((SensorReading r) => r.SensorType == SensorType.Temperature), "GPU Core", "GPU Edge", "GPU Package") ?? (from r in g
					where r.SensorType == SensorType.Temperature && r.Value.HasValue
					select r.Value).FirstOrDefault()),
				Power = (Pick(g.Where((SensorReading r) => r.SensorType == SensorType.Power), "GPU Package", "GPU PPT", "GPU Power", "GPU Core") ?? (from r in g
					where r.SensorType == SensorType.Power && r.Value.HasValue
					select r.Value).Max())
			}).ToList();
		var anon = (from g in source2
			where g.Discrete
			orderby g.Power.GetValueOrDefault(-1f) descending
			select g).FirstOrDefault() ?? source2.FirstOrDefault();
		float? totalPower = null;
		if (cpuPower.HasValue)
		{
			totalPower = cpuPower.Value;
		}
		foreach (var item in source2.Where(g => g.Discrete && g.Power.HasValue))
		{
			totalPower = totalPower.GetValueOrDefault() + item.Power.Value;
		}
		return new Summary(text, cpuTemp, cpuPower, anon?.Name, anon?.Temp, anon?.Power, totalPower, cpuHasNoTemperature);
	}

	public void Dispose()
	{
		lock (_lock)
		{
			if (!_disposed)
			{
				_disposed = true;
				try
				{
					_computer?.Close();
				}
				catch
				{
				}
				_computer = null;
			}
		}
	}
}
