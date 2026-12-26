using System.Net;
using System.Net.Sockets;
using System.Text;
using Evrima_Server_RCON_Admin.Networking;
using Xunit;
using static EvrimaServerRconAdmin.Tests.RconProtocolFixtures;
using Command = TheIsleEvrimaRconClient.EvrimaRconCommand;

namespace EvrimaServerRconAdmin.Tests;

public sealed class FramedRconTransportTests
{
    // Deliberately different synthetic endings. No assumption about game server framing.
    private static readonly RconFraming Rules = new(
        new(0, s => s is Accepted or "Password Rejected"),
        new Dictionary<Command, ReplyRule>
        {
            [Command.ServerDetails] = new(0, s => s.StartsWith("ServerDetails ServerName: ", StringComparison.Ordinal)),
            [Command.PlayerList] = new(3, s => s == List),
            [Command.GetPlayerData] = new(3, s => s == Data),
            [Command.ToggleWhitelist] = new(0, s => s == "Toggle reply"),
            [Command.AddWhitelistId] = new(0, s => s == "Add reply"),
            [Command.RemoveWhitelistId] = new(0, s => s == "Remove reply"),
            [Command.Kick] = new(0, s => s == "Kick reply"),
            [Command.Ban] = new(0, s => s == "Ban reply")
        });

    private sealed class Peer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _guard = new(TimeSpan.FromSeconds(10));
        private TcpClient? _peer;
        public EvrimaLocalRconSession Session { get; }
        public CancellationToken Token => _guard.Token;
        private NetworkStream Stream => _peer!.GetStream();

        public Peer(int timeoutMs = 3000, RconFraming? framing = null)
        {
            _listener.Start();
            Session = new(((IPEndPoint)_listener.LocalEndpoint).Port, "fixture", TimeSpan.FromMilliseconds(timeoutMs), framing ?? Rules);
        }

        public async Task ConnectAsync(string acceptance = Accepted)
        {
            var connecting = Session.ConnectAndVerifyAsync(Token);
            _peer = await _listener.AcceptTcpClientAsync(Token);
            _peer.NoDelay = true;
            await ExpectAsync("\u0001fixture\0"u8.ToArray());
            await SendAsync(acceptance[..5]);
            await Task.Delay(15, Token);
            await SendAsync(acceptance[5..] + "\0");
            if (acceptance == Accepted)
            {
                await ExpectAsync([2, 0x12, 0]);
                await SendAsync(Details + "\0");
            }
            await connecting;
        }

        public async Task ExpectAsync(byte[] expected)
        {
            var actual = new byte[expected.Length];
            await Stream.ReadExactlyAsync(actual, Token);
            Assert.Equal(expected, actual);
        }

        public ValueTask SendAsync(string text) => SendAsync(Encoding.UTF8.GetBytes(text));
        public ValueTask SendAsync(byte[] bytes) => Stream.WriteAsync(bytes, Token);
        public void EndReply() => _peer!.Client.Shutdown(SocketShutdown.Send);

        public async ValueTask DisposeAsync()
        {
            await Session.DisposeAsync();
            _peer?.Dispose();
            _listener.Dispose();
            _guard.Dispose();
        }
    }

    // The final line was observed twice. Treating it as definitive is a test hypothesis.
    private static readonly ReplyRule CandidateEnding = new(Encoding.ASCII.GetBytes(DataEnding),
        s => s == DataHeader || s.StartsWith(DataHeader + "\nName: ", StringComparison.Ordinal));

    private static readonly RconFraming CandidateRules = new(Rules.Authentication, new Dictionary<Command, ReplyRule>
    {
        [Command.ServerDetails] = Rules.Commands[Command.ServerDetails],
        [Command.GetPlayerData] = CandidateEnding
    });

    [Fact]
    public async Task SplitFinalLineAndConsecutivePlayerDataOnOneSocket()
    {
        await using var peer = new Peer(framing: CandidateRules);
        await peer.ConnectAsync();
        await Assert.ThrowsAsync<LocalRconCommandException>(() => peer.Session.GetPlayerListAsync(peer.Token));
        var empty = peer.Session.GetPlayerDataAsync(peer.Token);
        await peer.ExpectAsync([2, 0x77, 0]);
        await peer.SendAsync(EmptyDetails);
        Assert.Empty(await empty);

        var single = peer.Session.GetPlayerDataAsync(peer.Token);
        await peer.ExpectAsync([2, 0x77, 0]);
        await peer.SendAsync(SingleDetails[..^8]);
        await Task.Delay(40, peer.Token);
        Assert.False(single.IsCompleted);
        await peer.SendAsync(SingleDetails[^8..^1]);
        await Task.Delay(40, peer.Token);
        Assert.False(single.IsCompleted);
        await peer.SendAsync("\n");
        var player = Assert.Single(await single);
        Assert.Equal(Id, player.PlayerId);
        Assert.Equal("TestUser01", player.PlayerName);
    }

    private sealed class BytewiseStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..1], cancellationToken);
    }

    [Fact]
    public async Task BytewiseReadsRequireStandaloneMarkerNotNameText()
    {
        var frame = SingleDetails.Replace("TestUser01", "PlayerDataEnd");
        using var stream = new BytewiseStream(Encoding.ASCII.GetBytes(frame));
        var payload = await FramedRconTransport.ReadFrameAsync(stream, CandidateEnding, CancellationToken.None);
        Assert.Equal(frame[..^DataEnding.Length], payload);
    }

    [Fact]
    public async Task EveryTruncatedPrefixIncludingMissingFinalLfIsIncomplete()
    {
        foreach (var frame in new[] { EmptyDetails, SingleDetails })
        {
            var bytes = Encoding.ASCII.GetBytes(frame);
            for (var length = 0; length < bytes.Length; length++)
            {
                using var stream = new MemoryStream(bytes, 0, length);
                await Assert.ThrowsAsync<EndOfStreamException>(() =>
                    FramedRconTransport.ReadFrameAsync(stream, CandidateEnding, CancellationToken.None));
            }
        }
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("extra")]
    [InlineData(EmptyDetails)]
    public async Task ExtraBytesInSameReadAfterFinalLineAreRejected(string suffix)
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(SingleDetails + suffix));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            FramedRconTransport.ReadFrameAsync(stream, CandidateEnding, CancellationToken.None));
    }

    [Theory]
    [MemberData(nameof(RconProtocolContractTests.Requests), MemberType = typeof(RconProtocolContractTests))]
    public void EncoderMatchesIntendedBytes(Command command, int opcode, string argument)
    {
        byte[] expected = [2, (byte)opcode, .. Encoding.ASCII.GetBytes(argument), 0];
        Assert.Equal(expected, FramedRconTransport.EncodeCommand(command, argument));
    }

    [Fact]
    public void TextIsSeparateFromOpcodeAndCannotTerminatePacket()
    {
        Assert.Equal(new byte[] { 2, 0x82, 0xC3, 0xA9, 0 }, FramedRconTransport.EncodeCommand(Command.AddWhitelistId, "\u00e9"));
        Assert.Throws<ArgumentException>(() => FramedRconTransport.EncodeCommand(Command.Announce, "a\0b"));
    }

    [Fact]
    public async Task RejectionDoesNotVerify()
    {
        await using var peer = new Peer();
        await Assert.ThrowsAsync<LocalRconAuthenticationException>(() => peer.ConnectAsync("Password Rejected"));
        Assert.False(peer.Session.IsConnected);
    }

    [Theory]
    [InlineData(4095)]
    [InlineData(4096)]
    [InlineData(4097)]
    [InlineData(16384)]
    [InlineData(1048576)]
    public async Task ReadsEntireFrameIncludingSplitUtf8(int frameBytes)
    {
        await using var peer = new Peer();
        await peer.ConnectAsync();
        var request = peer.Session.GetServerDetailsAsync(peer.Token);
        await peer.ExpectAsync([2, 0x12, 0]);
        const string prefix = "ServerDetails ServerName: ";
        var name = new string('x', frameBytes - prefix.Length - 3) + "\u00e9";
        var frame = Encoding.UTF8.GetBytes(prefix + name + "\0");
        Assert.Equal(frameBytes, frame.Length);
        await peer.SendAsync(frame[..^2]);
        await Task.Delay(40, peer.Token);
        Assert.False(request.IsCompleted);
        await peer.SendAsync(frame[^2..]);
        Assert.Equal(name, (await request).Fields["ServerName"]);
    }

    [Fact]
    public async Task ConsecutiveCommandsUseTheirOwnBoundariesAndPreserveIdentity()
    {
        await using var peer = new Peer();
        await peer.ConnectAsync();
        var list = peer.Session.GetPlayerListAsync(peer.Token);
        await peer.ExpectAsync([2, 0x40, 0]);
        var data = peer.Session.GetPlayerDataAsync(peer.Token);
        await peer.SendAsync(List[..^5]);
        await Task.Delay(60, peer.Token);
        Assert.False(list.IsCompleted);
        await peer.SendAsync(List[^5..] + "\u0003");
        await peer.ExpectAsync([2, 0x77, 0]);
        await peer.SendAsync(Data + "\u0003");
        var listed = Assert.Single(await list);
        var detailed = Assert.Single(await data);
        Assert.Equal("CapTest", listed.PlayerName);
        Assert.Equal(Id, listed.PlayerId);
        Assert.Equal(listed.PlayerName, detailed.PlayerName);
        Assert.Equal(listed.PlayerId, detailed.PlayerId);
    }

    [Fact]
    public async Task MissingRuleDoesNotSendAndMutationsReturnActualReplies()
    {
        await using var peer = new Peer();
        await peer.ConnectAsync();
        var session = peer.Session;
        await Assert.ThrowsAsync<LocalRconCommandException>(() => session.SaveServerAsync(null, peer.Token));
        async Task Exchange(Task<string> request, byte opcode, string argument, string reply)
        {
            await peer.ExpectAsync([2, opcode, .. Encoding.ASCII.GetBytes(argument), 0]);
            await peer.SendAsync(reply + "\0");
            Assert.Equal(reply, await request);
        }
        await Exchange(session.ToggleWhitelistAsync(true, peer.Token), 0x81, "1", "Toggle reply");
        await Exchange(session.AddWhitelistIdentifierAsync(Id, peer.Token), 0x82, Id, "Add reply");
        await Exchange(session.RemoveWhitelistIdentifierAsync(Id, peer.Token), 0x83, Id, "Remove reply");
        await Exchange(session.KickPlayerAsync(Id, "test", peer.Token), 0x30, Id + ",test", "Kick reply");
        await Exchange(session.BanPlayerAsync(Id, "test", peer.Token), 0x20, Id + ",test", "Ban reply");
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("wrong-command")]
    [InlineData("encoding")]
    [InlineData("partial-eof")]
    [InlineData("oversize")]
    public async Task UnsafeFrameRetiresConnection(string scenario)
    {
        await using var peer = new Peer();
        await peer.ConnectAsync();
        var request = peer.Session.GetServerDetailsAsync(peer.Token);
        await peer.ExpectAsync([2, 0x12, 0]);
        switch (scenario)
        {
            case "empty": await peer.SendAsync("\0"); break;
            case "wrong-command": await peer.SendAsync(List + "\0"); break;
            case "encoding": await peer.SendAsync(new byte[] { 0xFF, 0 }); break;
            case "partial-eof": await peer.SendAsync(Details); peer.EndReply(); break;
            case "oversize": await peer.SendAsync(new string('x', FramedRconTransport.MaxFrameBytes)); break;
        }
        await Assert.ThrowsAsync<LocalRconConnectionException>(() => request);
        Assert.False(peer.Session.IsConnected);
        await Assert.ThrowsAsync<LocalRconConnectionException>(() => peer.Session.GetPlayerListAsync(peer.Token));
    }

    [Fact]
    public async Task CoalescedExtraReplyIsAmbiguous()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Details + "\0" + Details + "\0"));
        await Assert.ThrowsAsync<InvalidDataException>(() => FramedRconTransport.ReadFrameAsync(
            stream, Rules.Commands[Command.ServerDetails], CancellationToken.None));
    }

    [Fact]
    public async Task TrickleDoesNotRestartDeadline()
    {
        await using var peer = new Peer(1000);
        await peer.ConnectAsync();
        var request = peer.Session.GetServerDetailsAsync(peer.Token);
        await peer.ExpectAsync([2, 0x12, 0]);
        await peer.SendAsync(Details);
        await Task.Delay(650, peer.Token);
        await peer.SendAsync("more");
        await Assert.ThrowsAsync<LocalRconTimeoutException>(() => request.WaitAsync(TimeSpan.FromMilliseconds(800)));
        Assert.False(peer.Session.IsConnected);
    }

    [Fact]
    public async Task QueuedCancellationPreservesStreamButInFlightCancellationRetiresIt()
    {
        await using var peer = new Peer();
        await peer.ConnectAsync();
        using var sending = new CancellationTokenSource();
        using var waiting = new CancellationTokenSource();
        var request = peer.Session.GetServerDetailsAsync(sending.Token);
        await peer.ExpectAsync([2, 0x12, 0]);
        var queued = peer.Session.GetPlayerListAsync(waiting.Token);
        waiting.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
        Assert.True(peer.Session.IsConnected);
        sending.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.False(peer.Session.IsConnected);
    }
}