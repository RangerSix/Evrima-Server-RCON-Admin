using System.Globalization;
using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class EvrimaCommandInputValidator
{
    public static bool TryValidateAnnouncement(string message, out string error)
    {
        return TryValidateText(message, 500, "Enter an announcement of 1–500 characters.", out error);
    }

    public static bool TryValidateRecipient(string recipient, out string error)
    {
        var value = recipient.Trim();
        if (value.Length is 0 or > 128 || value.Contains(',') || ContainsControlCharacters(value))
        {
            error = "Select a valid player or enter a name/ID up to 128 characters without commas or control characters.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidateWhitelistIdentifier(string? playerIdentifier, out string normalizedIdentifier, out string error)
    {
        normalizedIdentifier = playerIdentifier?.Trim() ?? string.Empty;
        if (normalizedIdentifier.Length is 0 or > 128 || normalizedIdentifier.Any(char.IsWhiteSpace) ||
            normalizedIdentifier.IndexOfAny([',', ';', '|', '&']) >= 0 || ContainsControlCharacters(normalizedIdentifier))
        {
            error = "Enter a valid player identifier of 1–128 characters without command separators, whitespace, or control characters.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidateDirectMessage(string message, out string error)
    {
        return TryValidateText(message, 500, "Enter a direct message of 1–500 characters.", out error);
    }

    public static bool TryValidatePlayerAdministration(ServerPlayer? player, string? reason, out string normalizedReason, out string error)
    {
        normalizedReason = reason?.Trim() ?? string.Empty;
        if (player is null)
        {
            error = "Select a player before using Kick or Ban.";
            return false;
        }

        if (!TryValidatePlayerTarget(player, out error))
        {
            return false;
        }

        return TryValidatePlayerAdministration(player.PlayerId, reason, out normalizedReason, out error);
    }

    public static bool IsPlayerId(string value) => value.Length == 17 && value.All(char.IsAsciiDigit);

    // Gate for actions aimed at a listed player: Kick, Ban and direct messages.
    public static bool TryValidatePlayerTarget(ServerPlayer player, out string error)
    {
        if (!player.IsIdentityResolved)
        {
            error = "This player's name and identifier could not be matched reliably, so Kick, Ban and direct messages are disabled.";
            return false;
        }

        if (!IsPlayerId(player.PlayerId.Trim()))
        {
            error = "The selected player does not have a valid identifier.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidatePlayerAdministration(string? playerId, string? reason, out string normalizedReason, out string error)
    {
        normalizedReason = reason?.Trim() ?? string.Empty;
        var normalizedPlayerId = playerId?.Trim() ?? string.Empty;
        if (normalizedPlayerId.Length is 0 or > 128 || normalizedPlayerId.Any(char.IsWhiteSpace) || normalizedPlayerId.Contains(',') || ContainsControlCharacters(normalizedPlayerId))
        {
            error = "The selected player does not have a valid identifier.";
            return false;
        }

        if (normalizedReason.Length is 0 or > 250 || normalizedReason.Contains(',') || ContainsControlCharacters(normalizedReason))
        {
            error = "Enter an administrative reason of 1–250 characters without commas or control characters.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidateSaveName(string? saveName, out string normalizedName, out string error)
    {
        normalizedName = saveName?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            error = string.Empty;
            return true;
        }

        if (normalizedName.Length > 64 || normalizedName.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
        {
            error = "Save names must be at most 64 characters and contain only letters, numbers, hyphens, or underscores.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateText(string message, int maxLength, string errorMessage, out string error)
    {
        var value = message.Trim();
        if (value.Length == 0 || value.Length > maxLength || ContainsControlCharacters(value))
        {
            error = errorMessage;
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool ContainsControlCharacters(string value)
    {
        return value.Any(char.IsControl);
    }
}
