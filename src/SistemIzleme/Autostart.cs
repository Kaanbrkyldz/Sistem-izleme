using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace SistemIzleme;

/// <summary>
/// "Start with Windows" via a Task Scheduler logon task. The app requires admin, and Windows silently
/// skips elevated programs in the Run registry key; a task with highest privileges starts without a UAC prompt.
/// </summary>
public static class Autostart
{
	public const string TaskName = "SistemIzleme";

	public const string TrayArg = "--tray";

	private static readonly string Schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");

	public static bool IsEnabled()
	{
		return Run("/Query /TN \"" + TaskName + "\"") == 0;
	}

	/// <summary>
	/// Program the existing task starts, read from the task file (admin only); null if unknown.
	/// </summary>
	public static string? RegisteredCommand()
	{
		try
		{
			string xml = File.ReadAllText(Path.Combine(Environment.SystemDirectory, "Tasks", TaskName));
			int a = xml.IndexOf("<Command>", StringComparison.Ordinal);
			int b = xml.IndexOf("</Command>", StringComparison.Ordinal);
			return a >= 0 && b > a ? System.Net.WebUtility.HtmlDecode(xml.Substring(a + 9, b - a - 9)) : null;
		}
		catch
		{
			return null;
		}
	}

	/// <summary>
	/// Re-points the task at <paramref name="exePath"/> only when the registered program no longer exists
	/// (exe moved or renamed). Another copy that is merely run once must not hijack the task.
	/// </summary>
	public static bool NeedsRepoint(string? registered, string exePath)
	{
		return registered != null && !File.Exists(registered) && !string.Equals(registered, exePath, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Creates or replaces the task for <paramref name="exePath"/>; true on success.</summary>
	public static bool Enable(string exePath)
	{
		string file = Path.Combine(Path.GetTempPath(), "SistemIzleme-gorev-" + Guid.NewGuid().ToString("N") + ".xml");
		try
		{
			File.WriteAllText(file, BuildXml(exePath, WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
			return Run("/Create /TN \"" + TaskName + "\" /XML \"" + file + "\" /F") == 0;
		}
		finally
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

	public static bool Disable()
	{
		return Run("/Delete /TN \"" + TaskName + "\" /F") == 0 || !IsEnabled();
	}

	public static string BuildXml(string exePath, string user)
	{
		string u = SecurityElement.Escape(user);
		// defaults that would break a tray app: no start on battery, stop on battery, killed after 72 h
		return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
			"<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
			"  <RegistrationInfo><Description>Sistem İzleme'yi Windows açılınca tepside başlatır.</Description></RegistrationInfo>\r\n" +
			"  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + u + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>\r\n" +
			"  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
			"  <Settings>\r\n" +
			"    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
			"    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
			"    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
			"    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
			"    <Priority>7</Priority>\r\n" +
			"  </Settings>\r\n" +
			"  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exePath) + "</Command><Arguments>" + TrayArg + "</Arguments></Exec></Actions>\r\n" +
			"</Task>\r\n";
	}

	private static int Run(string args)
	{
		try
		{
			using Process p = Process.Start(new ProcessStartInfo(Schtasks, args)
			{
				CreateNoWindow = true,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			})!;
			p.StandardOutput.ReadToEnd();
			p.StandardError.ReadToEnd();
			return p.WaitForExit(15000) ? p.ExitCode : -1;
		}
		catch
		{
			return -1;
		}
	}
}
