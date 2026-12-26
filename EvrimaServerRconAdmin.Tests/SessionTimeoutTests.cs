using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Evrima_Server_RCON_Admin;
using Evrima_Server_RCON_Admin.Networking;
using Xunit;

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

    [Fact]
    public void ErrorText_DistinguishesUnsentFromTimedOutRequests()
    {
        var getQueryError = typeof(Form1).GetMethod("GetQueryError", BindingFlags.Static | BindingFlags.NonPublic)!;
        string Describe(Exception exception) => (string)getQueryError.Invoke(null, [exception, "Kick"])!;

        Assert.Equal("Unavailable: the Kick request was not sent because the connection was busy. Try again.", Describe(new LocalRconCommandNotSentException("unsent")));
        Assert.Equal("Unavailable: the Kick request timed out.", Describe(new LocalRconTimeoutException("sent")));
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
