using System.Text;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;
using static EvrimaServerRconAdmin.Tests.RconProtocolFixtures;

namespace EvrimaServerRconAdmin.Tests;

public sealed class ObservedPlayerResponseTests
{
    [Theory]
    [InlineData(EmptyRoster, 12, 2, 0, '\n')]
    [InlineData(SingleRoster, 41, 2, 2, ',')]
    [InlineData(EmptyDetails, 47, 2, 0, '\n')]
    [InlineData(SingleDetails, 470, 3, 26, '\n')]
    public void FixtureMatchesSummary(string frame, int size, int lines, int commas, char last)
    {
        Assert.Equal(size, Encoding.UTF8.GetByteCount(frame));
        Assert.Equal(lines, frame.Count(c => c == '\n'));
        Assert.Equal(commas, frame.Count(c => c == ','));
        Assert.Equal(last, frame[^1]);
        Assert.DoesNotContain('\r', frame);
        Assert.DoesNotContain('\0', frame);
        Assert.Equal(frame.StartsWith("PlayerList", StringComparison.Ordinal) ? 0 : 22,
            frame.IndexOf("Player", StringComparison.Ordinal));
    }

    [Fact]
    public void BothRostersHaveTwoLineFeedsButOnlyOneEndsThere()
    {
        Assert.Empty(EvrimaRconResponseParser.ParsePlayerList(EmptyRoster));
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList(SingleRoster));
        Assert.Equal(Id, player.PlayerId);
        Assert.Equal("TestUser01", player.PlayerName);
        var prefix = SingleRoster[..(SingleRoster.LastIndexOf('\n') + 1)];
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParsePlayerList(prefix));
    }

    [Theory]
    [InlineData("First,Second,")]
    [InlineData("First,WithComma,Second,")]
    [InlineData("First,Sec")]
    [InlineData("First,")]
    public void SyntheticMultipleOrPartialNamesCannotVerifyTargetsByPosition(string names)
    {
        var players = EvrimaRconResponseParser.ParsePlayerList($"PlayerList\n{Id},76561198000000002,\n{names}");
        Assert.Equal(2, players.Count);
        Assert.All(players, player => Assert.False(player.IsIdentityResolved));
    }

    [Fact]
    public void ACommaCanEndAValidLookingPrefixInsideOneName()
    {
        var longer = SingleRoster + "Jr,";
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerList(longer));
        Assert.Equal("TestUser01,Jr", player.PlayerName);
        Assert.False(Assert.Single(EvrimaRconResponseParser.ParsePlayerList(longer[..^1])).IsIdentityResolved);
        Assert.StartsWith(SingleRoster, longer);
    }
}