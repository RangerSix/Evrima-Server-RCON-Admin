using System.Text.RegularExpressions;
using System.Globalization;
using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class EvrimaRconResponseParser
{
    // The RCON library makes a single read of this size, so a response this long may be cut off.
    private const int LibraryReadLimit = 4096;

    private static readonly Regex ServerDetailFieldPattern = new(
        @"(?:^|,\s*)(?<key>[A-Za-z][A-Za-z0-9]*):\s*(?<value>.*?)(?=,\s*[A-Za-z][A-Za-z0-9]*:\s*|$)",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public static ServerDetailsSnapshot ParseServerDetails(string response)
    {
        var body = GetCommandBody(response, "ServerDetails");
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new FormatException("The server returned an empty ServerDetails response.");
        }

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in ServerDetailFieldPattern.Matches(body))
        {
            var key = match.Groups["key"].Value;
            if (key.Contains("password", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            fields[key] = match.Groups["value"].Value.Trim();
        }

        if (fields.Count == 0)
        {
            throw new FormatException("The server returned no recognizable ServerDetails fields.");
        }

        return new ServerDetailsSnapshot(fields);
    }

    public static WhitelistStatus ParseWhitelistStatus(ServerDetailsSnapshot? details)
    {
        if (details is null)
        {
            return WhitelistStatus.Unavailable;
        }

        var value = new[] { "bServerWhitelist", "ServerWhitelist", "WhitelistEnabled" }
            .Select(key => details.Fields.TryGetValue(key, out var fieldValue) ? fieldValue.Trim() : null)
            .FirstOrDefault(fieldValue => fieldValue is not null);

        return value?.ToLowerInvariant() switch
        {
            "true" or "1" or "enabled" => WhitelistStatus.Enabled,
            "false" or "0" or "disabled" => WhitelistStatus.Disabled,
            _ => WhitelistStatus.Unavailable
        };
    }

    public static IReadOnlyList<ServerPlayer> ParsePlayerList(string response)
    {
        var body = GetCommandBody(response, "PlayerList");
        var normalizedResponse = response.TrimStart('\uFEFF', '\r', '\n', ' ', '\t');
        var commandIndex = normalizedResponse.IndexOf("PlayerList", StringComparison.OrdinalIgnoreCase);
        var headerPrefix = normalizedResponse[..commandIndex].Trim();
        if (headerPrefix.Length > 0 && !(headerPrefix.StartsWith('[') && headerPrefix.EndsWith(']')))
        {
            throw new FormatException("The server response did not begin with a PlayerList command header.");
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return Array.Empty<ServerPlayer>();
        }

        var lines = body.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1]))
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (lines.Count == 0 || lines.All(string.IsNullOrWhiteSpace))
        {
            return Array.Empty<ServerPlayer>();
        }

        if (lines.Count == 1)
        {
            // Only a single pair is safe on one line: with more, a comma in a name shifts every later pair.
            var row = lines[0].Trim();
            var fields = SplitRow(row);
            if (!row.EndsWith(',') || fields.Length != 2 || !EvrimaCommandInputValidator.IsPlayerId(fields[0]) ||
                fields[1].Length == 0 || EvrimaCommandInputValidator.IsPlayerId(fields[1]))
            {
                throw new FormatException("The server returned a PlayerList line that cannot be read as one unambiguous ID/name pair.");
            }

            return [new ServerPlayer(fields[0], fields[1])];
        }

        if (lines.Count != 2)
        {
            throw new FormatException("The server returned an invalid PlayerList response. Expected separate ID and name rows.");
        }

        var playerIds = SplitRow(lines[0]);
        if (!playerIds.All(EvrimaCommandInputValidator.IsPlayerId))
        {
            throw new FormatException("The server returned a player identifier that is not 17 digits.");
        }

        if (playerIds.Distinct(StringComparer.Ordinal).Count() != playerIds.Length)
        {
            throw new FormatException("The server returned a duplicate player identifier.");
        }

        var nameRow = lines[1].Trim();
        if (playerIds.Length == 1)
        {
            // With one identifier the whole row is that player's name, commas included.
            // A row without its closing comma may have been cut off.
            var name = RemoveTrailingComma(nameRow).Trim();
            return [name.Length == 0 || !nameRow.EndsWith(',') ? ServerPlayer.Unresolved(playerIds[0]) : new ServerPlayer(playerIds[0], name)];
        }

        // With several players, position only suggests a name. Every entry stays unresolved until
        // PlayerListDisplayData.MergeDetails confirms it against GetPlayerData.
        var names = SplitRow(nameRow);
        var namesMatch = response.Length < LibraryReadLimit && nameRow.EndsWith(',') &&
            names.Length == playerIds.Length && names.All(name => name.Length > 0);
        return playerIds.Select((id, index) => namesMatch
            ? new ServerPlayer(id, names[index], IsIdentityResolved: false)
            : ServerPlayer.Unresolved(id)).ToArray();
    }

    public static IReadOnlyList<ServerPlayer> ParsePlayerData(string response)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            return Array.Empty<ServerPlayer>();
        }

        if (response.TrimStart().StartsWith("Unknown command:", StringComparison.OrdinalIgnoreCase) ||
            response.TrimStart().StartsWith("Unsupported command:", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException("The server does not support the GetPlayerData command.");
        }

        var players = new List<ServerPlayer>();
        var playerIds = new HashSet<string>(StringComparer.Ordinal);
        var lines = response.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (response.Length >= LibraryReadLimit && lines.Count > 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        foreach (var line in lines)
        {
            if (line.StartsWith("[", StringComparison.Ordinal) ||
                line.Equals("PlayerData", StringComparison.OrdinalIgnoreCase) ||
                line.Equals("PlayerDataEnd", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Names may contain commas or brackets. The server writes no free text after the
            // identifier, so the last PlayerID marker is the real one.
            var idMarker = line.LastIndexOf(", PlayerID:", StringComparison.OrdinalIgnoreCase);
            if (!line.StartsWith("Name:", StringComparison.OrdinalIgnoreCase) || idMarker < 0)
            {
                throw new FormatException("The server returned an invalid GetPlayerData player row.");
            }

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in SplitPlayerDataFields(line[(idMarker + 2)..]))
            {
                var separator = field.IndexOf(':');
                if (separator > 0)
                {
                    fields[field[..separator].Trim()] = field[(separator + 1)..].Trim();
                }
            }

            var name = line["Name:".Length..idMarker].Trim();
            var playerId = GetPlayerDataField(fields, "PlayerID");
            if (name.Length == 0 || playerId is null || !EvrimaCommandInputValidator.IsPlayerId(playerId))
            {
                throw new FormatException("A GetPlayerData player row did not include a name and a 17-digit identifier.");
            }

            if (!playerIds.Add(playerId))
            {
                throw new FormatException("The server returned a duplicate player identifier in GetPlayerData.");
            }

            players.Add(new ServerPlayer(
                playerId,
                name,
                GetPlayerDataField(fields, "Class"),
                ParseOptionalPlayerStat(fields, "Growth"),
                ParseOptionalPlayerStat(fields, "Health"),
                ParseOptionalPlayerStat(fields, "Stamina"),
                GetPlayerDataField(fields, "Location")));
        }

        return players;
    }

    private static IEnumerable<string> SplitPlayerDataFields(string line)
    {
        var depth = 0;
        var start = 0;
        for (var index = 0; index < line.Length; index++)
        {
            if (line[index] == '[')
            {
                depth++;
            }
            else if (line[index] == ']')
            {
                depth--;
            }
            else if (line[index] == ',' && depth == 0)
            {
                yield return line[start..index].Trim();
                start = index + 1;
            }
        }

        if (start < line.Length)
        {
            yield return line[start..].Trim();
        }
    }

    private static string? GetPlayerDataField(IReadOnlyDictionary<string, string> fields, string key)
    {
        return fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    private static double? ParseOptionalPlayerStat(IReadOnlyDictionary<string, string> fields, string key)
    {
        var value = GetPlayerDataField(fields, key);
        if (value is null)
        {
            return null;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            throw new FormatException($"The server returned an invalid {key} value in GetPlayerData.");
        }

        return parsed;
    }

    private static string GetCommandBody(string response, string commandName)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            throw new FormatException($"The server returned an empty {commandName} response.");
        }

        var trimmed = response.TrimStart('\uFEFF', '\r', '\n', ' ', '\t');
        if (trimmed.StartsWith("Unknown command:", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Unsupported command:", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"The server does not support the {commandName} command.");
        }

        var commandIndex = trimmed.IndexOf(commandName, StringComparison.OrdinalIgnoreCase);
        if (commandIndex < 0)
        {
            throw new FormatException($"The server response did not contain the {commandName} command header.");
        }

        var bodyStart = commandIndex + commandName.Length;
        return trimmed[bodyStart..].TrimStart(' ', '\t', '\r', '\n');
    }

    private static string RemoveTrailingComma(string row)
    {
        var trimmed = row.Trim();
        return trimmed.EndsWith(',') ? trimmed[..^1] : trimmed;
    }

    private static string[] SplitRow(string row)
    {
        return RemoveTrailingComma(row).Split(',').Select(value => value.Trim()).ToArray();
    }
}
