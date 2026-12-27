using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Networking;
using Evrima_Server_RCON_Admin.Services;
using Xunit;
using static EvrimaServerRconAdmin.Tests.ConnectionStatusIndicatorTests;

namespace EvrimaServerRconAdmin.Tests;

public sealed class SessionTimeoutTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task QueuedCommand_GetsFullResponseTimeoutAfterWaiting()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        server.ResponseDelay = Timeout * 0.6;

        var refresh = session.GetServerDetailsAsync(CancellationToken.None);
        var save = session.SaveServerAsync(null, CancellationToken.None);
        await Task.WhenAll(refresh, save);

        Assert.True(session.IsConnected);
        Assert.Equal(3, server.CommandCount);
    }

    [Fact]
    public async Task LockWait_UsesTheSameLimitAsTheResponseTimeout()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        var commandLock = CommandLock(session);
        await commandLock.WaitAsync();

        var elapsed = Stopwatch.StartNew();
        await Assert.ThrowsAsync<LocalRconCommandNotSentException>(
            () => session.GetServerDetailsAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.InRange(elapsed.Elapsed, Timeout * 0.9, Timeout * 3);
        commandLock.Release();
    }

    [Fact]
    public async Task QueuedCommandThatTimesOut_IsNeverSent_AndSessionStaysConnected()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        server.ResponseDelay = Timeout * 0.7;

        var first = session.GetServerDetailsAsync(CancellationToken.None);
        var second = session.GetServerDetailsAsync(CancellationToken.None);
        var kick = session.KickPlayerAsync("EOS-1", "reason", CancellationToken.None);

        var error = await Assert.ThrowsAsync<LocalRconCommandNotSentException>(() => kick);
        Assert.Contains("was not sent", error.Message);
        await Task.WhenAll(first, second);
        Assert.True(session.IsConnected);

        server.ResponseDelay = TimeSpan.Zero;
        await session.GetServerDetailsAsync(CancellationToken.None);
        await Task.Delay(Timeout * 0.5);
        // Verification, first, second and the final request; the kick never arrives.
        Assert.Equal(4, server.CommandCount);
        Assert.Equal(1, CommandLock(session).CurrentCount);
    }

    [Theory]
    [InlineData(PlayerAdministrationAction.Kick, true)]
    [InlineData(PlayerAdministrationAction.Ban, true)]
    [InlineData(PlayerAdministrationAction.Kick, false)]
    [InlineData(PlayerAdministrationAction.Ban, false)]
    public void ErrorText_DistinguishesUnsentFromTimedOutRequests(PlayerAdministrationAction action, bool unsent) => RunOnStaThread(() =>
    {
        LocalRconTimeoutException timeout = unsent ? new LocalRconCommandNotSentException("busy") : new LocalRconTimeoutException("timeout");
        var (status, activity) = PresentError(action, timeout);
        string expected = unsent
            ? $"Unavailable: the {action} request was not sent because the connection was busy. Try again."
            : "Outcome unknown. The server may have applied the action. Verify before retrying.";
        Assert.Multiple(
            () => Assert.Equal(expected, status),
            () => Assert.Contains(expected, activity),
            () => Assert.Contains(unsent ? $"{action} request failed" : $"{action} request timed out", activity));
        if (!unsent)
        {
            Assert.DoesNotContain("failed", activity, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Try again", activity, StringComparison.OrdinalIgnoreCase);
        }
    });

    [Theory]
    [InlineData(PlayerAdministrationAction.Kick, false)]
    [InlineData(PlayerAdministrationAction.Ban, false)]
    [InlineData(PlayerAdministrationAction.Kick, true)]
    [InlineData(PlayerAdministrationAction.Ban, true)]
    public async Task ConnectionLoss_DistinguishesAdapterInvocation(PlayerAdministrationAction action, bool invoked)
    {
        await using var session = new EvrimaLocalRconSession(12345, "fixture", Timeout);
        var adapter = new LosingAdapter(invoked);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var client = typeof(EvrimaLocalRconSession).GetField("_client", flags)!;
        ((IRconTransport)client.GetValue(session)!).Dispose();
        client.SetValue(session, adapter);
        typeof(EvrimaLocalRconSession).GetField("_isAuthenticated", flags)!.SetValue(session, true);

        var error = await Assert.ThrowsAsync<LocalRconConnectionException>(() => action == PlayerAdministrationAction.Kick
            ? session.KickPlayerAsync("10000000000000001", "fixture", CancellationToken.None)
            : session.BanPlayerAsync("10000000000000001", "fixture", CancellationToken.None));
        Assert.Equal(invoked ? 1 : 0, adapter.Calls);
        RunOnStaThread(() =>
        {
            var (status, activity) = PresentError(action, error);
            if (!invoked)
            {
                Assert.Equal("Unavailable: The local RCON session disconnected before the command could be sent.", status);
                Assert.Contains(status, activity);
                Assert.DoesNotContain("Outcome unknown", activity);
                return;
            }
            const string expected = "Outcome unknown. The server may have applied the action. Verify before retrying.";
            Assert.Multiple(
                () => Assert.Equal(expected, status),
                () => Assert.Contains(expected, activity),
                () => Assert.Contains($"{action} connection lost", activity),
                () => Assert.DoesNotContain("failed", activity, StringComparison.OrdinalIgnoreCase));
        });
    }

    private sealed class LosingAdapter(bool invoked) : IRconTransport
    {
        private int checks;
        public int Calls { get; private set; }
        public bool IsConnected => invoked || ++checks == 1; // Lose connection at the post-lock check.
        public Task<bool> ConnectAsync(CancellationToken token) => throw new NotSupportedException();
        public Task<string> SendCommandAsync(TheIsleEvrimaRconClient.EvrimaRconCommand command, string argument, CancellationToken token)
        {
            Calls++;
            throw new IOException("fixture disconnect");
        }
        public void Dispose() { }
    }

    private static (string Status, string Activity) PresentError(PlayerAdministrationAction action, Exception error)
    {
        var session = new FakeSession();
        session.Players.Add(new("10000000000000001", "Fixture"));
        using var form = CreateConnectedForm(session);
        Invoke(form, "ShowPlayersPage");
        Refresh(form).GetAwaiter().GetResult();
        var grid = (DataGridView)Field("_playerGrid").GetValue(form)!;
        grid.Rows[0].Selected = true;
        ((TextBox)Field("_playerAdministrationReason").GetValue(form)!).Text = "fixture";
        Field("_playerAdministrationService").SetValue(form, new PlayerAdministrationService(new PresentationStub(error)));
        var execute = typeof(Form1).GetMethod("ExecutePlayerAdministrationAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((Task)execute.Invoke(form, [action])!).GetAwaiter().GetResult();
        return (((Label)Field("_playersResultStatus").GetValue(form)!).Text, ((List<string>)Field("_activityHistory").GetValue(form)!)[^1]);
    }

    // Replay the session exception before the modal dialog to exercise presentation separately.
    private sealed class PresentationStub(Exception error) : IPlayerAdministrationRconService
    {
        public bool IsConnected => throw error;
        public Task<string> KickPlayerAsync(string playerId, string reason, CancellationToken token) => throw new NotSupportedException();
        public Task<string> BanPlayerAsync(string playerId, string reason, CancellationToken token) => throw new NotSupportedException();
    }

    [Fact]
    public async Task CancellingQueuedCommand_DoesNotSendOrDisconnect()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        var commandLock = CommandLock(session);
        await commandLock.WaitAsync();
        using var cancellation = new CancellationTokenSource();

        var request = session.GetServerDetailsAsync(cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);

        Assert.True(session.IsConnected);
        Assert.Equal(1, server.CommandCount);

        commandLock.Release();
        await session.GetServerDetailsAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SlowResponse_StillTimesOutAndDisconnects()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        server.ResponseDelay = System.Threading.Timeout.InfiniteTimeSpan;

        var inFlight = session.GetServerDetailsAsync(CancellationToken.None);
        await Task.Delay(Timeout * 0.5);
        var queued = session.GetServerDetailsAsync(CancellationToken.None);

        var error = await Assert.ThrowsAsync<LocalRconTimeoutException>(() => inFlight);
        Assert.Contains("timed out after 1 seconds", error.Message);
        await Assert.ThrowsAsync<LocalRconConnectionException>(() => queued);
        Assert.False(session.IsConnected);
        Assert.Equal(2, server.CommandCount);
    }

    [Fact]
    public async Task CancellingSentCommand_StillDisconnects()
    {
        using var server = new FakeRconServer();
        await using var session = await ConnectAsync(server, Timeout);
        server.ResponseDelay = System.Threading.Timeout.InfiniteTimeSpan;
        using var cancellation = new CancellationTokenSource();

        var request = session.GetServerDetailsAsync(cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);

        Assert.False(session.IsConnected);
    }

    private static async Task<EvrimaLocalRconSession> ConnectAsync(FakeRconServer server, TimeSpan timeout)
    {
        var session = new EvrimaLocalRconSession(server.Port, FakeRconServer.Password, timeout);
        await session.ConnectAndVerifyAsync(CancellationToken.None);
        return session;
    }

    private static SemaphoreSlim CommandLock(EvrimaLocalRconSession session) =>
        (SemaphoreSlim)typeof(EvrimaLocalRconSession).GetField("_commandLock", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;

    // Speaks just enough of the Evrima RCON protocol on loopback for the real client library.
    internal sealed class FakeRconServer : IDisposable
    {
        public const string Password = "test-password";
        private const byte AuthPacket = 0x01;
        private const byte CommandPacket = 0x02;
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _shutdown = new();
        private int _commandCount;

        public FakeRconServer()
        {
            _listener.Start();
            _ = AcceptAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public int CommandCount => Volatile.Read(ref _commandCount);
        public TimeSpan ResponseDelay { get; set; }

        public void Dispose()
        {
            _shutdown.Cancel();
            _listener.Stop();
        }

        private async Task AcceptAsync()
        {
            try
            {
                while (true)
                {
                    // The session opens a probe connection before the authenticated one.
                    _ = ServeAsync(await _listener.AcceptTcpClientAsync(_shutdown.Token));
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var stream = client.GetStream();
                    var buffer = new byte[4096];
                    while (await stream.ReadAsync(buffer, _shutdown.Token) > 0)
                    {
                        string response;
                        if (buffer[0] == AuthPacket)
                        {
                            response = "Password Accepted";
                        }
                        else if (buffer[0] == CommandPacket)
                        {
                            Interlocked.Increment(ref _commandCount);
                            await Task.Delay(ResponseDelay, _shutdown.Token);
                            response = "ServerDetails ServerName: Test, bServerWhitelist: true";
                        }
                        else
                        {
                            return;
                        }

                        await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _shutdown.Token);
                    }
                }
                catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
                {
                }
            }
        }
    }
}
