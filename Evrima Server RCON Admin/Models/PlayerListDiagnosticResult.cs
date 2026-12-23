namespace Evrima_Server_RCON_Admin.Models;

public sealed record PlayerListDiagnosticResult(
    string RawResponse,
    IReadOnlyList<ServerPlayer> Players,
    string? ParserError)
{
    public bool ParserSucceeded => ParserError is null;
}