using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SistemIzleme;

/// <summary>
/// Offers to install the PawnIO driver LibreHardwareMonitor needs for CPU sensors.
/// The installer is downloaded from the official release and only run if its SHA256 matches.
/// </summary>
internal static class PawnIoSetup
{
	// Same file and hash as winget's namazso.PawnIO 2.2.0 manifest.
	internal const string Url = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";

	internal const string Sha256 = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";

	private static readonly string DeclinedFlag = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SistemIzleme", "pawnio-reddedildi");

	internal static bool IsInstalled()
	{
		using RegistryKey? key = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\PawnIO");
		return key != null;
	}

	public static void EnsureInstalled()
	{
		if (!HardwareService.IsAdministrator() || IsInstalled() || File.Exists(DeclinedFlag))
		{
			return;
		}
		DialogResult answer = MessageBox.Show(
			"İşlemci sıcaklığı ve gücünü okumak için ücretsiz PawnIO sürücüsü gerekiyor (pawnio.eu).\n\n" +
			"Şimdi indirilip kurulsun mu? (yaklaşık 1 dakika, internet gerekir)\n\n" +
			"Not: Bazı oyun anti-cheat programları (FACEIT, Vanguard vb.) donanım sürücülerine hassas olabilir.",
			"Sistem İzleme — PawnIO", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
		if (answer != DialogResult.Yes)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(DeclinedFlag)!);
			File.WriteAllText(DeclinedFlag, DateTime.Now.ToString("O"));
			return;
		}

		string? error = null;
		using (Form wait = new Form
		{
			Text = "Sistem İzleme",
			FormBorderStyle = FormBorderStyle.FixedDialog,
			ControlBox = false,
			StartPosition = FormStartPosition.CenterScreen,
			ClientSize = new Size(MainForm.S(380), MainForm.S(90)),
			BackColor = MainForm.Surface,
			ForeColor = MainForm.TextMain
		})
		{
			wait.Controls.Add(new Label
			{
				Text = "PawnIO sürücüsü indiriliyor ve kuruluyor…",
				Dock = DockStyle.Fill,
				TextAlign = ContentAlignment.MiddleCenter,
				Font = new Font("Segoe UI", 10f)
			});
			wait.Shown += async delegate
			{
				error = await Task.Run(Install);
				wait.Close();
			};
			Application.Run(wait);
		}
		if (error != null || !IsInstalled())
		{
			MessageBox.Show("PawnIO kurulamadı: " + (error ?? "bilinmeyen hata") + "\n\nhttps://pawnio.eu adresinden elle kurup uygulamayı yeniden açabilirsiniz. İşlemci dışındaki sensörler yine çalışır.",
				"Sistem İzleme — PawnIO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	/// <summary>Returns null on success, otherwise a short Turkish error.</summary>
	private static string? Install()
	{
		string dir = Path.Combine(Path.GetTempPath(), "SistemIzleme-" + Guid.NewGuid().ToString("N"));
		try
		{
			byte[] data;
			try
			{
				using HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
				data = http.GetByteArrayAsync(Url).GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				return "indirme başarısız (" + ex.Message + ")";
			}
			if (!IsGenuine(data))
			{
				return "indirilen dosya doğrulanamadı";
			}
			Directory.CreateDirectory(dir);
			string exe = Path.Combine(dir, "PawnIO_setup.exe");
			File.WriteAllBytes(exe, data);
			using Process? p = Process.Start(new ProcessStartInfo(exe, "-install -silent") { UseShellExecute = false, CreateNoWindow = true });
			if (p == null)
			{
				return "kurulum başlatılamadı";
			}
			if (!p.WaitForExit(120_000))
			{
				return "kurulum zaman aşımına uğradı";
			}
			// 3010 = installed, restart recommended
			return p.ExitCode is 0 or 3010 ? null : "kurulum hata kodu " + p.ExitCode;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
		finally
		{
			try
			{
				Directory.Delete(dir, recursive: true);
			}
			catch
			{
			}
		}
	}

	internal static bool IsGenuine(byte[] data)
	{
		return Convert.ToHexString(SHA256.HashData(data)).Equals(Sha256, StringComparison.OrdinalIgnoreCase);
	}
}
