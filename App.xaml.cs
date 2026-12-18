using System.IO;
using System.Windows;
using System.Windows.Threading;
using RenameEverything.Core;
using RenameEverything.UI;

namespace RenameEverything;

public partial class App : Application
{
    public static void ApplyThemeDictionary(bool darkMode)
    {
        var dicts = Current.Resources.MergedDictionaries;
        if (dicts.Count > 0)
        {
            string file = darkMode ? "DarkTheme.xaml" : "LightTheme.xaml";
            dicts[0] = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/RenameEverything;component/Themes/{file}", UriKind.Absolute)
            };
        }
    }

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, exArgs) =>
        {
            ReportCrash("DispatcherException", exArgs.Exception);
            exArgs.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
        {
            if (exArgs.ExceptionObject is Exception ex)
                ReportCrash("UnhandledException", ex);
        };

        var settings = AppSettings.Load();
        Loc.Instance.CurrentLanguage = settings.Language;
        ApplyThemeDictionary(settings.DarkMode);

        var main = new MainWindow(settings, e.Args);
        main.Show();
    }

    private static void ReportCrash(string source, Exception ex)
    {
        try
        {
            string logPath = Path.Combine(AppContext.BaseDirectory, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ({source})\r\n{ex}\r\n\r\n");
        }
        catch { }

        MessageBox.Show(
            $"Ocorreu um erro inesperado ({source}):\n\n{ex.Message}\n\nDetalhes salvos em crash.log.",
            "Rename Everything",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}
