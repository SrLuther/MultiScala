using System.Text.Json;

namespace MultiScala.Api;

public sealed class AppConfiguration
{
    private readonly string _dataDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("MULTISCALA_DATA_DIR") is { Length: > 0 } overridePath
        ? overridePath
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala"));
    private string _configPath => Path.Combine(_dataDirectory, "app-state.json");

    /// <summary>Gets the configured MultiScala-owned data directory.</summary>
    public string GetDataDirectory() => _dataDirectory;

    /// <summary>Gets the current settings file path without reading or writing its contents.</summary>
    public string GetConfigurationPath() => _configPath;

    public string GetDatabasePath()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var state = JsonSerializer.Deserialize<State>(File.ReadAllText(_configPath));
                if (!string.IsNullOrWhiteSpace(state?.DatabasePath)) return Path.GetFullPath(state.DatabasePath);
            }
        }
        catch (IOException) { }
        catch (JsonException) { }

        Directory.CreateDirectory(_dataDirectory);
        return Path.Combine(_dataDirectory, "multiscala.db");
    }

    public string GetBackupDirectory() => Path.Combine(Path.GetDirectoryName(GetDatabasePath())!, "MultiScala Backups");

    public string GetManagedAssetDirectory()
    {
        Directory.CreateDirectory(_dataDirectory);
        return Path.Combine(_dataDirectory, "assets");
    }

    public void SaveDatabasePath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        Directory.CreateDirectory(_dataDirectory);
        var temporary = _configPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new State(fullPath)));
        File.Move(temporary, _configPath, true);
    }

    private sealed record State(string DatabasePath);
}
