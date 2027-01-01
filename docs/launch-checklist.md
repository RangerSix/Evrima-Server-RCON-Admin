# Maintainer checklist: source preview and binary release

## Before making the source public

- [x] Preserve the [MIT license](../LICENSE) and [client notices](../THIRD-PARTY-NOTICES.md).
  Icon redistribution rights are owner-confirmed, not independently verified.
- [x] Require pull requests and up-to-date Windows x64 checks on `main`,
  including for administrators. The single-maintainer policy requires no
  second approval. Revisit that decision when maintainers join.
- [x] Remove automatic release uploads. [PR #1](https://github.com/RangerSix/Evrima-Server-RCON-Admin/pull/1)
  verified [read-only CI](../.github/workflows/offline.yml) on a same-repository PR.
- [x] Check the bug, feature and PR templates and prepare [starter tasks](starter-issues.md).
- [ ] Owner: review the server name in the history of both launch documents
  at `269257d`. Removing it from the current files does not hide old revisions.
  Confirm that disclosure of history, tags, contributor metadata and Actions
  logs is acceptable. Recheck changes since the last audit and keep the old
  release in draft. Do not change visibility without owner approval.

## At the visibility change

- [ ] Enable private vulnerability reporting and confirm **Report a vulnerability**
  appears to a non-maintainer. Follow the [security policy](../SECURITY.md).
- [ ] Require approval for outside contributors' workflow runs. Recheck branch
  protection, read-only fork tokens and that fork jobs cannot receive secrets.
  Verify with a harmless fork PR before accepting outside code.
- [ ] Check the public repository view: README, contribution links, issue
  forms, no published old ZIPs. Keep the source preview separate from a release.

## Historical downloads

The historical `v2.0.0` release was returned to draft with both original
assets preserved. The following is review evidence, not approval to publish.

| Package | Workflow run | App source | PE checks (app host and runtime) |
| --- | --- | --- | --- |
| win-x86 | [52136270367](https://github.com/RangerSix/Evrima-Server-RCON-Admin/actions/runs/52136270367) | `584e5cb` | x86 |
| win-x64 | [52136594142](https://github.com/RangerSix/Evrima-Server-RCON-Admin/actions/runs/52136594142) | `584e5cb` | AMD64 |

Each downloaded ZIP matched its GitHub digest. Each app DLL contained the
tag commit `584e5cb4b9c110daac26c8d44056d593c3d24370`, also present in its
checkout log. The workflow commits differ from the app commit.

- [x] Withdraw both self-contained downloads by returning the release to draft.
  Keep it unpublished. Both ZIPs lack required notices; MsQuic provenance and
  DiaSymReader redistribution conditions remain unresolved for those builds.

## Before distributing a new binary

- [ ] Use a new tag for a reviewed commit; do not move the existing tag.
	Default to framework-dependent Windows x64. Verify the exact apphost license
  and notices, client, project license, source SHA, architecture and ZIP digest.
	Confirm no shared runtime files in the default package. Never include settings,
  logs or captures.
- [ ] For a separate portable candidate, publish with `--self-contained true`
  to a fresh folder. Check the ZIP and deps.json for native MsQuic and
  DiaSymReader.Native (neither may ship). Include [runtime notices](../THIRD-PARTY-NOTICES.md),
  then test the extracted build with its bundled runtime. Do not reuse old ZIPs.
- [ ] On a disposable backed-up test server with the x64 .NET 10 Desktop
  Runtime, extract to a fresh folder. Check startup, local connection,
  dashboard, roster refresh, disconnect and exit. Record only build, OS,
  runtime and results. Earlier live testing was on a different package.
  Ban Player remains untested; no live moderation is required.
- [ ] Finalize the [draft notes](v2.0.0-prerelease.md) with the actual tag,
  package hash and test results. Obtain owner approval before publishing.
