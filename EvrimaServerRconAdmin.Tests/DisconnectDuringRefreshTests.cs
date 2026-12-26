using System.Reflection;
using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Networking;
using Xunit;
using static EvrimaServerRconAdmin.Tests.ConnectionStatusIndicatorTests;
using static EvrimaServerRconAdmin.Tests.SessionTimeoutTests;

namespace EvrimaServerRconAdmin.Tests;

public sealed class DisconnectDuringRefreshTests
{
    [Theory]
    [InlineData("Dashboard", false)]
    [InlineData("Players", false)]
    [InlineData("Messaging", false)]
    [InlineData("ServerControls", false)]
    [InlineData("Whitelist", false)]
    [InlineData("Dashboard", true)]
    [InlineData("Players", true)]
    [InlineData("Messaging", true)]
    [InlineData("ServerControls", true)]
    [InlineData("Whitelist", true)]
    public void DisconnectDuringRefresh_IgnoresLateResult(string page, bool requestFails) => RunOnStaThread(() =>
    {
        var session = CreateSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, $"Show{page}Page");
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = Refresh(form);

        Disconnect(form);
        var expected = Snapshot(form);
        var requests = session.RequestCount;
        session.DropOnNextRequest = requestFails;
        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        Assert.Equal(requests, session.RequestCount);
        Assert.Equal(expected, Snapshot(form));
    });

    [Theory]
    [InlineData("Dashboard")]
    [InlineData("Players")]
    public void DisconnectDuringSecondRequest_IgnoresLateResult(string page) => RunOnStaThread(() =>
    {
        var session = CreateSession();
        using var form = CreateConnectedForm(session);
        Invoke(form, $"Show{page}Page");
        var first = new TaskCompletionSource();
        session.Gate = first;
        var refresh = Refresh(form);
        var second = new TaskCompletionSource();
        session.Gate = second;
        first.SetResult();
        Assert.Equal(2, session.RequestCount);

        Disconnect(form);
        var expected = Snapshot(form);
        second.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        Assert.Equal(expected, Snapshot(form));
    });

    [Theory]
    [InlineData("Dashboard")]
    [InlineData("Players")]
    [InlineData("Messaging")]
    [InlineData("ServerControls")]
    [InlineData("Whitelist")]
    public void LateResult_DoesNotUpdateTheUiOfANewConnection(string page) => RunOnStaThread(() =>
    {
        var oldSession = CreateSession();
        using var form = CreateConnectedForm(oldSession);
        Invoke(form, $"Show{page}Page");
        var gate = new TaskCompletionSource();
        oldSession.Gate = gate;
        var refresh = Refresh(form);
        Disconnect(form);
        var newSession = new FakeSession();
        Connect(form, newSession);
        Invoke(form, $"Show{page}Page");
        var expected = Snapshot(form);
        var newRequests = newSession.RequestCount;

        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        Assert.Equal(newRequests, newSession.RequestCount);
        Assert.Equal(expected, Snapshot(form));
    });

    [Fact]
    public void WhitelistStatusRefreshAfterCommand_IsSkippedWhenAlreadyDisconnected() => RunOnStaThread(() =>
    {
        var session = CreateSession();
        using var form = CreateConnectedForm(session);
        var service = Field("_whitelistManagementService").GetValue(form)!;
        Disconnect(form);
        var expected = Snapshot(form);

        RefreshWhitelistAfterCommand(form, session, service).GetAwaiter().GetResult();

        Assert.Equal(0, session.RequestCount);
        Assert.Equal(expected, Snapshot(form));
    });

    [Fact]
    public void WhitelistStatusRefreshAfterCommand_IgnoresLateResult() => RunOnStaThread(() =>
    {
        var session = CreateSession();
        using var form = CreateConnectedForm(session);
        var service = Field("_whitelistManagementService").GetValue(form)!;
        var gate = new TaskCompletionSource();
        session.Gate = gate;
        var refresh = RefreshWhitelistAfterCommand(form, session, service);
        Disconnect(form);
        var expected = Snapshot(form);

        gate.SetResult();

        Assert.True(refresh.IsCompleted);
        refresh.GetAwaiter().GetResult();
        Assert.Equal(expected, Snapshot(form));
    });

    [Theory]
    [InlineData("Dashboard")]
    [InlineData("Players")]
    [InlineData("Messaging")]
    [InlineData("ServerControls")]
    [InlineData("Whitelist")]
    public void DisconnectDuringRefresh_WithRealSession_CompletesCleanly(string page) => RunOnStaThread(() =>
    {
        using var server = new FakeRconServer();
        var session = new EvrimaLocalRconSession(server.Port, FakeRconServer.Password, TimeSpan.FromSeconds(5));
        session.ConnectAndVerifyAsync(CancellationToken.None).GetAwaiter().GetResult();
        using var form = CreateConnectedForm(session);
        server.ResponseDelay = Timeout.InfiniteTimeSpan;
        Invoke(form, $"Show{page}Page");
        // Showing the Whitelist page starts its own refresh; the other pages wait for the button.
        var refresh = page == "Whitelist" ? Task.CompletedTask : Refresh(form);
        Assert.True(SpinWait.SpinUntil(() => server.CommandCount == 2, TimeSpan.FromSeconds(5)));

        Disconnect(form);
        var expected = Snapshot(form);

        refresh.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        // Gives the Whitelist page's untracked refresh time to finish.
        Thread.Sleep(250);
        Assert.Equal(2, server.CommandCount);
        Assert.Equal(expected, Snapshot(form));
    });

    private static FakeSession CreateSession()
    {
        var session = new FakeSession();
        session.Players.Add(new ServerPlayer("EOS-1", "Rex"));
        return session;
    }

    private static void Disconnect(Form1 form) => ((Task)Invoke(form, "DisconnectAndReturnAsync")!).GetAwaiter().GetResult();

    private static Task RefreshWhitelistAfterCommand(Form1 form, ILocalRconSession session, object service) =>
        (Task)typeof(Form1).GetMethod("TryRefreshWhitelistStatusAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, [session, service])!;

    // Everything a late result could change: visible controls plus the state kept between pages.
    private static string Snapshot(Form1 form)
    {
        var lines = new List<string>
        {
            $"last communication: {Field("_lastSuccessfulCommunication").GetValue(form):O}",
            $"whitelist status: {Field("_whitelistStatus").GetValue(form)}",
            $"whitelist history: {((System.Collections.ICollection)Field("_whitelistActivityHistory").GetValue(form)!).Count}",
            $"known players: {((System.Collections.ICollection)Field("_knownPlayers").GetValue(form)!).Count}"
        };
        Add(form);
        return string.Join(Environment.NewLine, lines);

        void Add(Control control)
        {
            var content = control switch
            {
                DataGridView grid => $"rows={(grid.DataSource as BindingSource)?.Count}",
                ComboBox picker => $"items={(picker.DataSource as List<ServerPlayer>)?.Count}",
                _ => control.Text
            };
            lines.Add($"{control.GetType().Name} '{content}' enabled={control.Enabled} color={control.ForeColor.ToArgb()}");
            foreach (Control child in control.Controls)
            {
                Add(child);
            }
        }
    }
}
