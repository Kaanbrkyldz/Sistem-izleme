using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SistemIzleme;

public sealed record UpdateInfo(Version Version, string Tag, string DownloadUrl, string Sha256, string Notes, string PageUrl);

/// <summary>
/// Checks the latest GitHub release and replaces the running exe with a SHA256-verified download.
/// </summary>
public static class Updater
{
	public const string Repo = "Kaanbrkyldz/Sistem-izleme";

	public const string AssetName = "SistemIzleme.exe";

	public const string RestartArg = "--guncellendi";

	private static readonly HttpClient Http = CreateClient();

	public static Version Current
	{
		get
		{
			Version v = typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0);
			return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
		}
	}

	private static HttpClient CreateClient()
	{
		HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
		http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SistemIzleme", Current.ToString()));
		http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
		return http;
	}

	/// <summary>Newer release than <paramref name="current"/>, or null; network/parse problems also give null unless <paramref name="quiet"/> is false.</summary>
	public static async Task<UpdateInfo?> CheckAsync(Version current, bool quiet = true)
	{
		try
		{
			string json = await Http.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
			return Parse(json, current);
		}
		catch when (quiet)
		{
			return null; // offline, rate limited, no release yet: just no badge
		}
	}

	public static UpdateInfo? Parse(string json, Version current)
	{
		using JsonDocument doc = JsonDocument.Parse(json);
		JsonElement root = doc.RootElement;
		string tag = root.GetProperty("tag_name").GetString() ?? "";
		if (!Version.TryParse(tag.TrimStart('v', 'V'), out Version? v))
		{
			return null;
		}
		v = new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
		if (v <= current)
		{
			return null;
		}
		string notes = root.TryGetProperty("body", out JsonElement b) ? b.GetString() ?? "" : "";
		string? url = null;
		string? sha = null;
		foreach (JsonElement asset in root.GetProperty("assets").EnumerateArray())
		{
			if (string.Equals(asset.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase))
			{
				url = asset.GetProperty("browser_download_url").GetString();
				if (asset.TryGetProperty("digest", out JsonElement d) && d.GetString() is string digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
				{
					sha = digest.Substring(7);
				}
			}
		}
		// fallback for releases without GitHub's asset digest: "SHA256: <hex>" in the notes
		sha ??= Regex.Match(notes, "SHA256[:\\s]+([0-9A-Fa-f]{64})").Groups[1].Value is { Length: 64 } s ? s : null;
		if (url == null || sha == null)
		{
			return null; // never install something we cannot verify
		}
		string page = root.TryGetProperty("html_url", out JsonElement h) ? h.GetString() ?? "" : "";
		return new UpdateInfo(v, tag, url, sha.ToUpperInvariant(), notes, page);
	}

	/// <summary>Downloads next to the running exe (same volume, so the swap is a rename) and verifies SHA256.</summary>
	public static async Task<string> DownloadAsync(UpdateInfo update, string exePath, IProgress<int>? progress = null)
	{
		string target = FreeName(exePath, ".new");
		try
		{
			await DownloadToAsync(update.DownloadUrl, target, progress);
		}
		catch
		{
			try
			{
				File.Delete(target); // no half-downloaded leftovers
			}
			catch
			{
			}
			throw;
		}
		string hash;
		await using (FileStream fs = File.OpenRead(target))
		{
			hash = Convert.ToHexString(await SHA256.HashDataAsync(fs));
		}
		if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
		{
			File.Delete(target);
			throw new InvalidDataException("İndirilen dosya doğrulanamadı (SHA256 eşleşmedi).");
		}
		return target;
	}

	private static async Task DownloadToAsync(string url, string target, IProgress<int>? progress)
	{
		using (HttpResponseMessage resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
		{
			resp.EnsureSuccessStatusCode();
			long total = resp.Content.Headers.ContentLength ?? 0;
			await using Stream src = await resp.Content.ReadAsStreamAsync();
			await using FileStream dst = File.Create(target);
			byte[] buffer = new byte[81920];
			long done = 0;
			int read;
			while ((read = await src.ReadAsync(buffer)) > 0)
			{
				await dst.WriteAsync(buffer.AsMemory(0, read));
				done += read;
				if (total > 0)
				{
					progress?.Report((int)(done * 100 / total));
				}
			}
		}
	}

	/// <summary>
	/// <paramref name="exePath"/> + suffix, or a unique variant when a leftover with that name cannot be removed
	/// (still locked by the exiting old version, OneDrive uploading it, antivirus scanning it).
	/// </summary>
	private static string FreeName(string exePath, string suffix)
	{
		string path = exePath + suffix;
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
			return path;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return exePath + "." + DateTime.Now.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + suffix;
		}
	}

	/// <summary>Running exe -> .old, verified download -> exe; rolls back if the second rename fails.</summary>
	public static void Swap(string exePath, string newFile)
	{
		string old = FreeName(exePath, ".old");
		File.Move(exePath, old); // Windows allows renaming a running exe, not overwriting it
		try
		{
			File.Move(newFile, exePath);
		}
		catch
		{
			File.Move(old, exePath);
			throw;
		}
	}

	public static void Restart(string exePath)
	{
		Process.Start(new ProcessStartInfo(exePath, RestartArg) { UseShellExecute = false });
	}

	/// <summary>
	/// Removes leftovers of earlier updates ("X.exe.old", "X.exe.&lt;stamp&gt;.old", same for .new).
	/// Locked ones (old version still exiting, OneDrive upload) are skipped; the next call gets them.
	/// </summary>
	public static void CleanupOld(string exePath)
	{
		string? dir = Path.GetDirectoryName(exePath);
		if (dir == null)
		{
			return;
		}
		string prefix = Path.GetFileName(exePath) + ".";
		try
		{
			foreach (string file in Directory.EnumerateFiles(dir))
			{
				string name = Path.GetFileName(file);
				if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && (name.EndsWith(".old", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".new", StringComparison.OrdinalIgnoreCase)))
				{
					try
					{
						File.Delete(file);
					}
					catch
					{
					}
				}
			}
		}
		catch
		{
		}
	}
}
