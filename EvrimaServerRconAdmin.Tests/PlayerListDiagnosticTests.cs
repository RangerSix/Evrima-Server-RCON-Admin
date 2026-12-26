using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;

namespace EvrimaServerRconAdmin.Tests;

public sealed class PlayerListDiagnosticTests
{
    [Fact]
    public void ParsePlayerList_PreservesIdentifiersFromExistingTwoRowResponseShape()
    {
        const string response = "[2026.04.01-00.00.00] PlayerList\n76561190000000001,76561190000000002,\nFirst Player,Second Player,";

        var players = EvrimaRconResponseParser.ParsePlayerList(response);

        Assert.Collection(
            players,
            first =>
            {
                Assert.Equal("76561190000000001", first.PlayerId);
                Assert.Equal("First Player", first.PlayerName);
            },
            second =>
            {
                Assert.Equal("76561190000000002", second.PlayerId);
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
        const string response = "PlayerList\n76561190000000001,76561190000000002,\nFirstExample,SecondExample,\n";

        Assert.Equal(
            [("76561190000000001", "FirstExample"), ("76561190000000002", "SecondExample")],
            EvrimaRconResponseParser.ParsePlayerList(response).Select(player => (player.PlayerId, player.PlayerName)));
    }

    [Fact]
    public void ParsePlayerList_RejectsEmptyIdentifierField()
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList("PlayerList\n76561190000000001,,\nExamplePlayer,\n"));
    }

    [Fact]
    public void ParsePlayerList_LeavesIdentitiesUnresolvedWhenNamesAreMissing()
    {
        var players = EvrimaRconResponseParser.ParsePlayerList("PlayerList\n76561190000000001,76561190000000002,\nExamplePlayer,\n");

        Assert.Equal(2, players.Count);
        Assert.All(players, player => Assert.False(player.IsIdentityResolved));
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
    public void ParsePlayerList_RejectsSeveralPairsOnOneLine()
    {
        const string response = "PlayerList76561190000000000,ExamplePlayer,76561190000000002,SecondExample,";

        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(response));
    }

    [Fact]
    public void ParsePlayerList_IgnoresOnlyTheTrailingEmptyField()
    {
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList("PlayerList76561190000000001,ExamplePlayer,"));

        Assert.Equal("76561190000000001", player.PlayerId);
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
    public void MergePlayerDetails_EnrichesMatchingPlayers()
    {
        var player = new ServerPlayer("76561190000000001", "ConnectedPlayer");
        var details = new ServerPlayer("76561190000000001", "ConnectedPlayer", Dinosaur: "Ceratosaurus", Growth: 0.5);

        var result = Assert.Single(PlayerListDisplayData.MergeDetails([player], [details]));

        Assert.True(result.IsIdentityResolved);
        Assert.Equal("76561190000000001", result.PlayerId);
        Assert.Equal("ConnectedPlayer", result.PlayerName);
        Assert.Equal("Ceratosaurus", result.Dinosaur);
        Assert.Equal(0.5, result.Growth);
    }
}