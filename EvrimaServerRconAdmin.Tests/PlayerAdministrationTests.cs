using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Services;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;

namespace EvrimaServerRconAdmin.Tests;

public sealed class PlayerAdministrationTests
{
    private static readonly ServerPlayer SelectedPlayer = new("76561190000000001", "TestPlayer");

    [Fact]
    public void Validation_RequiresSelectedPlayer()
    {
        Assert.False(EvrimaCommandInputValidator.TryValidatePlayerAdministration((ServerPlayer?)null, "reason", out _, out var error));
        Assert.Contains("Select a player", error);
    }

    [Theory]
    [InlineData("", "reason")]
    [InlineData("bad,id", "reason")]
    [InlineData("valid-id", " ")]
    [InlineData("valid-id", "reason,with comma")]
    public void Validation_RejectsInvalidIdentifierOrReason(string playerId, string reason)
    {
        Assert.False(EvrimaCommandInputValidator.TryValidatePlayerAdministration(playerId, reason, out _, out _));
    }

    [Fact]
    public void Validation_TrimsValidIdentifierAndReason()
    {
        Assert.True(EvrimaCommandInputValidator.TryValidatePlayerAdministration(
            new ServerPlayer("  76561190000000001  ", "TestPlayer"), "  rule violation  ", out var normalizedReason, out var error));
        Assert.Equal("rule violation", normalizedReason);
        Assert.Empty(error);
    }

    [Fact]
    public void Formatter_UsesDocumentedIdentifierCommaReasonShape()
    {
        Assert.Equal("76561190000000001,rule violation", EvrimaCommandFormatter.FormatPlayerAdministrationCommand(SelectedPlayer, " rule violation "));
    }

    [Fact]
    public void Formatter_RejectsInvalidTargetOrReason()
    {
        Assert.Throws<ArgumentException>(() => EvrimaCommandFormatter.FormatPlayerAdministrationCommand("", "reason"));
    }

    [Fact]
    public void ParsePlayerData_ParsesDocumentedPlayerFields()
    {
        const string response =
            "[2026.04.01-00.00.00] PlayerData\n" +
            "Name: TestPlayer, PlayerID: 76561190000000001, Gender: Male, " +
            "Location: X=1234.500 Y=-5678.250 Z=300.000, Class: Tyrannosaurus, " +
            "Growth: 0.75, Health: 0.80, Stamina: 0.65, " +
            "MutationSlots: [1=None,2=Bulky], PrimeElder: false\nPlayerDataEnd";

        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerData(response));
        Assert.Equal("TestPlayer", player.PlayerName);
        Assert.Equal("76561190000000001", player.PlayerId);
        Assert.Equal("Tyrannosaurus", player.Dinosaur);
        Assert.Equal(0.75, player.Growth);
        Assert.Equal(0.80, player.Health);
        Assert.Equal(0.65, player.Stamina);
        Assert.Equal("X=1234.500 Y=-5678.250 Z=300.000", player.Location);
        Assert.Equal("75%", player.GrowthDisplay);
    }

    [Fact]
    public void ParsePlayerData_LeavesUnavailableFieldsEmpty()
    {
        var player = Assert.Single(EvrimaRconResponseParser.ParsePlayerData("Name: TestPlayer, PlayerID: 76561190000000001, Class: Ceratosaurus"));
        Assert.Null(player.Growth);
        Assert.Null(player.Health);
        Assert.Null(player.Stamina);
        Assert.Null(player.Location);
        Assert.Equal(string.Empty, player.GrowthDisplay);
    }

    [Fact]
    public async Task ExecuteAsync_CancelledConfirmationDoesNotSendCommand()
    {
        var rcon = new MockPlayerAdministrationRconService();
        var service = new PlayerAdministrationService(rcon);

        var result = await service.ExecuteAsync(PlayerAdministrationAction.Kick, SelectedPlayer, "reason", () => Task.FromResult(false), CancellationToken.None);

        Assert.Null(result);
        Assert.Equal(0, rcon.KickCalls);
        Assert.Equal(0, rcon.BanCalls);
    }

    [Theory]
    [InlineData(PlayerAdministrationAction.Kick)]
    [InlineData(PlayerAdministrationAction.Ban)]
    public async Task ExecuteAsync_ConfirmedActionSendsSelectedIdentifierAndReason(PlayerAdministrationAction action)
    {
        var rcon = new MockPlayerAdministrationRconService();
        var service = new PlayerAdministrationService(rcon);

        var response = await service.ExecuteAsync(action, SelectedPlayer, "rule violation", () => Task.FromResult(true), CancellationToken.None);

        Assert.Equal("accepted", response);
        Assert.Equal(SelectedPlayer.PlayerId, rcon.LastPlayerId);
        Assert.Equal("rule violation", rcon.LastReason);
        Assert.Equal(action == PlayerAdministrationAction.Kick ? 1 : 0, rcon.KickCalls);
        Assert.Equal(action == PlayerAdministrationAction.Ban ? 1 : 0, rcon.BanCalls);
    }

    [Fact]
    public async Task ExecuteAsync_PreventsConcurrentDuplicateSubmission()
    {
        var rcon = new MockPlayerAdministrationRconService();
        var service = new PlayerAdministrationService(rcon);
        var confirmationStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseConfirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstSubmission = service.ExecuteAsync(
            PlayerAdministrationAction.Kick,
            SelectedPlayer,
            "reason",
            async () =>
            {
                confirmationStarted.SetResult();
                return await releaseConfirmation.Task;
            },
            CancellationToken.None);

        await confirmationStarted.Task;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExecuteAsync(
            PlayerAdministrationAction.Kick,
            SelectedPlayer,
            "reason",
            () => Task.FromResult(true),
            CancellationToken.None));

        releaseConfirmation.SetResult(true);
        await firstSubmission;
        Assert.Equal(1, rcon.KickCalls);
    }

    private sealed class MockPlayerAdministrationRconService : IPlayerAdministrationRconService
    {
        public bool IsConnected { get; set; } = true;
        public int KickCalls { get; private set; }
        public int BanCalls { get; private set; }
        public string? LastPlayerId { get; private set; }
        public string? LastReason { get; private set; }

        public Task<string> KickPlayerAsync(string playerId, string reason, CancellationToken cancellationToken)
        {
            KickCalls++;
            LastPlayerId = playerId;
            LastReason = reason;
            return Task.FromResult("accepted");
        }

        public Task<string> BanPlayerAsync(string playerId, string reason, CancellationToken cancellationToken)
        {
            BanCalls++;
            LastPlayerId = playerId;
            LastReason = reason;
            return Task.FromResult("accepted");
        }
    }
}
