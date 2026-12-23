using System.Net;
using System.Net.Sockets;
using Evrima_Server_RCON_Admin.Models;
using Evrima_Server_RCON_Admin.Utilities;
using TheIsleEvrimaRconClient;

namespace Evrima_Server_RCON_Admin.Networking;

public sealed class EvrimaLocalRconSessionFactory : ILocalRconSessionFactory
{
    public ILocalRconSession Create(int port, string password, TimeSpan timeout)
    {
        return new EvrimaLocalRconSession(port, password, timeout);
    }
}

public sealed class EvrimaLocalRconSession : ILocalRconSession
{
    public const string HostAddress = "127.0.0.1";
    private static readonly IPAddress LocalHost = IPAddress.Parse(HostAddress);
    private readonly int _port;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private EvrimaRconClientConfiguration? _configuration;
    private EvrimaRconClient? _client;
    private bool _isAuthenticated;
    private bool _disposed;

    public bool IsConnected => !_disposed && _isAuthenticated && _client?.IsConnected == true;

    public EvrimaLocalRconSession(int port, string password, TimeSpan timeout)
    {
        if (!LocalRconPortValidator.IsValid(port))
        {
            throw new ArgumentOutOfRangeException(nameof(port), "RCON port must be between 1 and 65535.");
        }

        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("An RCON password is required.", nameof(password));
        }

        if (timeout <= TimeSpan.Zero || timeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        _port = port;
        _timeout = timeout;
        _configuration = new EvrimaRconClientConfiguration(LocalHost, port, password, (int)timeout.TotalMilliseconds);
        _client = new EvrimaRconClient(_configuration);
    }

    public async Task ConnectAndVerifyAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_timeout);

        try
        {
            using (var probe = new TcpClient())
            {
                await probe.ConnectAsync(LocalHost, _port, timeoutSource.Token).ConfigureAwait(false);
            }

            var connected = await _client!.ConnectAsync().WaitAsync(timeoutSource.Token).ConfigureAwait(false);
            if (!connected)
            {
                throw new LocalRconAuthenticationException("RCON authentication was rejected or the server closed the handshake. Check the RCON password and server configuration.");
            }

            var serverDetails = await _client.SendCommandAsync(EvrimaRconCommand.ServerDetails)
                .WaitAsync(timeoutSource.Token)
                .ConfigureAwait(false);

            EvrimaRconResponseParser.ParseServerDetails(serverDetails);
            _isAuthenticated = true;
            serverDetails = string.Empty;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            DisposeClient();
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            DisposeClient();
            throw new LocalRconTimeoutException($"The local RCON connection did not complete within {(int)_timeout.TotalSeconds} seconds.");
        }
        catch (SocketException)
        {
            DisposeClient();
            throw new LocalRconConnectionException($"Could not reach local RCON endpoint {HostAddress}:{_port}. Confirm the server is running and RCON is enabled.");
        }
        catch (LocalRconAuthenticationException)
        {
            DisposeClient();
            throw;
        }
        catch (LocalRconConnectionException)
        {
            DisposeClient();
            throw;
        }
        catch (NotSupportedException)
        {
            DisposeClient();
            throw new LocalRconConnectionException("The server does not support the read-only ServerDetails verification command.");
        }
        catch (FormatException)
        {
            DisposeClient();
            throw new LocalRconConnectionException("Authentication completed, but the server returned an invalid ServerDetails response. The connection was not accepted as verified.");
        }
        catch (Exception)
        {
            DisposeClient();
            throw new LocalRconConnectionException("The local RCON handshake or verification failed. Check the server's RCON configuration and try again.");
        }
    }

    public Task<ServerDetailsSnapshot> GetServerDetailsAsync(CancellationToken cancellationToken)
    {
        return SendCommandAsync(
            EvrimaRconCommand.ServerDetails,
            EvrimaRconResponseParser.ParseServerDetails,
            cancellationToken);
    }

    public Task<IReadOnlyList<ServerPlayer>> GetPlayerListAsync(CancellationToken cancellationToken)
    {
        return SendCommandAsync(
            EvrimaRconCommand.PlayerList,
            response => EvrimaRconResponseParser.ParsePlayerList(response),
            cancellationToken);
    }

    public Task<PlayerListDiagnosticResult> GetPlayerListDiagnosticAsync(CancellationToken cancellationToken)
    {
        return SendCommandAsync(
            EvrimaRconCommand.PlayerList,
            response =>
            {
                try
                {
                    return new PlayerListDiagnosticResult(response, EvrimaRconResponseParser.ParsePlayerList(response), null);
                }
                catch (FormatException exception)
                {
                    return new PlayerListDiagnosticResult(response, Array.Empty<ServerPlayer>(), exception.Message);
                }
                catch (NotSupportedException exception)
                {
                    return new PlayerListDiagnosticResult(response, Array.Empty<ServerPlayer>(), exception.Message);
                }
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<ServerPlayer>> GetPlayerDataAsync(CancellationToken cancellationToken)
    {
        return SendCommandAsync(
            EvrimaRconCommand.GetPlayerData,
            EvrimaRconResponseParser.ParsePlayerData,
            cancellationToken);
    }

    public Task<string> KickPlayerAsync(string playerId, string reason, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatPlayerAdministrationCommand(playerId, reason);
        return SendCommandAsync(EvrimaRconCommand.Kick, argument, cancellationToken);
    }

    public Task<string> BanPlayerAsync(string playerId, string reason, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatPlayerAdministrationCommand(playerId, reason);
        return SendCommandAsync(EvrimaRconCommand.Ban, argument, cancellationToken);
    }

    public Task<string> AnnounceAsync(string message, CancellationToken cancellationToken)
    {
        if (!EvrimaCommandInputValidator.TryValidateAnnouncement(message, out var error))
        {
            throw new ArgumentException(error, nameof(message));
        }

        return SendCommandAsync(EvrimaRconCommand.Announce, message.Trim(), cancellationToken);
    }

    public Task<string> SendDirectMessageAsync(string player, string message, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatDirectMessage(player, message);
        return SendCommandAsync(EvrimaRconCommand.DirectMessage, argument, cancellationToken);
    }

    public Task<string> SaveServerAsync(string? saveName, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatSaveName(saveName);
        return SendCommandAsync(EvrimaRconCommand.Save, argument, cancellationToken);
    }

    public Task<string> WipeCorpsesAsync(CancellationToken cancellationToken)
    {
        return SendCommandAsync(EvrimaRconCommand.WipeCorpses, string.Empty, cancellationToken);
    }

    public Task<string> ToggleWhitelistAsync(bool enabled, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatWhitelistToggle(enabled);
        return SendCommandAsync(EvrimaRconCommand.ToggleWhitelist, argument, cancellationToken);
    }

    public Task<string> AddWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatWhitelistIdentifier(playerIdentifier);
        return SendCommandAsync(EvrimaRconCommand.AddWhitelistId, argument, cancellationToken);
    }

    public Task<string> RemoveWhitelistIdentifierAsync(string playerIdentifier, CancellationToken cancellationToken)
    {
        var argument = EvrimaCommandFormatter.FormatWhitelistIdentifier(playerIdentifier);
        return SendCommandAsync(EvrimaRconCommand.RemoveWhitelistId, argument, cancellationToken);
    }

    private Task<string> SendCommandAsync(EvrimaRconCommand command, string argument, CancellationToken cancellationToken)
    {
        return SendCommandAsync(command, response =>
        {
            if (response.StartsWith("Unknown command:", StringComparison.OrdinalIgnoreCase) ||
                response.StartsWith("Unsupported command:", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException();
            }

            return response;
        }, argument, cancellationToken);
    }

    private async Task<T> SendCommandAsync<T>(EvrimaRconCommand command, Func<string, T> parse, CancellationToken cancellationToken)
    {
        return await SendCommandAsync(command, parse, string.Empty, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T> SendCommandAsync<T>(EvrimaRconCommand command, Func<string, T> parse, string argument, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsConnected)
        {
            throw new LocalRconConnectionException("The local RCON session is disconnected. Reconnect before refreshing server data.");
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_timeout);
        var lockTaken = false;
        try
        {
            await _commandLock.WaitAsync(timeoutSource.Token).ConfigureAwait(false);
            lockTaken = true;
            if (!IsConnected)
            {
                throw new LocalRconConnectionException("The local RCON session disconnected before the command could be sent.");
            }

            var response = await _client!.SendCommandAsync(command, argument)
                .WaitAsync(timeoutSource.Token)
                .ConfigureAwait(false);
            try
            {
                return parse(response);
            }
            catch (NotSupportedException)
            {
                throw new LocalRconCommandException($"The server does not support the {command} command.");
            }
            catch (FormatException)
            {
                throw new LocalRconCommandException($"The server returned an invalid {command} response.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            DisposeClient();
            throw;
        }
        catch (OperationCanceledException)
        {
            DisposeClient();
            throw new LocalRconTimeoutException($"The {command} request timed out after {(int)_timeout.TotalSeconds} seconds.");
        }
        catch (LocalRconCommandException)
        {
            throw;
        }
        catch (LocalRconConnectionException)
        {
            throw;
        }
        catch (Exception)
        {
            DisposeClient();
            throw new LocalRconConnectionException("The local RCON connection was lost while requesting server data.");
        }
        finally
        {
            if (lockTaken)
            {
                _commandLock.Release();
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        DisposeClient();
        _disposed = true;
        return ValueTask.CompletedTask;
    }

    private void DisposeClient()
    {
        _isAuthenticated = false;
        _client?.Dispose();
        _client = null;
        if (_configuration is not null)
        {
            _configuration.Password = string.Empty;
            _configuration = null;
        }
    }
}
