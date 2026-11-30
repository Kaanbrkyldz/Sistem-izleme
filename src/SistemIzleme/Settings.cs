using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SistemIzleme;

/// <summary>Persisted settings in %AppData%\SistemIzleme\ayarlar.json; missing values keep their defaults.</summary>
public sealed class Settings
{
	// SISTEMIZLEME_VERI lets tests use a scratch folder instead of the user's real settings and history
	public static readonly string Folder = Environment.GetEnvironmentVariable("SISTEMIZLEME_VERI") is { Length: > 0 } custom
		? custom
		: Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SistemIzleme");

	private static readonly string FilePath = Path.Combine(Folder, "ayarlar.json");

	public bool RamAuto { get; set; }

	/// <summary>The "still running in the tray" balloon was shown once.</summary>
	public bool TrayHintShown { get; set; }

	public int CpuAlarm { get; set; } = 85;

	public int GpuAlarm { get; set; } = 83;

	// extra alarms, °C; 0 = off (edit in ayarlar.json)
	public int GpuHotspotAlarm { get; set; } = 105;

	public int GpuMemoryAlarm { get; set; } = 100;

	public int VrmAlarm { get; set; } = 105;

	public int SsdAlarm { get; set; } = 70;

	public bool AlarmSound { get; set; }

	/// <summary>Last time the thermal trend balloon was shown; it repeats at most weekly.</summary>
	public DateTime? TrendWarned { get; set; }

	/// <summary>"Tüm sensörler" table expanded in the main window.</summary>
	public bool SensorsOpen { get; set; }

	public bool TopMost { get; set; }

	public int Filter { get; set; }

	/// <summary>0 = 2 min, 1 = 1 h, 2 = 24 h.</summary>
	public int HistoryRange { get; set; }

	/// <summary>Main window bounds (normal state); null = centered default.</summary>
	public int[]? Window { get; set; }

	public bool Maximized { get; set; }

	public int[]? MiniLocation { get; set; }

	/// <summary>Mini window opacity in percent (40-100).</summary>
	public int MiniOpacity { get; set; } = 100;

	public bool MiniClickThrough { get; set; }

	/// <summary>Process names (without .exe) that start a game report; editable in the file.</summary>
	public List<string> Games { get; set; } = new List<string>
	{
		"cs2", "csgo", "VALORANT-Win64-Shipping", "r5apex", "r5apex_dx12", "FortniteClient-Win64-Shipping",
		"League of Legends", "dota2", "Overwatch", "RocketLeague", "GTA5", "GTA5_Enhanced", "eldenring",
		"cod", "bf2042", "RainbowSix", "PUBG-Win64-Shipping", "Minecraft.Windows", "javaw", "Cyberpunk2077",
		"deadlock", "Marvel-Win64-Shipping", "TslGame"
	};

	public static Settings Load()
	{
		try
		{
			return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
		}
		catch
		{
			return new Settings(); // first start or unreadable file: defaults
		}
	}

	public void Save()
	{
		try
		{
			Directory.CreateDirectory(Folder);
			string tmp = FilePath + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
			File.Move(tmp, FilePath, overwrite: true); // never leave a half-written settings file
		}
		catch
		{
		}
	}
}
