using RenomearTudo.Forms;

namespace RenomearTudo;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportCrash("ThreadException", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                ReportCrash("UnhandledException", ex);
        };

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new FormPrincipal(args));
        }
        catch (Exception ex)
        {
            ReportCrash("Startup", ex);
        }
    }

    private static void ReportCrash(string source, Exception ex)
    {
        try
        {
            string logPath = Path.Combine(AppContext.BaseDirectory, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ({source})\r\n{ex}\r\n\r\n");
        }
        catch
        {
            // Ignora falha ao gravar log
        }

        MessageBox.Show(
            $"Ocorreu um erro inesperado ({source}):\n\n{ex.Message}\n\nDetalhes salvos em crash.log.",
            "Renomear Tudo - Erro",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
