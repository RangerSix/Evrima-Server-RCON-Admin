using System.Net;
using System.Net.Sockets;
using TheIsleEvrimaRconClient;

namespace Evrima_Server_RCON_Admin.Networking;

internal interface IRconTransport : IDisposable
{
    bool IsConnected { get; }
    Task<bool> ConnectAsync(CancellationToken token);
    Task<string> SendCommandAsync(EvrimaRconCommand command, string argument, CancellationToken token);
}

internal sealed class LibraryRconTransport : IRconTransport
{
    private readonly int _port;
    private readonly EvrimaRconClientConfiguration _configuration;
    private readonly EvrimaRconClient _client;

    public LibraryRconTransport(int port, string password, TimeSpan timeout)
    {
        _port = port;
        _configuration = new(IPAddress.Loopback, port, password, (int)timeout.TotalMilliseconds);
        _client = new(_configuration);
    }

    public bool IsConnected => _client.IsConnected;

    public async Task<bool> ConnectAsync(CancellationToken token)
    {
        using (var probe = new TcpClient())
        {
            await probe.ConnectAsync(IPAddress.Loopback, _port, token).ConfigureAwait(false);
        }
        return await _client.ConnectAsync().WaitAsync(token).ConfigureAwait(false);
    }

    public Task<string> SendCommandAsync(EvrimaRconCommand command, string argument, CancellationToken token) =>
        _client.SendCommandAsync(command, argument).WaitAsync(token);

    public void Dispose()
    {
        _client.Dispose();
        _configuration.Password = string.Empty;
    }
}