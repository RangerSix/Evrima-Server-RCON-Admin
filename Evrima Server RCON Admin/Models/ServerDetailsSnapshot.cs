namespace Evrima_Server_RCON_Admin.Models;

public sealed record ServerDetailsSnapshot(IReadOnlyDictionary<string, string> Fields);

public enum WhitelistStatus
{
    Enabled,
    Disabled,
    Unavailable
}

public sealed record WhitelistStatusResult(WhitelistStatus Status, string Response);

public sealed record WhitelistToggleResult(
    bool WasCancelled,
    string? CommandResponse,
    string? StatusResponse,
    WhitelistStatus Status,
    bool Confirmed,
    string? ErrorInformation);

public sealed record WhitelistActivityEntry(
    string Timestamp,
    string Action,
    string? PlayerIdentifier,
    string RconResponse,
    string? ErrorInformation);
