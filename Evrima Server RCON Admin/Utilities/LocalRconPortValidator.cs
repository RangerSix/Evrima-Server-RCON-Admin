namespace Evrima_Server_RCON_Admin.Utilities;

public static class LocalRconPortValidator
{
    public static bool IsValid(int port) => port is >= 1 and <= 65535;

    public static bool TryParse(string value, out int port)
    {
        return int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out port)
            && IsValid(port);
    }
}
