using System.Net;
using System.Net.Sockets;
using System.Text;
using Evrima_Server_RCON_Admin.Networking;
using TheIsleEvrimaRconClient;
using Xunit;
using static EvrimaServerRconAdmin.Tests.RconProtocolFixtures;
using Command = TheIsleEvrimaRconClient.EvrimaRconCommand;

namespace EvrimaServerRconAdmin.Tests;

public sealed class RconProtocolContractTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    public static TheoryData<Command, int, string> Requests => new()
    {
        { Command.Announce, 0x10, "Hello" },
        { Command.DirectMessage, 0x11, Id + ",Hello" },
        { Command.ServerDetails, 0x12, "" },
        { Command.WipeCorpses, 0x13, "" },
        { Command.UpdatePlayables, 0x15, "fixture" },
        { Command.Ban, 0x20, Id + ",Test reason" },
        { Command.Kick, 0x30, Id + ",Test reason" },
        { Command.PlayerList, 0x40, "" },
        { Command.Save, 0x50, "" },
        { Command.Save, 0x50, "slot_1" },
        { Command.GetPlayerData, 0x77, "" },
        { Command.ToggleWhitelist, 0x81, "1" },
        { Command.ToggleWhitelist, 0x81, "0" },
        { Command.AddWhitelistId, 0x82, Id },
        { Command.RemoveWhitelistId, 0x83, Id },
        { Command.ToggleGlobalChat, 0x84, "fixture" },
        { Command.ToggleHumans, 0x86, "fixture" },
        { Command.ToggleAI, 0x90, "fixture" },
        { Command.DisableAIClasses, 0x91, "fixture" },
        { Command.AIDensity, 0x92, "fixture" }
    };

    [Fact]
    public void EveryPackageCommandHasARequest()
    {
        Assert.Equal(Enum.GetValues<Command>(), Requests.Select(row => (Command)row[0]).Distinct().Order());
    }

    [Theory]
    [MemberData(nameof(Requests))]
    public async Task OutgoingBytes_MatchContractOrKnownAsciiLoss(Command command, int opcode, string argument)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var deadline = new CancellationTokenSource(Deadline);
        var token = deadline.Token;
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var packageOnly = command is Command.UpdatePlayables or Command.ToggleGlobalChat or Command.ToggleHumans
            or Command.ToggleAI or Command.DisableAIClasses or Command.AIDensity;
        var capture = CaptureAsync(listener, command, packageOnly, token);
        if (packageOnly)
        {
            using var client = new EvrimaRconClient(new EvrimaRconClientConfiguration(IPAddress.Loopback, port, "fixture", 5000));
            Assert.True(await client.ConnectAsync().WaitAsync(token));
            await client.SendCommandAsync(command, argument).WaitAsync(token);
        }
        else
        {
            await using var session = new EvrimaLocalRconSession(port, "fixture", Deadline);
            await session.ConnectAndVerifyAsync(token);
            Task request = command switch
            {
                Command.Announce => session.AnnounceAsync(" Hello ", token),
                Command.DirectMessage => session.SendDirectMessageAsync(Id, " Hello ", token),
                Command.ServerDetails => session.GetServerDetailsAsync(token),
                Command.WipeCorpses => session.WipeCorpsesAsync(token),
                Command.Ban => session.BanPlayerAsync(Id, " Test reason ", token),
                Command.Kick => session.KickPlayerAsync(Id, " Test reason ", token),
                Command.PlayerList => session.GetPlayerListAsync(token),
                Command.Save => session.SaveServerAsync(argument.Length == 0 ? null : " slot_1 ", token),
                Command.GetPlayerData => session.GetPlayerDataAsync(token),
                Command.ToggleWhitelist => session.ToggleWhitelistAsync(argument == "1", token),
                Command.AddWhitelistId => session.AddWhitelistIdentifierAsync($" {Id} ", token),
                Command.RemoveWhitelistId => session.RemoveWhitelistIdentifierAsync($" {Id} ", token),
                _ => throw new ArgumentOutOfRangeException(nameof(command))
            };
            await request;
        }

        var actual = await capture;
        byte[] expected = [0x02, checked((byte)opcode), .. Encoding.ASCII.GetBytes(argument), 0x00];
        if (opcode >= 0x80 && Environment.GetEnvironmentVariable("RCON_STRICT_CONTRACT") != "1")
        {
            // Characterize 2.1.0 without mistaking its replacement character for the protocol.
            Assert.NotEqual(expected, actual);
            byte[] knownLoss = [0x02, 0x3F, .. expected[2..]];
            Assert.Equal(knownLoss, actual);
            return;
        }
        Assert.Equal(expected, actual);
    }

    private static async Task<byte[]> CaptureAsync(TcpListener listener, Command command, bool packageOnly, CancellationToken token)
    {
        if (!packageOnly)
        {
            using var probe = await listener.AcceptTcpClientAsync(token);
            Assert.Equal(0, await probe.GetStream().ReadAsync(new byte[1], token));
        }
        using var peer = await listener.AcceptTcpClientAsync(token);
        var stream = peer.GetStream();
        var auth = await ReadRequestAsync(stream, token);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(Accepted), token);
        byte[]? verification = null;
        if (!packageOnly)
        {
            verification = await ReadRequestAsync(stream, token);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(Details), token);
        }
        var request = await ReadRequestAsync(stream, token);
        var reply = command switch
        {
            Command.ServerDetails => Details,
            Command.PlayerList => List,
            Command.GetPlayerData => Data,
            _ => Rejected
        };
        await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), token);
        Assert.Equal(0, await stream.ReadAsync(new byte[1], token));
        Assert.Equal("\u0001fixture\0"u8.ToArray(), auth);
        if (!packageOnly)
        {
            Assert.Equal(new byte[] { 0x02, 0x12, 0x00 }, verification);
        }
        return request;
    }

    private static async Task<byte[]> ReadRequestAsync(NetworkStream stream, CancellationToken token)
    {
        var buffer = new byte[256];
        for (var i = 0; i < buffer.Length; i++)
        {
            await stream.ReadExactlyAsync(buffer.AsMemory(i, 1), token);
            if (buffer[i] == 0)
            {
                return buffer[..(i + 1)];
            }
        }
        throw new InvalidDataException("Missing request terminator within fixture limit.");
    }
}