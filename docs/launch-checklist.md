# Maintainer checklist: before public testing

## Review the private release

The existing `v2.0.0` entry is a regular release in a private repository, not
a pre-release. The following is review evidence, not approval to publish.

| Package | Workflow run | App source | PE checks (app host and runtime) |
| --- | --- | --- | --- |
| win-x86 | [52136270367](https://github.com/RangerSix/Evrima-Server-RCON-Admin/actions/runs/52136270367) | `584e5cb` | x86 |
| win-x64 | [52136594142](https://github.com/RangerSix/Evrima-Server-RCON-Admin/actions/runs/52136594142) | `584e5cb` | AMD64 |

Each downloaded ZIP matched its GitHub digest. Each app DLL contained the
tag commit `584e5cb4b9c110daac26c8d44056d593c3d24370`, also present in its
checkout log. The workflow commits differ from the app commit.

- [ ] Recheck each asset digest, architecture, tag and source before launch.
- [ ] Back up a disposable test server. On each architecture, use a fresh
  folder and a compatible Windows host. Check startup without a separate .NET
  install, local connection, dashboard and roster refresh, disconnect and exit.
  Record build, OS and result only. No moderation commands are required.
- [ ] x86: owner reports it running on RangersServer; record the checklist results separately.
- [ ] x64: live smoke test pending. Neither build has a documented full live test.
- [ ] Only after both pass from the same source, review the existing entry for
  one public pre-release with both ZIPs and the [draft notes](v2.0.0-prerelease.md).
  Reconcile the current x86-only instructions before changing visibility.

## Permissions, privacy and contributions

- [ ] Preserve the [MIT license](../LICENSE). Confirm rights to both historical
  and current app icons, and check [third-party notices](../THIRD-PARTY-NOTICES.md)
  against the shipped client, .NET runtime and Windows Desktop components.
- [ ] Review all public-facing history, tags, releases, archives, Actions logs
  and artifacts again for private data. Confirm test identities are synthetic
  and approve public use of the server name in the draft.
- [ ] Verify a private vulnerability reporting route and update contributor
  guidance before taking reports. Do not direct sensitive reports to issues.
- [ ] Review branch protection for `main`, required reviews and offline checks.
- [ ] Review `.github/workflows/release-2.yml`: it can upload to an existing
  release on a workflow-file push to `main` or manual dispatch while private.
  It has contents write access. Keep fork PR tests read-only and separate
  from publishing; review action pins and release approvals before launch.
- [ ] Check the bug and PR templates, then choose which [starter issues](starter-issues.md)
  to open. Obtain owner approval before any release or visibility change.