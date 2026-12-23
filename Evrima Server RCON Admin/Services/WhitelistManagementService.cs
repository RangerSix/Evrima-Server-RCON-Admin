using System.IO;
using System.Net.Sockets;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Utilities;

namespace Evrima_Server_RCON_Admin.Services;

public sealed class WhitelistManagementService(IWhitelistRconService rconService)
{
    private int _mutationInProgress;

    public async Task<WhitelistStatusResult> RefreshStatusAsync(CancellationToken cancellationToken)
    {
        var details = await rconService.GetServerDetailsAsync(cancellationToken);
        var status = EvrimaRconResponseParser.ParseWhitelistStatus(details);
        var value = GetWhitelistValue(details);
        var response = value is null
            ? "ServerDetails did not include a recognizable whitelist value."
            : $"ServerDetails bServerWhitelist: {value}";
        return new WhitelistStatusResult(status, response);
    }

    public async Task<WhitelistToggleResult> SetEnabledAsync(
        bool enabled,
        Func<Task<bool>> confirmAsync,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(confirmAsync);
        BeginMutation();
        try
        {
            if (!await confirmAsync())
            {
                return new WhitelistToggleResult(true, null, null, WhitelistStatus.Unavailable, false, null);
            }

            var commandResponse = EnsureCommandResponse(await rconService.ToggleWhitelistAsync(enabled, cancellationToken), "ToggleWhitelist");
            try
            {
                var statusResult = await RefreshStatusAsync(cancellationToken);
                return new WhitelistToggleResult(
                    false,
                    commandResponse,
                    statusResult.Response,
                    statusResult.Status,
                    statusResult.Status == (enabled ? WhitelistStatus.Enabled : WhitelistStatus.Disabled),
                    statusResult.Status == WhitelistStatus.Unavailable ? statusResult.Response : null);
            }
            catch (Exception exception) when (IsStatusQueryException(exception))
            {
                return new WhitelistToggleResult(false, commandResponse, null, WhitelistStatus.Unavailable, false, exception.Message);
            }
        }
        finally
        {
            EndMutation();
        }
    }

    public Task<string?> AddIdentifierAsync(string? playerIdentifier, Func<Task<bool>> confirmAsync, CancellationToken cancellationToken)
    {
        return ChangeIdentifierAsync(playerIdentifier, confirmAsync, add: true, cancellationToken);
    }

    public Task<string?> RemoveIdentifierAsync(string? playerIdentifier, Func<Task<bool>> confirmAsync, CancellationToken cancellationToken)
    {
        return ChangeIdentifierAsync(playerIdentifier, confirmAsync, add: false, cancellationToken);
    }

    private async Task<string?> ChangeIdentifierAsync(string? playerIdentifier, Func<Task<bool>> confirmAsync, bool add, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(confirmAsync);
        var normalizedIdentifier = EvrimaCommandFormatter.FormatWhitelistIdentifier(playerIdentifier);
        BeginMutation();
        try
        {
            if (!await confirmAsync())
            {
                return null;
            }

            var response = add
                ? await rconService.AddWhitelistIdentifierAsync(normalizedIdentifier, cancellationToken)
                : await rconService.RemoveWhitelistIdentifierAsync(normalizedIdentifier, cancellationToken);
            return EnsureCommandResponse(response, add ? "AddWhitelistId" : "RemoveWhitelistId");
        }
        finally
        {
            EndMutation();
        }
    }

    private void BeginMutation()
    {
        if (Interlocked.CompareExchange(ref _mutationInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("A whitelist operation is already in progress.");
        }
    }

    private void EndMutation() => Volatile.Write(ref _mutationInProgress, 0);

    private static string EnsureCommandResponse(string? response, string commandName)
    {
        if (string.IsNullOrWhiteSpace(response) || response.TrimStart().StartsWith("Unknown command:", StringComparison.OrdinalIgnoreCase) ||
            response.TrimStart().StartsWith("Unsupported command:", StringComparison.OrdinalIgnoreCase))
        {
            throw new LocalRconCommandException($"The server returned an invalid {commandName} response.");
        }

        return response;
    }

    private static string? GetWhitelistValue(ServerDetailsSnapshot details)
    {
        foreach (var key in new[] { "bServerWhitelist", "ServerWhitelist", "WhitelistEnabled" })
        {
            if (details.Fields.TryGetValue(key, out var value))
            {
                return value;
            }
        }

        return null;
    }

    private static bool IsStatusQueryException(Exception exception)
    {
        return exception is LocalRconConnectionException or LocalRconTimeoutException or LocalRconCommandException or
            FormatException or NotSupportedException or IOException or SocketException;
    }
}
