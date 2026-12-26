using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Networking;
using Xunit;
using static EvrimaServerRconAdmin.Tests.ConnectionStatusIndicatorTests;

namespace EvrimaServerRconAdmin.Tests;

public sealed class WhitelistRefreshButtonTests
{
    [Theory]
    [InlineData("Dashboard")]
    [InlineData("Players")]
    [InlineData("Messaging")]
    [InlineData("ServerControls")]
    public void RefreshButton_IsRestored_WhenLeavingWhitelistWhileLoading(string nextPage) => RunOnStaThread(() =>
    {
        var session = new FakeSession { Gate = new TaskCompletionSource() };
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowWhitelistPage");
        Assert.False(RefreshButton(form).Enabled);

        Invoke(form, $"Show{nextPage}Page");
        Assert.True(RefreshButton(form).Enabled);

        session.Gate.SetResult();
        Assert.True(RefreshButton(form).Enabled);
    });

    [Fact]
    public void RefreshButton_IsRestored_WhenLeavingWhitelistAfterConnectionIsLost() => RunOnStaThread(() =>
    {
        var session = new FakeSession { DropOnNextRequest = true };
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowWhitelistPage");
        Assert.False(RefreshButton(form).Enabled);

        Invoke(form, "ShowPlayersPage");

        Assert.True(RefreshButton(form).Enabled);
    });

    [Fact]
    public void RefreshButton_IsEnabledOnWhitelist_AfterRequestErrorWithoutDisconnect() => RunOnStaThread(() =>
    {
        var session = new FakeSession { RequestError = new LocalRconTimeoutException("Timed out.") };
        using var form = CreateConnectedForm(session);

        Invoke(form, "ShowWhitelistPage");

        Assert.True(RefreshButton(form).Enabled);
    });

    [Fact]
    public void RefreshButton_StaysDisabledOnWhitelist_WhileDisconnected() => RunOnStaThread(() =>
    {
        var session = new FakeSession { DropOnNextRequest = true };
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowWhitelistPage");
        Invoke(form, "ShowDashboardPage");

        Invoke(form, "ShowWhitelistPage");

        Assert.False(RefreshButton(form).Enabled);
    });

    [Fact]
    public void RefreshButton_StaysDisabled_WhenLeavingAnotherPageWhileLoading() => RunOnStaThread(() =>
    {
        var session = new FakeSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowPlayersPage");
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = Refresh(form);

        Invoke(form, "ShowDashboardPage");
        Assert.False(RefreshButton(form).Enabled);
        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        Assert.True(RefreshButton(form).Enabled);
    });

    private static Button RefreshButton(Form1 form) => (Button)Field("_dashboardRefreshButton").GetValue(form)!;
}
