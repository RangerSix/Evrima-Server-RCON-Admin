using System.Net;
using System.Net.Sockets;

if (args is not ["--live", var value] || !ushort.TryParse(value, out var port) || port == 0 || Console.IsInputRedirected)
{
    Console.Error.WriteLine("Requires --live <loopback-port> and an interactive terminal.");
    return 2;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
var packet = new byte[1026];
try
{
    Console.Error.Write("Password: ");
    packet[0] = 1;
    int end = 1;
    while (true)
    {
        cancel.Token.ThrowIfCancellationRequested();
        if (!Console.KeyAvailable) { Thread.Sleep(25); continue; }
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace)
        {
            if (end > 1) packet[--end] = 0;
            continue;
        }
        if (key.KeyChar == 0 || !char.IsAscii(key.KeyChar) || end >= packet.Length - 1)
            throw new InvalidOperationException();
        packet[end++] = (byte)key.KeyChar;
    }
    Console.Error.WriteLine();
    if (end == 1) throw new InvalidOperationException();
    using var wire = new Loopback(port);
    return Probe.Run(wire, packet.AsMemory(0, end + 1), Console.Out, cancel.Token) ? 0 : 1;
}
catch (OperationCanceledException) { Console.Error.WriteLine("stop=cancellation"); return 1; }
catch (Exception e) when (e is IOException or InvalidOperationException or SocketException)
{
    Console.Error.WriteLine("stop=error");
    return 1;
}
finally { Array.Clear(packet); }

internal interface IWire
{
    void Connect(CancellationToken token);
    void Write(ReadOnlyMemory<byte> bytes, CancellationToken token);
    bool Ready { get; }
    int? Read(Memory<byte> buffer, TimeSpan wait, CancellationToken token);
}

internal sealed class Loopback(int port) : IWire, IDisposable
{
    private readonly TcpClient client = new(AddressFamily.InterNetwork);
    public bool Ready => client.Client.Poll(0, SelectMode.SelectRead);

    public void Connect(CancellationToken token) =>
        client.ConnectAsync(IPAddress.Loopback, port, token).AsTask().GetAwaiter().GetResult();

    public void Write(ReadOnlyMemory<byte> bytes, CancellationToken token) =>
        client.GetStream().WriteAsync(bytes, token).AsTask().GetAwaiter().GetResult();

    public int? Read(Memory<byte> buffer, TimeSpan wait, CancellationToken token)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
        idle.CancelAfter(wait);
        try
        {
            // Wait for actual read completion, including cancellation, before reusing the socket.
            return client.GetStream().ReadAsync(buffer, idle.Token).AsTask().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested && idle.IsCancellationRequested)
        {
            return null;
        }
    }

    public void Dispose() => client.Dispose();
}