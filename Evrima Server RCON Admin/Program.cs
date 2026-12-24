namespace Evrima_Server_RCON_Admin
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            using var iconStream = typeof(Program).Assembly.GetManifestResourceStream("AppIcon.ico")!;
            using var icon = new Icon(iconStream);
            Application.Run(new Form1 { Icon = icon });
        }
    }
}