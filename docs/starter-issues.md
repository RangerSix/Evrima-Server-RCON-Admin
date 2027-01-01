# Starter issues (drafts, not filed)

## 1. Clarify local Windows setup

Improve the README's first-run instructions for an admin using a test server.
Cover backing up configuration, enabling RCON, restarting, checking the Desktop Runtime,
extracting it and checking loopback connectivity. Use placeholders only.
Done when a second reader can follow the steps without opening a firewall
port or sharing any configuration.

## 2. Document framework-dependent Windows x64 smoke tests

Turn the [launch checks](launch-checklist.md) into a repeatable worksheet.
Record Windows version, architecture, ZIP digest, source commit, expected and
actual results for startup, connection, read-only refresh and disconnect.
Include pass, fail and not-run examples with invented data. Do not request
server access or mark pending checks as passed.

## 3. Add a sanitized offline parser regression

Check existing coverage in `EvrimaServerRconAdmin.Tests` first. Pick an
uncovered malformed or truncated roster case and construct it entirely from
invented values. Assert the parser rejects it or leaves the affected identity
unresolved rather than pairing the wrong name and ID. Explain why the case
is distinct and include the offline test results. No network, raw capture or
new framing rule is needed.