# Maintainer checklist: before public testing

## Review the private release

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
- [ ] Use a new tag for a reviewed commit; do not move the existing tag.
  Build only framework-dependent Windows x64. Verify the exact apphost license
  and notices, client, project license, source SHA, architecture and ZIP digest.
  Confirm no shared runtime files, settings, logs or captures are packaged.
- [ ] On a disposable backed-up test server with the x64 .NET 10 Desktop
  Runtime, extract to a fresh folder. Check startup, local connection,
  dashboard, roster refresh, disconnect and exit. Record only build, OS,
  runtime and results. Earlier live testing was on a different package.
  Ban Player remains untested; no live moderation is required.
- [ ] Finalize the [draft notes](v2.0.0-prerelease.md) with the actual tag,
  package hash and test results. Obtain owner approval before publishing.

## Permissions, privacy and contributions

- [ ] Preserve the [MIT license](../LICENSE) and [third-party notices](../THIRD-PARTY-NOTICES.md).
  Redistribution rights for both icons are owner-confirmed, not independently verified.
- [ ] Review all public-facing history, tags, releases, archives, Actions logs
  and artifacts again for private data. Confirm test identities are synthetic
  and check historical documents for private server names.
- [ ] Verify a private vulnerability reporting route and update contributor
  guidance before taking reports. Do not direct sensitive reports to issues.
- [ ] Protect `main` and require pull requests and the Windows x64 offline
  tests after confirming the check on GitHub. Set a realistic review policy.
- [ ] Confirm the old upload workflow is absent from the default branch.
  Verify [offline CI](../.github/workflows/offline.yml) on a test PR. Keep
  fork tokens read-only, secrets unavailable and outside runs subject to review.
- [ ] Check the bug and PR templates, then choose which [starter issues](starter-issues.md)
  to open. Obtain owner approval before any release or visibility change.