# Third-party notices

## TheIsleEvrimaRconClient 2.1.0

RCON client library used to communicate with The Isle: Evrima servers.

Source: <https://github.com/aerond7/TheIsleEvrimaRconClient>

```
MIT License

Copyright (c) 2026 aerond

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## .NET apphost and Desktop Runtime

The Windows x64 executable uses Microsoft's .NET apphost. Before distributing
a ZIP, include the full LICENSE.TXT and THIRD-PARTY-NOTICES.TXT from the exact
[apphost package](https://www.nuget.org/packages/Microsoft.NETCore.App.Host.win-x64)
used for that build under `licenses/apphost/`. This summary is not a substitute
for those files. Framework-dependent builds use the separately installed
Microsoft .NET 10 Desktop Runtime rather than bundling the shared runtimes.

## Optional portable Windows x64 build

Self-contained builds bundle the runtime. Include the exact .NET runtime,
apphost and Windows Desktop licenses and third-party notices, including
the matching WinForms notices. Share copies only if byte-identical.
The runtime's complete notices mention components not necessarily shipped.

The portable build excludes native MsQuic and Microsoft.DiaSymReader.Native
before generating the dependency manifest. It is intended for TCP RCON, not
QUIC/HTTP3 or native Windows PDB reading. System.Net.Quic.dll is a managed
framework assembly, not the excluded native msquic.dll. Recheck these
assumptions when changing dependencies, SDK or runtime versions.
