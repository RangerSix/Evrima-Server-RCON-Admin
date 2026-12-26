using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class PlayerListDisplayData
{
    public static IReadOnlyList<ServerPlayer> MergeDetails(
        IReadOnlyList<ServerPlayer> players,
        IReadOnlyList<ServerPlayer> details)
    {
        // An identifier described more than once confirms nothing.
        var detailsById = details
            .GroupBy(player => player.PlayerId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);

        return players.Select(player =>
        {
            if (!detailsById.TryGetValue(player.PlayerId, out var detail))
            {
                // Only a lone player, already resolved from PlayerList, needs no confirmation.
                return players.Count == 1 && player.IsIdentityResolved ? player : ServerPlayer.Unresolved(player.PlayerId);
            }

            var merged = player with
            {
                Dinosaur = detail.Dinosaur,
                Growth = detail.Growth,
                Health = detail.Health,
                Stamina = detail.Stamina,
                Location = detail.Location
            };

            // A detail row carries name and identifier together. It must agree with any name
            // PlayerList suggested for this identifier.
            var confirmed = detail.IsIdentityResolved && !string.IsNullOrWhiteSpace(detail.PlayerName) &&
                (player.PlayerName == ServerPlayer.UnresolvedName ||
                 string.Equals(detail.PlayerName, player.PlayerName, StringComparison.Ordinal));

            return merged with
            {
                PlayerName = confirmed ? detail.PlayerName : ServerPlayer.UnresolvedName,
                IsIdentityResolved = confirmed
            };
        }).ToArray();
    }
}