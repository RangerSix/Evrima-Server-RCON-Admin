namespace Evrima_Server_RCON_Admin.Models;

public sealed record ServerPlayer(
    string PlayerId,
    string PlayerName,
    string? Dinosaur = null,
    double? Growth = null,
    double? Health = null,
    double? Stamina = null,
    string? Location = null)
{
    public string GrowthDisplay => FormatPercent(Growth);
    public string HealthDisplay => FormatPercent(Health);
    public string StaminaDisplay => FormatPercent(Stamina);

    private static string FormatPercent(double? value)
    {
        return value?.ToString("P0", System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty;
    }
}
