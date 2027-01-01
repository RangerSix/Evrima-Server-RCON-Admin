# Evrima Server RCON Admin

An unofficial Windows Forms (WinForms) tool for **The Isle: Evrima** dedicated
server admins. Run it locally on the Windows machine hosting the game server.

This community project is not affiliated with or endorsed by the developers
or publishers of The Isle.

**Source preview for contributors.** Start with the [offline tests](CONTRIBUTING.md#build-and-test-on-windows)
or a [starter task](docs/starter-issues.md). No game server is needed to contribute.
The portable preview still needs live validation. Ban Player has not been live-tested.

> **Public test warning:** Use at your own risk. Back up the server configuration
> and try the app on a test server first. Do not expose RCON to the internet
> for this app. Keep the RCON port private; no port forwarding is required.

## Windows x64 setup

Download `Evrima-Admin-2.0.0-win-x64-Portable-TCP.zip` from
[Windows x64 Preview 2](https://github.com/RangerSix/Evrima-Server-RCON-Admin/releases/tag/v2.0.0-x64-preview.2).
Extract the entire ZIP into a new folder, then run `Evrima Server RCON Admin.exe`.
**No separate .NET installation is required for the portable ZIP.** This unsigned
build may trigger SmartScreen.

Preview 1 and the default [source build](#building-from-source) still require
Microsoft's [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0).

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
RconPassword="<replace-with-a-unique-random-password>"
RconPort=8888
```

Replace the placeholder before use. Restart the server after changing these settings.
Never share your RCON password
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

Requirements: Windows x64 and the x64
[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). You can also
open `Evrima Server RCON Admin.slnx` in Visual Studio 2026.

From the repository folder:

```powershell
dotnet build "Evrima Server RCON Admin.slnx"
dotnet test "Evrima Server RCON Admin.slnx"
```

To create a local build in a fresh output folder (not a release package):

```powershell
dotnet publish "Evrima Server RCON Admin\Evrima Server RCON Admin.csproj" -c Release -r win-x64 --self-contained false -o publish\win-x64
```

For a local startup check, run `Evrima Server RCON Admin.exe` from
`publish\win-x64`, verify the connection screen opens and close it without
connecting. Before distributing a build, review the [apphost notices](THIRD-PARTY-NOTICES.md)
and [release checks](docs/launch-checklist.md).

## Privacy

The **Players** page shows player names and identifiers. Blur or crop them before
posting screenshots in public, including when reporting a problem.

## Contributing

Contributions are welcome, including setup corrections, reproducible bug reports
and offline parser tests. Start with [CONTRIBUTING.md](CONTRIBUTING.md) or
pick a [starter task](docs/starter-issues.md). No live server is needed.
For sensitive reports, follow the [security policy](SECURITY.md).

## License

Released under the [MIT License](LICENSE). Third-party components are listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
