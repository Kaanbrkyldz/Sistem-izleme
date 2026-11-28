using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace SistemIzleme;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
		Application.ThreadException += delegate(object _, ThreadExceptionEventArgs e)
		{
			ShowFatal(e.Exception);
		};
		AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs e)
		{
			if (e.ExceptionObject is Exception ex)
			{
				ShowFatal(ex);
			}
		};
		ApplicationConfiguration.Initialize();
		using Mutex single = new Mutex(initiallyOwned: true, "Local\\SistemIzleme.TekKopya", out bool owned);
		if (!owned && args.Contains(Updater.RestartArg))
		{
			// started by the updater while the old version is still closing: wait for it
			try
			{
				owned = single.WaitOne(TimeSpan.FromSeconds(20));
			}
			catch (AbandonedMutexException)
			{
				owned = true;
			}
		}
		if (!owned)
		{
			// already running (often hidden in the tray): ask that instance to show its window
			try
			{
				using EventWaitHandle show = EventWaitHandle.OpenExisting(MainForm.ShowSignalName);
				AllowSetForegroundWindow(-1); // we were launched by the user, so we may hand foreground rights over
				show.Set();
			}
			catch
			{
				MessageBox.Show("Sistem İzleme zaten açık. Saatin yanındaki simgeye çift tıklayarak açabilirsiniz.", "Sistem İzleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
			return;
		}
		Updater.CleanupOld(Environment.ProcessPath ?? Application.ExecutablePath);
		PawnIoSetup.EnsureInstalled(); // must run before the first sensor read opens the driver
		Application.Run(new MainForm(startHidden: args.Contains(Autostart.TrayArg)));
		single.ReleaseMutex(); // lets an updated instance start right away
	}

	[System.Runtime.InteropServices.DllImport("user32.dll")]
	private static extern bool AllowSetForegroundWindow(int processId);

	private static void ShowFatal(Exception ex)
	{
		MessageBox.Show("Beklenmeyen bir hata oluştu:\n\n" + ex.Message, "Sistem İzleme", MessageBoxButtons.OK, MessageBoxIcon.Hand);
	}
}
