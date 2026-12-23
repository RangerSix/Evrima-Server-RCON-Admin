using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Services;
using Evrima_Server_RCON_Admin.Utilities;
using Xunit;

namespace EvrimaServerRconAdmin.Tests;

public sealed class WhitelistManagementTests
{
    [Theory]
    [InlineData("true", WhitelistStatus.Enabled)]
    [InlineData("1", WhitelistStatus.Enabled)]
    [InlineData("enabled", WhitelistStatus.Enabled)]
    [InlineData("false", WhitelistStatus.Disabled)]
    [InlineData("0", WhitelistStatus.Disabled)]
    [InlineData("disabled", WhitelistStatus.Disabled)]
    [InlineData("unknown", WhitelistStatus.Unavailable)]
    public void ParseWhitelistStatus_DoesNotAssumeUnavailableIsDisabled(string value, WhitelistStatus expected)
    {
        var details = new ServerDetailsSnapshot(new Dictionary<string, string> { ["bServerWhitelist"] = value });

        Assert.Equal(expected, EvrimaRconResponseParser.ParseWhitelistStatus(details));
    }

    [Fact]
    public void ParseWhitelistStatus_ReturnsUnavailableWhenFieldIsMissing()
    {
        Assert.Equal(WhitelistStatus.Unavailable, EvrimaRconResponseParser.ParseWhitelistStatus(new ServerDetailsSnapshot(new Dictionary<string, string>())));
        Assert.Equal(WhitelistStatus.Unavailable, EvrimaRconResponseParser.ParseWhitelistStatus(null));
    }

    [Theory]
    [InlineData(true, "1")]
    [InlineData(false, "0")]
    public void WhitelistToggleFormatter_UsesDocumentedEnableAndDisableArguments(bool enabled, string expected)
    {
        Assert.Equal(expected, EvrimaCommandFormatter.FormatWhitelistToggle(enabled));
    }

    [Theory]
    [InlineData("EOS-123", true)]
    [InlineData("", false)]
    [InlineData("id,other", false)]
    [InlineData("id with space", false)]
    public void WhitelistIdentifierValidation_RejectsInvalidIdentifiers(string identifier, bool expected)
    {
        Assert.Equal(expected, EvrimaCommandInputValidator.TryValidateWhitelistIdentifier(identifier, out _, out _));
    }

    [Theory]
    [InlineData(" EOS-123 ", "EOS-123")]
    [InlineData("", null)]
    [InlineData("id,other", null)]
    [InlineData("id;other", null)]
    [InlineData("id|other", null)]
    [InlineData("id&other", null)]
    [InlineData("id\nother", null)]
    public void WhitelistIdentifierFormatter_TrimsValidValuesAndRejectsInvalidValues(string identifier, string? expected)
    {
        if (expected is null)
        {
            Assert.Throws<ArgumentException>(() => EvrimaCommandFormatter.FormatWhitelistIdentifier(identifier));
            return;
        }

        Assert.Equal(expected, EvrimaCommandFormatter.FormatWhitelistIdentifier(identifier));
    }

    [Fact]
    public async Task SetEnabledAsync_CancelledConfirmationDoesNotToggle()
    {
        var rcon = new MockWhitelistRconService();
        var service = new WhitelistManagementService(rcon);

        var result = await service.SetEnabledAsync(true, () => Task.FromResult(false), CancellationToken.None);

        Assert.True(result.WasCancelled);
        Assert.Equal(0, rcon.ToggleCalls);
    }

    [Theory]
    [InlineData(true, WhitelistStatus.Enabled)]
    [InlineData(false, WhitelistStatus.Disabled)]
    public async Task SetEnabledAsync_ConfirmsStatusUsingServerDetails(bool enabled, WhitelistStatus expectedStatus)
    {
        var rcon = new MockWhitelistRconService();
        var service = new WhitelistManagementService(rcon);

        var result = await service.SetEnabledAsync(enabled, () => Task.FromResult(true), CancellationToken.None);

        Assert.False(result.WasCancelled);
        Assert.Equal(enabled, rcon.LastEnabled);
        Assert.Equal(expectedStatus, result.Status);
        Assert.True(result.Confirmed);
        Assert.Contains("ServerDetails", result.StatusResponse);
    }

    [Fact]
    public async Task SetEnabledAsync_ReportsUnavailableWhenFollowUpStatusCannotBeRead()
    {
        var rcon = new MockWhitelistRconService { FailStatusRead = true };
        var service = new WhitelistManagementService(rcon);

        var result = await service.SetEnabledAsync(true, () => Task.FromResult(true), CancellationToken.None);

        Assert.Equal(WhitelistStatus.Unavailable, result.Status);
        Assert.False(result.Confirmed);
        Assert.NotNull(result.ErrorInformation);
        Assert.Equal("ToggleWhitelist response", result.CommandResponse);
    }

    [Fact]
    public async Task AddIdentifierAsync_FormatsIdentifierAndUsesAddCommand()
    {
        var rcon = new MockWhitelistRconService();
        var service = new WhitelistManagementService(rcon);

        var response = await service.AddIdentifierAsync(" EOS-123 ", () => Task.FromResult(true), CancellationToken.None);

        Assert.Equal("EOS-123", rcon.AddedIdentifier);
        Assert.Equal(1, rcon.AddCalls);
        Assert.Equal(0, rcon.RemoveCalls);
        Assert.Equal("AddWhitelistId response", response);
    }

    [Fact]
    public async Task RemoveIdentifierAsync_FormatsIdentifierAndUsesRemoveCommand()
    {
        var rcon = new MockWhitelistRconService();
        var service = new WhitelistManagementService(rcon);

        var response = await service.RemoveIdentifierAsync(" EOS-456 ", () => Task.FromResult(true), CancellationToken.None);

        Assert.Equal("EOS-456", rcon.RemovedIdentifier);
        Assert.Equal(1, rcon.RemoveCalls);
        Assert.Equal(0, rcon.AddCalls);
        Assert.Equal("RemoveWhitelistId response", response);
    }

    [Fact]
    public async Task IdentifierMutation_CancelledConfirmationDoesNotSubmitCommand()
    {
        var rcon = new MockWhitelistRconService();
        var service = new WhitelistManagementService(rcon);

        var response = await service.RemoveIdentifierAsync("EOS-123", () => Task.FromResult(false), CancellationToken.None);

        Assert.Null(response);
        Assert.Equal(0, rcon.RemoveCalls);
    }

    [Fact]
    public async Task IdentifierMutation_RejectsDuplicateSubmissionWhileRequestIsPending()
    {
        var responseSource = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var rcon = new MockWhitelistRconService { AddResponseSource = responseSource };
        var service = new WhitelistManagementService(rcon);

        var firstSubmission = service.AddIdentifierAsync("EOS-123", () => Task.FromResult(true), CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RemoveIdentifierAsync("EOS-456", () => Task.FromResult(true), CancellationToken.None));

        responseSource.SetResult("AddWhitelistId response");
        Assert.Equal("AddWhitelistId response", await firstSubmission);
        Assert.Equal(1, rcon.AddCalls);
        Assert.Equal(0, rcon.RemoveCalls);
    }

    [Fact]
    public async Task AddIdentifierAsync_ReportsDisconnectedRcon()
    {
        var service = new WhitelistManagementService(new MockWhitelistRconService { FailMutation = true });

        await Assert.ThrowsAsync<LocalRconConnectionException>(() =>
            service.AddIdentifierAsync("EOS-123", () => Task.FromResult(true), CancellationToken.None));
    }

    [Fact]
    public async Task AddIdentifierAsync_RejectsMalformedEmptyResponse()
    {
        var service = new WhitelistManagementService(new MockWhitelistRconService { MutationResponse = " " });

        await Assert.ThrowsAsync<LocalRconCommandException>(() =>
            service.AddIdentifierAsync("EOS-123", () => Task.FromResult(true), CancellationToken.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    public void ParseServerDetails_RejectsMalformedResponses(string response)
    {
        Assert.Throws<FormatException>(() => EvrimaRconResponseParser.ParseServerDetails(response));
    }

    [Fact]
    public void ParseServerDetails_RejectsUnsupportedResponse()
    {
        Assert.Throws<NotSupportedException>(() => EvrimaRconResponseParser.ParseServerDetails("Unknown command: ServerDetails"));
    }

    private sealed class MockWhitelistRconService : IWhitelistRconService
    {
        public int ToggleCalls { get; private set; }
        public int AddCalls { get; private set; }
        public int RemoveCalls { get; private set; }
        public bool? LastEnabled { get; private set; }
        public string? AddedIdentifier { get; private set; }
        public string? RemovedIdentifier { get; private set; }
        public bool FailStatusRead { get; init; }
        public bool FailMutation { get; init; }
        public string MutationResponse { get; init; } = "AddWhitelistId response";
        public TaskCompletionSource<string>? AddResponseSource { get; init; }
        public Task<ServerDetailsSnapshot> GetServerDetailsAsync(CancellationToken cancellationToken)
        {
            if (FailStatusRead)
            {
                return Task.FromException<ServerDetailsSnapshot>(new LocalRconConnectionException("Mock ServerDetails failure."));
            }

            var value = LastEnabled?.ToString().ToLowerInvariant() ?? "false";
            return Task.FromResult(new ServerDetailsSnapshot(new Dictionary<string, string> { ["bServerWhitelist"] = value }));
        }

        public Task<string> ToggleWhitelistAsync(bool enabled, CancellationToken cancellationToken)
        {
            ToggleCalls++;
            LastEnabled = enabled;
            return Task.FromResult("ToggleWhitelist response");
        }

        public Task<string> AddWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken)
        {
            AddCalls++;
            AddedIdentifier = playerIdentifier;
            if (FailMutation)
            {
                return Task.FromException<string>(new LocalRconConnectionException("Mock disconnected session."));
            }

            return AddResponseSource?.Task ?? Task.FromResult(MutationResponse);
        }

        public Task<string> RemoveWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken)
        {
            RemoveCalls++;
            RemovedIdentifier = playerIdentifier;
            if (FailMutation)
            {
                return Task.FromException<string>(new LocalRconConnectionException("Mock disconnected session."));
            }

            return Task.FromResult("RemoveWhitelistId response");
        }
    }
}
