# Evrima RCON: request contract and reply hypotheses

Phase 1 describes this client, not a verified game-server specification. Sources:
TheIsleEvrimaRconClient 2.1.0 [command map](https://github.com/aerond7/TheIsleEvrimaRconClient/blob/b911d453901377da97563e06bd0d1eb6d82c07f6/src/TheIsleEvrimaRconClient/Internal/CommandByteMap.cs)
and [client](https://github.com/aerond7/TheIsleEvrimaRconClient/blob/b911d453901377da97563e06bd0d1eb6d82c07f6/src/TheIsleEvrimaRconClient/EvrimaRconClient.cs),
the local session, command formatter and response parser. No live replies were used.

## Requests (hex bytes, TCP)

The application first opens and closes an empty probe connection. On the next
connection it authenticates with `01 <password text> 00` (no command opcode),
then verifies with `02 12 00` before normal serialized requests. The probe is
application behavior, not a protocol requirement. The client looks for the
case-sensitive substring `Password Accepted` in the first read.

Intended command: `02 <one raw opcode byte> <argument text or nothing> 00`.
No length, request ID, space before arguments or line ending is added. Example:
enable whitelist `02 81 31 00`, disable `02 81 30 00`. The package actually
ASCII-encodes the whole packet, replacing **each opcode above 7F with 3F**.
ASCII also loses non-ASCII text; the correct server text encoding is unknown.

| Opcode | App command | Argument after trimming | Reply category |
|---|---|---|---|
| 10 | Announce | message | mutation |
| 11 | DirectMessage | `playerId,message` (UI) | mutation |
| 12 | ServerDetails | none | settings |
| 13 | WipeCorpses | none | mutation |
| 20 | Ban | `playerId,reason` | mutation |
| 30 | Kick | `playerId,reason` | mutation |
| 40 | PlayerList | none | roster |
| 50 | Save | none or save name | mutation |
| 77 | GetPlayerData | none | detail rows |
| 81 | ToggleWhitelist | `1` or `0` | mutation; separate settings readback |
| 82 | AddWhitelistId | one identifier | mutation |
| 83 | RemoveWhitelistId | one identifier | mutation |

Player fixtures use 17-digit IDs. Whitelist identifiers have separate validation.
The package additionally defines `15 UpdatePlayables`, `84 ToggleGlobalChat`,
`86 ToggleHumans`, `90 ToggleAI`, `91 DisableAIClasses`, `92 AIDensity`.
These are not application features. Their tests use arbitrary ASCII `fixture`
to check packet layout only; server argument grammars and replies are unknown.

## Replies: what the client accepts, not proof of completeness

- Settings: `ServerDetails ServerName: Fixture, bServerWhitelist: true`.
  Fields are comma-separated key/value pairs. The global flag is not membership
  evidence and a matching value does not prove that a toggle changed it.
- Roster: `PlayerList` followed by separate comma-delimited ID and name rows
  (LF or CRLF), or a single `id,name,` pair. Header alone can mean empty.
  Positional multi-player names require corroboration from detail rows.
- Detail rows: `Name: name, PlayerID: id, Class: ...` with optional stats and
  location. The parser ignores `PlayerData` and `PlayerDataEnd` marker lines;
  it does not establish whether the markers are guaranteed.
- Errors: the app recognizes `Unknown command:` and `Unsupported command:`
  in some paths. For every app mutation the package substitutes friendly output
  even for a rejection or empty read. No acknowledgement format is established.
- The package reads once (at most 4096 bytes) and decodes ASCII. TCP reads are
  not message boundaries. Verify delimiters per command, empty replies versus
  silence/EOF, maximum sizes, encoding, denial and acknowledgement text, and
  server-version differences before designing a reader. Request NUL does not
  establish reply NUL. Never infer success from silence.

## Reproduction (test-owned loopback only)

`RconProtocolContractTests` captures NUL-terminated requests on an ephemeral
listener with synthetic credentials. Default mode asserts exact current bytes,
including known loss. Set `RCON_STRICT_CONTRACT=1` in the test process environment
to require the intended bytes instead (nine expected mismatches on 2.1.0:
four whitelist cases and five package-only cases). Remove the app exception
when replacing the transport; keep package-only diagnostics distinct.

`RconProtocolFixtures.Scenarios()` supplies synthetic ordered chunks for future
reader tests. `open` means no further bytes yet; `close` means EOF after the
last chunk. Neither implies a complete response. These are not recordings or
timing guarantees. The outgoing tests use short fixture replies, not a test of
response reassembly. No game configuration or real server is needed.

## Player replies: observations versus test hypotheses

Sanitized summaries 01 and 02 recorded these layouts. The fixtures use
invented content with matching byte counts, LF and comma counts, and endings.

| Players | PlayerList | GetPlayerData |
|---|---|---|
| 0 | 12 bytes: `PlayerList\n\n` | 47 bytes: timestamp, `PlayerData\nPlayerDataEnd\n` |
| 1 | 41 bytes: `PlayerList\n<id>,\n<name>,` | 470 bytes: timestamp, `PlayerData\n<row>\nPlayerDataEnd\n` |

Both detail headers had a 22-byte prefix. None of the four responses had CR
or NUL. Each observation ended on idle, not a proven protocol boundary.
The inactive reader supports byte sequences; tests alone supply the candidate
`\nPlayerDataEnd\n` delimiter. It is stripped before payload validation.
Whether this line is always unique and final remains unverified.

No PlayerList rule is derived: both samples have two LFs and a final comma
could be internal to a name. Multiple players and comma names are synthetic
parser cases only. The earlier `0x03` test is a separate artificial contract.

## Standalone GetPlayerData diagnostic

`dotnet test Diagnostics\PlayerData.Tests` runs scripted offline tests and
checks split authentication against a test-owned IPv4 loopback listener. The
separate console project requires explicit `--live <port>` and an interactive
terminal. It only connects to IPv4 loopback. Enter a nonempty ASCII password
at the hidden prompt, never on the command line. No retries or reconnects.
It requires exactly `Password Accepted` (stricter than the library) and checks
the fixture-shaped timestamp prefix and detail header as a heuristic only.

Each exchange allows 3 seconds for initial data, 1 second idle thereafter,
10 seconds total, and up to 4 KiB for authentication or 1 MiB for details.
Reaching either safety cap aborts. Counts cover observed bytes including the
marker. Idle is an observation stop, not a boundary. Queued input or closure
before a write aborts the run; delayed data can still race the write. Even
exit 0 means only that observations are consistent with a second reply.

### Diagnostics-only checkpoint: sanitized live GetPlayerData observations

These paired observations are separate from summaries 01 and 02 above.
Each run used one connection and one successful authentication. Both writes
used the same socket, verifying socket reuse within each run.

| Roster | Bytes observed after write 1 | Bytes observed after write 2 |
|---|---:|---:|
| Empty | 47 | 47 |
| One player online | 468 | 468 |

All four observations had a matching header and exactly one `\nPlayerDataEnd\n`
marker. No trailing bytes were observed before idle. Idle does not prove
completion. The second observation in each run is consistent with a second
reply, but attribution to the second write and marker finality remain
unverified. Multiple players were not tested live. PlayerList framing
remains unresolved.

Last verified offline results: 13 diagnostic tests and 276 app tests passed,
with zero failures or skips in either suite.

## Inactive framed transport

The public session and factory still use the 2.1.0 library adapter. Only the
internal constructor accepts an explicit framing contract. There is no runtime
switch or default set of rules. `FramedRconTransportTests` supplies synthetic
byte delimiters and per-command validators, not a server protocol claim.
Missing command rules prevent transmission. Requests use raw opcodes, strict
UTF-8 argument text and ASCII-only authentication in this experimental path.

The session retains its queue budget and starts a separate absolute deadline
after acquiring the command lock. The handshake shares a single deadline across
connect, authentication and verification. The reader caps each frame at 1 MiB
including its terminator; EOF, invalid text, wrong replies, or additional bytes
in the same read retire the connection. Silence never completes a frame.
Later unsolicited frames cannot reliably be distinguished from a subsequent
reply of the same kind without additional protocol evidence.

Before activation, verify boundaries, delimiter escaping, response grammar,
encoding, size limits and acknowledgement behavior for each command. One
500-byte read followed by observation expiry does not establish any of these.
The transport does not change player parsing or identity checks. Receiving a
large frame does not itself guarantee every player row is displayed.
