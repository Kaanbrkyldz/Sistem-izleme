namespace SistemIzleme;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ShowFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ShowFatal(ex);
        };

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static void ShowFatal(Exception ex)
    {
        MessageBox.Show(
            "Beklenmeyen bir hata oluştu:\n\n" + ex.Message,
            "Sistem İzleme",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
