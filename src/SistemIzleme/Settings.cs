using System;
using System.IO;
using System.Text.Json;

namespace SistemIzleme;

/// <summary>Small persisted settings in %AppData%\SistemIzleme\ayarlar.json.</summary>
public sealed class Settings
{
	public bool RamAuto { get; set; }

	private static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SistemIzleme", "ayarlar.json");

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
			Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
			File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
		}
		catch
		{
		}
	}
}
