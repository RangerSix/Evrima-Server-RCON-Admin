# Evrima Server RCON Admin

An unofficial Windows Forms (WinForms) tool for **The Isle: Evrima** dedicated
server admins. Run it locally on the Windows machine hosting the game server.

This community project is not affiliated with or endorsed by the developers
or publishers of The Isle.

> **Public test warning:** Use at your own risk. Back up the server configuration
> and try the app on a test server first. Do not expose RCON to the internet
> for this app. Keep the RCON port private; no port forwarding is required.

## Download

**[Browse releases and pre-releases](https://github.com/RangerSix/Evrima-Server-RCON-Admin/releases)**

Choose `win-x64.zip` for 64-bit Windows or `win-x86.zip` for 32-bit Windows.
Download the app ZIP (not "Source code"), extract all of
it, then run `Evrima Server RCON Admin.exe`. No .NET install is needed. The app
is not code-signed, so Windows SmartScreen may show a warning.

## Important: local server only

The app connects only to `127.0.0.1`. **It must run on the same computer as the
game server.** It cannot connect to a remote server, and it will not work with
rented hosting unless you can run Windows programs on the server machine itself.

## Features

- **Dashboard:** server details and player count.
- **Players:** connected player names and identifiers, extra details when the
  server provides them (dinosaur, growth, health, stamina, location), and Kick
  and Ban actions with confirmation. With more than one player connected, a
  name is only trusted once the server's detailed player data confirms it for
  that identifier. Unconfirmed entries show as `(unresolved)` and Kick, Ban and
	direct messages are disabled for them. Refreshing recipients or disconnecting
  clears the previous recipient list so stale selections cannot be reused.
  A queue timeout means Kick or Ban was not sent. A response timeout leaves
  the outcome unknown. So does connection loss after the app invokes the
  RCON adapter. Neither proves delivery. Verify the action before retrying.
- **Messaging:** server-wide announcements and direct messages.
- **Server Controls:** save server data and wipe corpses.
- **Whitelist:** view status, enable or disable the whitelist, and add or remove
  player identifiers.

## Server setup

RCON must be enabled in the server's `Game.ini`:

```ini
bRconEnabled=true
RconPassword="choose-a-strong-password"
RconPort=8888
```

Restart the server after changing these settings. Never share your RCON password
or a `Game.ini` that contains it. Because the app connects locally, you do not
need to open the RCON port to the internet for it.

## Using the app

1. Start your Evrima server.
2. Run `Evrima Server RCON Admin.exe` on the same computer.
3. Enter the RCON port and password, then select **Connect**.

The password is not saved; you enter it each time you connect. Only the port
number is remembered, in
`%LOCALAPPDATA%\EvrimaServerRconAdmin\local-settings.json`.

## Building from source

Requirements: Windows and the
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). You can also
open `Evrima Server RCON Admin.slnx` in Visual Studio 2026.

From the repository folder:

```powershell
dotnet build "Evrima Server RCON Admin.slnx"
dotnet test "Evrima Server RCON Admin.slnx"
```

To create a build that runs without installing .NET:

```powershell
dotnet publish "Evrima Server RCON Admin\Evrima Server RCON Admin.csproj" -c Release -r win-x86 --self-contained true -o publish\win-x86
dotnet publish "Evrima Server RCON Admin\Evrima Server RCON Admin.csproj" -c Release -r win-x64 --self-contained true -o publish\win-x64
```

## Privacy

The **Players** page shows player names and identifiers. Blur or crop them before
posting screenshots in public, including when reporting a problem.

## Contributing

Contributions are welcome, including setup corrections, reproducible bug reports
and offline parser tests. Start with [CONTRIBUTING.md](CONTRIBUTING.md).

## License

Released under the [MIT License](LICENSE). Third-party components are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
