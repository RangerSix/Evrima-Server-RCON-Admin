using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class PlayerListDisplayData
{
    public static IReadOnlyList<ServerPlayer> MergeDetails(
        IReadOnlyList<ServerPlayer> players,
        IReadOnlyList<ServerPlayer> details)
    {
        var detailsById = details
            .GroupBy(player => player.PlayerId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        return players.Select(player => detailsById.TryGetValue(player.PlayerId, out var detail)
            ? player with
            {
                Dinosaur = detail.Dinosaur,
                Growth = detail.Growth,
                Health = detail.Health,
                Stamina = detail.Stamina,
                Location = detail.Location
            }
            : player).ToArray();
    }
}