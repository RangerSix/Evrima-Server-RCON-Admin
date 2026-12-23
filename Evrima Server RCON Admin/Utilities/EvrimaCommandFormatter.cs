using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class EvrimaCommandFormatter
{
    public static string FormatDirectMessage(string recipient, string message)
    {
        if (!EvrimaCommandInputValidator.TryValidateRecipient(recipient, out var recipientError))
        {
            throw new ArgumentException(recipientError, nameof(recipient));
        }

        if (!EvrimaCommandInputValidator.TryValidateDirectMessage(message, out var messageError))
        {
            throw new ArgumentException(messageError, nameof(message));
        }

        return $"{recipient.Trim()},{message.Trim()}";
    }

    public static string FormatSaveName(string? saveName)
    {
        if (!EvrimaCommandInputValidator.TryValidateSaveName(saveName, out var normalizedName, out var error))
        {
            throw new ArgumentException(error, nameof(saveName));
        }

        return normalizedName;
    }

    public static string FormatPlayerAdministrationCommand(ServerPlayer? player, string? reason)
    {
        if (!EvrimaCommandInputValidator.TryValidatePlayerAdministration(player, reason, out var normalizedReason, out var error))
        {
            throw new ArgumentException(error, nameof(player));
        }

        return $"{player!.PlayerId.Trim()},{normalizedReason}";
    }

    public static string FormatPlayerAdministrationCommand(string? playerId, string? reason)
    {
        if (!EvrimaCommandInputValidator.TryValidatePlayerAdministration(playerId, reason, out var normalizedReason, out var error))
        {
            throw new ArgumentException(error, nameof(playerId));
        }

        return $"{playerId!.Trim()},{normalizedReason}";
    }

    public static string FormatWhitelistToggle(bool enabled) => enabled ? "1" : "0";

    public static string FormatWhitelistIdentifier(string? playerIdentifier)
    {
        if (!EvrimaCommandInputValidator.TryValidateWhitelistIdentifier(playerIdentifier, out var normalizedIdentifier, out var error))
        {
            throw new ArgumentException(error, nameof(playerIdentifier));
        }

        return normalizedIdentifier;
    }
}
