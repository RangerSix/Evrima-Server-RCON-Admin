namespace Evrima_Server_RCON_Admin.Models;

public sealed record ServerPlayer(
    string PlayerId,
    string PlayerName,
    string? Dinosaur = null,
    double? Growth = null,
    double? Health = null,
    double? Stamina = null,
    string? Location = null,
    bool IsIdentityResolved = true,
    bool ShowIdentifier = false)
{
    public const string UnresolvedName = "(unresolved)";

    // For entries whose name could not be tied to this identifier with certainty.
    public static ServerPlayer Unresolved(string playerId) => new(playerId, UnresolvedName, IsIdentityResolved: false);

    public string DisplayName => !IsIdentityResolved ? $"{UnresolvedName} {PlayerId}"
        : ShowIdentifier ? $"{PlayerName} ({PlayerId})"
        : PlayerName;
    public string GrowthDisplay => FormatPercent(Growth);
    public string HealthDisplay => FormatPercent(Health);
    public string StaminaDisplay => FormatPercent(Stamina);

    private static string FormatPercent(double? value)
    {
        return value?.ToString("P0", System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
    }
}
