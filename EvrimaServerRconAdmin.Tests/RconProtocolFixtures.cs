namespace EvrimaServerRconAdmin.Tests;

// Synthetic inputs, not server captures. Chunk boundaries are deliberate test cases.
internal static class RconProtocolFixtures
{
    public const string Id = "76561198000000001";
    public const string Accepted = "Password Accepted";
    public const string Details = "ServerDetails ServerName: Fixture, bServerWhitelist: true";
    public const string List = $"PlayerList\n{Id},\nCapTest,";
    public const string Data = $"PlayerData\nName: CapTest, PlayerID: {Id}, Class: Test\nPlayerDataEnd";
    public const string Rejected = "Unsupported command: fixture";

    public static IEnumerable<(string Name, string[] Chunks, string End)> Scenarios()
    {
        yield return ("split authentication", ["Password Ac", "cepted"], "open");
        yield return ("authentication rejected", ["Password Rejected"], "close");
        yield return ("empty roster", ["PlayerList\r\n"], "open");
        yield return ("ambiguous name prefix", [$"PlayerList\n{Id},\nCap,", "Test,"], "open");
        yield return ("partial details", ["ServerDetails ServerName: Fix"], "close");
        yield return ("split ending", [Data[..^3], "End"], "open");
        yield return ("possible NUL framing", [Details, "\0"], "open");
        yield return ("possible acknowledgement", ["OK"], "open");
        yield return ("rejection", [Rejected], "open");
        yield return ("silent", [], "open");
        yield return ("EOF", [], "close");
        foreach (var size in new[] { 4095, 4096, 4097, 16384 })
        {
            var reply = Details.PadRight(size, ' ');
            yield return ($"{size} ASCII bytes", [reply[..4094], reply[4094..]], "open");
        }
    }
}