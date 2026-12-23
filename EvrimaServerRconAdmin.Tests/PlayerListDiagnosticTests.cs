using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;

namespace EvrimaServerRconAdmin.Tests;

public sealed class PlayerListDiagnosticTests
{
    [Fact]
    public void ParsePlayerList_PreservesIdentifiersFromExistingTwoRowResponseShape()
    {
        const string response = "[2026.04.01-00.00.00] PlayerList\nEOS-123,76561190000000001\nFirst Player,Second Player";

        var players = EvrimaRconResponseParser.ParsePlayerList(response);

        Assert.Collection(
            players,
            first =>
            {
                Assert.Equal("EOS-123", first.PlayerId);
                Assert.Equal("First Player", first.PlayerName);
            },
            second =>
            {
                Assert.Equal("76561190000000001", second.PlayerId);
                Assert.Equal("Second Player", second.PlayerName);
            });
    }

    [Theory]
    [InlineData("PlayerList\n76561190000000000,\nExamplePlayer,\n")]
    [InlineData("PlayerList\r\n76561190000000000,\r\nExamplePlayer,\r\n")]
    public void ParsePlayerList_ParsesSeparateRowsWithTrailingCommas(string response)
    {
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList(response));

        Assert.Equal("76561190000000000", player.PlayerId);
        Assert.Equal("ExamplePlayer", player.PlayerName);
    }

    [Fact]
    public void ParsePlayerList_PairsMultiplePlayersAcrossSeparateRows()
    {
        const string response = "PlayerList\nEOS-FICTIONAL-1,EOS-FICTIONAL-2,\nFirstExample,SecondExample,\n";

        Assert.Equal(
            [("EOS-FICTIONAL-1", "FirstExample"), ("EOS-FICTIONAL-2", "SecondExample")],
            EvrimaRconResponseParser.ParsePlayerList(response).Select(player => (player.PlayerId, player.PlayerName)));
    }

    [Theory]
    [InlineData("PlayerList\nEOS-FICTIONAL-1,,\nExamplePlayer,\n")]
    [InlineData("PlayerList\nEOS-FICTIONAL-1,EOS-FICTIONAL-2,\nExamplePlayer,\n")]
    public void ParsePlayerList_RejectsIncompleteSeparateRows(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Fact]
    public void ParsePlayerList_ParsesObservedSinglePlayerPair()
    {
        var players = EvrimaRconResponseParser.ParsePlayerList("PlayerList76561190000000000,ExamplePlayer,");

        var player = Assert.Single(players);
        Assert.Equal("76561190000000000", player.PlayerId);
        Assert.Equal("ExamplePlayer", player.PlayerName);
    }

    [Fact]
    public void ParsePlayerList_ParsesMultiplePlayerPairs()
    {
        const string response = "PlayerList76561190000000000,ExamplePlayer,EOS-FICTIONAL-2,SecondExample,";

        Assert.Collection(
            EvrimaRconResponseParser.ParsePlayerList(response),
            first =>
            {
                Assert.Equal("76561190000000000", first.PlayerId);
                Assert.Equal("ExamplePlayer", first.PlayerName);
            },
            second =>
            {
                Assert.Equal("EOS-FICTIONAL-2", second.PlayerId);
                Assert.Equal("SecondExample", second.PlayerName);
            });
    }

    [Fact]
    public void ParsePlayerList_IgnoresOnlyTheTrailingEmptyField()
    {
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList("PlayerListEOS-FICTIONAL-1,ExamplePlayer,"));

        Assert.Equal("EOS-FICTIONAL-1", player.PlayerId);
        Assert.Equal("ExamplePlayer", player.PlayerName);
    }

    [Theory]
    [InlineData("PlayerList")]
    [InlineData("[2026.04.01-00.00.00] PlayerList\r\n")]
    public void ParsePlayerList_ReturnsEmptyForHeaderOnlyResponse(string response)
    {
        Assert.Empty(EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Theory]
    [InlineData("PlayerListEOS-FICTIONAL-1,")]
    [InlineData("PlayerList,ExamplePlayer,")]
    [InlineData("PlayerListEOS-FICTIONAL-1,ExamplePlayer,EOS-FICTIONAL-2,")]
    public void ParsePlayerList_RejectsMissingPairValues(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Theory]
    [InlineData("unrecognized response")]
    [InlineData("NotPlayerListID-1,Name-1")]
    [InlineData("PlayerListID-ONLY")]
    [InlineData("PlayerListID-1,Name-1,,Name-2")]
    public void ParsePlayerList_RejectsMalformedFlatResponses(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Fact]
    public void ParsePlayerList_RejectsUnrecognizedRowsInsteadOfInventingPlayers()
    {
        const string response = "PlayerList\nName: First Player, PlayerID: EOS-123";

        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Fact]
    public void MergePlayerDetails_PreservesNamesAndIdentifiersWhenDetailsAreMissing()
    {
        var player = new ServerPlayer("EOS-123", "ConnectedPlayer");

        var result = Assert.Single(PlayerListDisplayData.MergeDetails([player], Array.Empty<ServerPlayer>()));

        Assert.Equal("EOS-123", result.PlayerId);
        Assert.Equal("ConnectedPlayer", result.PlayerName);
    }

    [Fact]
    public void MergePlayerDetails_EnrichesMatchingPlayersWithoutReplacingNamesOrIdentifiers()
    {
        var player = new ServerPlayer("EOS-123", "ConnectedPlayer");
        var details = new ServerPlayer("eos-123", "Different detail name", Dinosaur: "Ceratosaurus", Growth: 0.5);

        var result = Assert.Single(PlayerListDisplayData.MergeDetails([player], [details]));

        Assert.Equal("EOS-123", result.PlayerId);
        Assert.Equal("ConnectedPlayer", result.PlayerName);
        Assert.Equal("Ceratosaurus", result.Dinosaur);
        Assert.Equal(0.5, result.Growth);
    }

    [Fact]
    public void DiagnosticReportIncludesCompletionLengthAndParserResultWithoutPlayerValues()
    {
        const string response = "PlayerList\nEOS-123,76561190000000001\nFirst Player,Second Player";

        var report = PlayerListDiagnosticReport.Create(true, response, false, "Expected player ID and name rows.");

        Assert.Contains("PlayerList request completed: True", report);
        Assert.Contains($"Response length: {response.Length} characters", report);
        Assert.Contains("Parser: failure (Expected player ID and name rows.)", report);
        Assert.Contains("[redacted]", report);
        Assert.Contains("Line 2: [redacted]", report);
        Assert.DoesNotContain("EOS-123", report);
        Assert.DoesNotContain("76561190000000001", report);
        Assert.DoesNotContain("First Player", report);
        Assert.DoesNotContain("Second Player", report);
    }

    [Fact]
    public void DiagnosticReportShowsRequestFailureWithoutClaimingAnEmptyList()
    {
        var report = PlayerListDiagnosticReport.Create(false, null, null, null);

        Assert.Contains("PlayerList request completed: False", report);
        Assert.Contains("Response length: not received", report);
        Assert.Contains("Parser: not run", report);
        Assert.Contains("[no response received]", report);
        Assert.DoesNotContain("0 players", report);
    }
}