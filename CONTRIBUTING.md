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

On Windows x64, install the [x64 .NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
From the repository root, run:

```powershell
dotnet build "Evrima Server RCON Admin.slnx" -c Release
dotnet test "Evrima Server RCON Admin.slnx" -c Release --no-build
dotnet test .\Diagnostics\PlayerData.Tests\PlayerData.Tests.csproj -c Release --arch x64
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

## Review guidelines

For bug fixes, include an offline regression test when practical. Keep the
app local to the server and do not add automatic retries for moderation.
Use only material you have permission to contribute under the [MIT license](LICENSE).
Identify third-party components and their redistribution terms separately.
Keep feedback specific and respectful; follow the [code of conduct](CODE_OF_CONDUCT.md).

## Security reports

Follow [SECURITY.md](SECURITY.md). Never disclose sensitive details in a public thread.
