using System.Text.RegularExpressions;
using System.Globalization;
using Evrima_Server_RCON_Admin.Models;

namespace Evrima_Server_RCON_Admin.Utilities;

public static class EvrimaRconResponseParser
{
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
            var fields = SplitCsvRow(RemoveTrailingComma(lines[0]));
            if (fields.Any(field =>
                field.StartsWith("Name:", StringComparison.OrdinalIgnoreCase) ||
                field.StartsWith("PlayerID:", StringComparison.OrdinalIgnoreCase)))
            {
                throw new FormatException("The server returned a structured PlayerList row instead of positional ID/name pairs.");
            }

            if (fields.Count == 0 || fields.Count % 2 != 0)
            {
                throw new FormatException("The server returned an incomplete PlayerList ID/name pair.");
            }

            return Enumerable.Range(0, fields.Count / 2)
                .Select(index => new ServerPlayer(fields[index * 2], fields[index * 2 + 1]))
                .ToArray();
        }

        if (lines.Count != 2)
        {
            throw new FormatException("The server returned an invalid PlayerList response. Expected player ID/name pairs or separate ID and name rows.");
        }

        var playerIds = SplitCsvRow(RemoveTrailingComma(lines[0]));
        var playerNames = SplitCsvRow(RemoveTrailingComma(lines[1]));
        if (playerIds.Count != playerNames.Count)
        {
            throw new FormatException("The server returned different numbers of player IDs and names.");
        }

        return playerIds.Select((id, index) => new ServerPlayer(id, playerNames[index])).ToArray();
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
        foreach (var rawLine in response.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("[", StringComparison.Ordinal) ||
                line.Equals("PlayerData", StringComparison.OrdinalIgnoreCase) ||
                line.Equals("PlayerDataEnd", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in SplitPlayerDataFields(line))
            {
                var separator = field.IndexOf(':');
                if (separator > 0)
                {
                    fields[field[..separator].Trim()] = field[(separator + 1)..].Trim();
                }
            }

            if (fields.Count == 0)
            {
                throw new FormatException("The server returned an invalid GetPlayerData player row.");
            }

            var name = GetPlayerDataField(fields, "Name");
            var playerId = GetPlayerDataField(fields, "PlayerID");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(playerId))
            {
                throw new FormatException("A GetPlayerData player row did not include a name and identifier.");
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

    private static List<string> SplitCsvRow(string row)
    {
        if (string.IsNullOrWhiteSpace(row))
        {
            return [];
        }

        var values = row.Split(',').Select(value => value.Trim()).ToList();
        if (values.Any(string.IsNullOrWhiteSpace))
        {
            throw new FormatException("The server returned an empty player ID or name field.");
        }

        return values;
    }
}
