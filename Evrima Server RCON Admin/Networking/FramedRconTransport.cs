using System.Net;
using System.Net.Sockets;
using System.Text;
using Command = TheIsleEvrimaRconClient.EvrimaRconCommand;

namespace Evrima_Server_RCON_Admin.Networking;

internal sealed record ReplyRule(ReadOnlyMemory<byte> Terminator, Func<string, bool> IsValid)
{
    public ReplyRule(byte terminator, Func<string, bool> isValid) : this(new byte[] { terminator }, isValid) { }
}

internal sealed record RconFraming(ReplyRule Authentication, IReadOnlyDictionary<Command, ReplyRule> Commands);

// No default framing: the only rules currently supplied are synthetic test contracts.
internal sealed class FramedRconTransport(int port, string password, RconFraming framing) : IRconTransport
{
    internal const int MaxFrameBytes = 1024 * 1024;
    private static readonly UTF8Encoding Text = new(false, true);
    private readonly TcpClient _client = new();

    public bool IsConnected => _client.Connected;

    public async Task<bool> ConnectAsync(CancellationToken token)
    {
        await _client.ConnectAsync(IPAddress.Loopback, port, token).ConfigureAwait(false);
        if (password.Any(c => c == '\0' || !char.IsAscii(c)))
        {
            throw new ArgumentException("Authentication requires non-NUL ASCII text.");
        }
        var packet = new byte[password.Length + 2];
        packet[0] = 0x01;
        Encoding.ASCII.GetBytes(password, packet.AsSpan(1));
        password = string.Empty;
        try
        {
            await _client.GetStream().WriteAsync(packet, token).ConfigureAwait(false);
        }
        finally
        {
            Array.Clear(packet);
        }
        var reply = await ReadFrameAsync(_client.GetStream(), framing.Authentication, token).ConfigureAwait(false);
        return reply == "Password Accepted";
    }

    public async Task<string> SendCommandAsync(Command command, string argument, CancellationToken token)
    {
        if (!framing.Commands.TryGetValue(command, out var rule))
        {
            throw new LocalRconCommandException($"No reply rule for {command}. Request not sent.");
        }
        var stream = _client.GetStream();
        await stream.WriteAsync(EncodeCommand(command, argument), token).ConfigureAwait(false);
        return await ReadFrameAsync(stream, rule, token).ConfigureAwait(false);
    }

    internal static byte[] EncodeCommand(Command command, string argument)
    {
        if (argument.Contains('\0'))
        {
            throw new ArgumentException("Command arguments cannot contain NUL.", nameof(argument));
        }
        byte opcode = command switch
        {
            Command.Announce => 0x10, Command.DirectMessage => 0x11, Command.ServerDetails => 0x12,
            Command.WipeCorpses => 0x13, Command.UpdatePlayables => 0x15, Command.Ban => 0x20,
            Command.Kick => 0x30, Command.PlayerList => 0x40, Command.Save => 0x50,
            Command.GetPlayerData => 0x77, Command.ToggleWhitelist => 0x81, Command.AddWhitelistId => 0x82,
            Command.RemoveWhitelistId => 0x83, Command.ToggleGlobalChat => 0x84, Command.ToggleHumans => 0x86,
            Command.ToggleAI => 0x90, Command.DisableAIClasses => 0x91, Command.AIDensity => 0x92,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        return [0x02, opcode, .. Text.GetBytes(argument), 0x00];
    }

    // The session owns one absolute deadline for the exchange, never reset per read.
    internal static async Task<string> ReadFrameAsync(Stream stream, ReplyRule rule, CancellationToken token)
    {
        if (rule.Terminator.IsEmpty)
        {
            throw new ArgumentException("A nonempty response boundary is required.", nameof(rule));
        }
        using var payload = new MemoryStream();
        var buffer = new byte[8192];
        while (payload.Length < MaxFrameBytes)
        {
            token.ThrowIfCancellationRequested();
            var remaining = MaxFrameBytes - (int)payload.Length;
            var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(remaining, buffer.Length)), token).ConfigureAwait(false);
            if (count == 0)
            {
                throw new EndOfStreamException("Connection closed before the response boundary.");
            }
            // A delimiter can begin in the previous read. Only rescan the possible overlap.
            var start = Math.Max(0, (int)payload.Length - rule.Terminator.Length + 1);
            payload.Write(buffer, 0, count);
            var end = payload.GetBuffer().AsSpan(start, (int)payload.Length - start).IndexOf(rule.Terminator.Span);
            if (end < 0)
            {
                continue;
            }
            if (start + end + rule.Terminator.Length != payload.Length)
            {
                throw new InvalidDataException("Unexpected bytes after the response boundary.");
            }
            var reply = Text.GetString(payload.GetBuffer(), 0, start + end);
            if (string.IsNullOrWhiteSpace(reply) || reply.Contains('\0') || !rule.IsValid(reply))
            {
                throw new InvalidDataException("Response does not match the requested command.");
            }
            token.ThrowIfCancellationRequested();
            return reply;
        }
        throw new InvalidDataException("Response exceeds the frame size limit.");
    }

    public void Dispose()
    {
        password = string.Empty;
        _client.Dispose();
    }
}