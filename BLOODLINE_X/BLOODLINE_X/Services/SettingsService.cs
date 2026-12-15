using System.IO;
using System.Text.Json;
using BLOODLINE_X.Models;

namespace BLOODLINE_X.Services;

public sealed class SettingsService
{
    private readonly string _directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BLOODLINE X");
    private string FilePath => Path.Combine(_directory, "settings.json");
    private readonly JsonSerializerOptions _options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), _options) ?? new AppSettings();
            settings.CrosshairProfiles ??= [new CrosshairProfile { Name = "Default" }];
            if (settings.CrosshairProfiles.Count == 0) settings.CrosshairProfiles.Add(new CrosshairProfile { Name = "Default" });
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(_directory);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, _options));
        if (File.Exists(FilePath))
        {
            var backup = FilePath + ".bak";
            try { File.Replace(temp, FilePath, backup, true); }
            catch { File.Copy(temp, FilePath, true); File.Delete(temp); }
        }
        else File.Move(temp, FilePath);
    }
}
