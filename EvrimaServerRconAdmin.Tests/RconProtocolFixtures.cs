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

    // Synthetic values; only layout, byte counts and LF endings come from summaries 01/02.
    public const string EmptyRoster = "PlayerList\n\n";
    public const string SingleRoster = $"PlayerList\n{Id},\nTestUser01,";
    public const string DataHeader = "[2000.01.01-00.00.00] PlayerData";
    public const string DataEnding = "\nPlayerDataEnd\n";
    public const string EmptyDetails = DataHeader + DataEnding;
    private const string Slots = "[1=None,2=None,3=None,4=None]";
    public const string SingleDetails = DataHeader + "\n" +
        $"Name: TestUser01, PlayerID: {Id}, Gender: Male, Location: X=-123456.000 Y=-123456.000 Z=-1234.000, " +
        "Class: Stegosaurus, Growth: 0.50, Health: 1.00, Stamina: 1.00, Hunger: 0.80, Thirst: 0.90, " +
        $"MutationSlots: {Slots}, ParentMutationSlots: {Slots}, ElderMutationSlotsA: {Slots}, " +
        $"ElderMutationSlotsB: {Slots}, PrimeElder: false" + DataEnding;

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