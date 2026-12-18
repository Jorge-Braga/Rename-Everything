using System.IO;
using System.Text.Json;

namespace RenameEverything.Core;

public sealed class AppSettings
{
    public string Language { get; set; } = "pt-BR";
    public bool DarkMode { get; set; } = true;
    public bool PreviewAtBottom { get; set; } = false;
    public bool ShowExplorer { get; set; } = true;
    public bool ClearListAfterApply { get; set; } = false;
    public double WindowWidth { get; set; } = 1320;
    public double WindowHeight { get; set; } = 780;
    public double RulesPanelWidth { get; set; } = 390;
    public double ExplorerPanelWidth { get; set; } = 285;
    public double PreviewBottomHeight { get; set; } = 260;
    public string LastFolder { get; set; } = string.Empty;

    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                string json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // Usa padrões se o arquivo não existir ou for ilegível
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, opts));
        }
        catch
        {
            // Ignora caso a pasta seja somente leitura
        }
    }
}
