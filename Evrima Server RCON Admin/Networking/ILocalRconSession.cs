using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Networking;

public interface ILocalRconSession : IAsyncDisposable, IPlayerAdministrationRconService, IWhitelistRconService
{
    Task ConnectAndVerifyAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ServerPlayer>> GetPlayerListAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ServerPlayer>> GetPlayerDataAsync(CancellationToken cancellationToken);
    Task<string> AnnounceAsync(string message, CancellationToken cancellationToken);
    Task<string> SendDirectMessageAsync(string player, string message, CancellationToken cancellationToken);
    Task<string> SaveServerAsync(string? saveName, CancellationToken cancellationToken);
    Task<string> WipeCorpsesAsync(CancellationToken cancellationToken);
}

public interface IWhitelistRconService
{
    Task<ServerDetailsSnapshot> GetServerDetailsAsync(CancellationToken cancellationToken);
    Task<string> ToggleWhitelistAsync(bool enabled, CancellationToken cancellationToken);
    Task<string> AddWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken);
    Task<string> RemoveWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken);
}

public interface IPlayerAdministrationRconService
{
    bool IsConnected { get; }
    Task<string> KickPlayerAsync(string playerId, string reason, CancellationToken cancellationToken);
    Task<string> BanPlayerAsync(string playerId, string reason, CancellationToken cancellationToken);
}

public interface ILocalRconSessionFactory
{
    ILocalRconSession Create(int port, string password, TimeSpan timeout);
}

public sealed class LocalRconConnectionException(string message) : Exception(message)
{
    internal bool ModerationAdapterInvoked { get; set; }
}

public sealed class LocalRconAuthenticationException(string message) : Exception(message);

public class LocalRconTimeoutException(string message) : Exception(message);

// The command was never sent, so it has not run and will not run later.
public sealed class LocalRconCommandNotSentException(string message) : LocalRconTimeoutException(message);

public sealed class LocalRconCommandException(string message) : Exception(message);
