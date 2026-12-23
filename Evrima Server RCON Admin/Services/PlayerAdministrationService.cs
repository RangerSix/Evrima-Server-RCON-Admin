using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Utilities;

namespace Evrima_Server_RCON_Admin.Services;

public enum PlayerAdministrationAction
{
    Kick,
    Ban
}

public sealed class PlayerAdministrationService(IPlayerAdministrationRconService rconService)
{
    private int _submissionInProgress;

    public async Task<string?> ExecuteAsync(
        PlayerAdministrationAction action,
        ServerPlayer? selectedPlayer,
        string? reason,
        Func<Task<bool>> confirmAsync,
        CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _submissionInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("A player administration command is already in progress.");
        }

        try
        {
            if (action is not PlayerAdministrationAction.Kick and not PlayerAdministrationAction.Ban)
            {
                throw new ArgumentOutOfRangeException(nameof(action));
            }

            ArgumentNullException.ThrowIfNull(confirmAsync);
            if (!EvrimaCommandInputValidator.TryValidatePlayerAdministration(selectedPlayer, reason, out var normalizedReason, out var error))
            {
                throw new ArgumentException(error, nameof(selectedPlayer));
            }

            if (!rconService.IsConnected)
            {
                throw new LocalRconConnectionException("The local RCON session is disconnected. Reconnect before using player administration.");
            }

            if (!await confirmAsync())
            {
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return action switch
            {
                PlayerAdministrationAction.Kick => await rconService.KickPlayerAsync(selectedPlayer!.PlayerId.Trim(), normalizedReason, cancellationToken),
                PlayerAdministrationAction.Ban => await rconService.BanPlayerAsync(selectedPlayer!.PlayerId.Trim(), normalizedReason, cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
        }
        finally
        {
            Volatile.Write(ref _submissionInProgress, 0);
        }
    }
}
