using System.Text.Json;
using Evrima_Server_RCON_Admin.Utilities;

namespace Evrima_Server_RCON_Admin.Services;

public sealed class LocalRconSettingsStore
{
    public const int DefaultPort = 8888;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public LocalRconSettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EvrimaServerRconAdmin",
            "local-settings.json");
    }

    public int LoadPort()
    {
        if (!File.Exists(_filePath))
        {
            return DefaultPort;
        }

        var settings = JsonSerializer.Deserialize<LocalRconSettings>(File.ReadAllText(_filePath));
        if (settings is null || !LocalRconPortValidator.IsValid(settings.Port))
        {
            throw new InvalidDataException("Saved local RCON settings are invalid. Enter a port from 1 to 65535.");
        }

        return settings.Port;
    }

    public void SavePort(int port)
    {
        if (!LocalRconPortValidator.IsValid(port))
        {
            throw new ArgumentOutOfRangeException(nameof(port), "RCON port must be between 1 and 65535.");
        }

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_filePath, JsonSerializer.Serialize(new LocalRconSettings(port), JsonOptions));
    }

    private sealed record LocalRconSettings(int Port);
}
