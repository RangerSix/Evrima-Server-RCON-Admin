# Contributing

For larger changes, open an issue first to discuss scope and expected behavior.
For a small fix, fork the repository on GitHub, clone your fork, then create a
branch from up-to-date `main`:

```powershell
git switch -c docs/local-setup
```

Keep the change focused. Use invented data and test-owned loopback listeners.
Never include passwords, tokens, actual player names or IDs, raw captures,
private configuration, or live server access details. Do not commit builds.

## Build and test on Windows

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
From the repository root, run:

```powershell
dotnet build "Evrima Server RCON Admin.slnx"
dotnet test "Evrima Server RCON Admin.slnx" --no-build
dotnet test .\Diagnostics\PlayerData.Tests\PlayerData.Tests.csproj
```

The first build of each project may download NuGet packages. The tests run
offline with respect to the game: no game installation, real RCON connection
or live diagnostic is required. The solution does not include the diagnostic
suite, so run both test commands. Once dependencies are cached, you can also
use `--no-restore` on builds and test runs.

Commit the intended files, push your branch to your fork, then open a pull
request against `RangerSix/Evrima-Server-RCON-Admin:main`. Describe the problem,
the change, how to reproduce it safely, and the commands and results for each
suite. Explain any checks not run. Link the issue if applicable.

## Security reports

Do not disclose suspected vulnerabilities in public issues, discussions or
pull requests. No private reporting route has been verified yet. Wait for a
verified private channel before sharing details; maintainers must confirm one
on the [launch checklist](docs/launch-checklist.md) before public testing.