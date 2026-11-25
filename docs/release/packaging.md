# Packaging and independence evidence (pilot)

Date: 2026-10-20. This records what was **actually run**, not a release claim.

## Fresh-install verification (2026-10-19)

`scripts/fresh-install-smoke.sh` publishes the CLI, API and worker, then:
- creates a project from the published CLI binary with a brand-new store;
- starts the published API on localhost and checks `/` and `/api/v1/projects`;
- runs the published worker once against the same store.
Result: **PASS** (no source-tree or network dependency in the published paths).

Dependency inventory: all runtime dependencies resolve through NuGet (SkiaSharp, ImageSharp for TIFF fallback, TorchSharp +
native libtorch, PDFtoImage/PDFium, PdfPig, ASP.NET/SQLite); no Python or Kraken package/runtime appears
in the graph. ImageSharp uses the Six Labors Split License; confirm distribution terms before a commercial release.
Published outputs are large (~600 MB per binary set) because native libtorch is bundled; a
distribution should ship one shared runtime, not duplicate it.

## Reproducible release directory (2026-10-20)

`scripts/package-release.sh [rid] [output-dir]` publishes the CLI, API and worker for
the qualified `osx-arm64` runtime, builds the Angular assets, refuses an existing output
directory, checks first-party source for Kraken/Python references, and writes a SHA-256
`release-manifest.json` plus a `README.txt`. It does **not** bundle model weights.

Other runtime identifiers are refused before publication or output creation.
Training and Recognition select the native Torch package by explicit target
RID, or by the SDK's portable RID for ordinary builds. A host's macOS arm64
package no longer appears when evaluating a different target. This does not
establish native runtime coverage for those other targets; see the
[MSBuild evaluation](../evaluation/torch-package-target-rid-2026-11-11.md).

Verified on this machine:

| Target | Status | Evidence / limits |
| --- | --- | --- |
| osx-arm64 | **built + CLI smoke PASS** | 170 files / ~847 MB directory; 202 MB `.tar.gz`; manifest records runtime/commit/dotnet; CLI creates and lists a project from the packaged binary. |
| osx-x64 | not built/tested | requires a matching .NET runtime and native libtorch/PDFium assets. |
| linux-x64 | not built/tested | no Linux host in this environment. |
| win-x64 | not built/tested | no Windows host in this environment. |

The target matrix is deliberately a table of **tested vs untested**, not a compatibility claim.
The package is framework-dependent (the .NET runtime is not bundled). Model packages and corpus
images are separate artifacts. Set `LeviathanText:WebRoot=.../web` to serve the Angular workspace
from the API at `/ui` (SPA fallback; `/` remains the service/version endpoint).

## Verify a source checkout

Run these checks from the repository, with the project's dependencies
already available:

```sh
scripts/verify-engineering.sh --results /absolute/new/engineering-results
cd web
npm run test:headless
npm run build
```

Keep the engineering logs, TRX outcomes and frontend results with the
source identity. This is the audited functional gate; it leaves fitting,
corpus, locked-data and live-provider capabilities disabled. To qualify
a frozen package, verify its exact manifest and perform the operator
preflight on that package instead of rebuilding it.

The [explicit headless launcher](../evaluation/chrome-history-suite-isolation-2026-11-11.md)
binds loopback and reports the Jasmine seed. It avoids the shared-document
navigation limit in the high-volume generated test suite. Ordinary and
packaged Chrome keep their default protection.

## Publish outputs (verified)

```bash
dotnet publish src/LeviathanText.Cli -c Release -o dist/cli    # succeeded
dotnet publish src/LeviathanText.Api -c Release -o dist/api    # succeeded
```

- Both outputs are framework-dependent builds for `net10.0`; each is ~600 MB because the ML packages carry native libtorch binaries. PDF ingestion adds PDFium native assets per runtime. The CLI starts and creates/loads a store from the publish directory (smoke: `project new` → `col-…`, `project list` → row).
- `dist/` is a local build artifact (gitignored), not a distribution commitment.

## Independence checks performed

- No Kraken package, subprocess call, Python runtime or Python service appears in any `*.csproj` or first-party source (`grep` over project files; the ML backend is TorchSharp + CPU libtorch).
- The CLI and API operate from a fresh directory with a new SQLite store and no network.

## Not yet done (release checklist remains open)

- Installers/updaters; full cross-platform migration/rollback rehearsal (osx-arm64 rehearsal passes).
- Backup/restore rehearsal: **PASS** (2026-10-20, `scripts/backup-restore-rehearsal.sh`: snapshot, mutate, restore into a fresh store, verify pre-snapshot only).
- Store migration coverage: v1→v5 and v2/v3/v4→v5 tests create users/membership/runs after migration; newer schema is refused.
- Target-matrix packaging on Windows/Linux and non-macOS libtorch/PDFium/runtime validation (osx-arm64 is the only packaged target verified here).
- Sustained collection throughput/peak-RAM profiling (single-page startup/import/layout/export/backup profile is recorded in `docs/evaluation/pilot-profile.md`; not a sustained-load benchmark).
- Model artifacts are not bundled; model packages are produced by training and must ship only after rights + capability review.
- TIFF is decoded through the ImageSharp fallback; very large TIFF pages still need full-frame decode and the dependency uses the Six Labors Split License. High-resolution tiled decode remains open.
- Local install update/rollback is rehearsed by `scripts/update-rollback-smoke.sh`:
  `install-local.sh` creates the prefix, `update-local.sh` builds or stages and
  verifies the candidate before retaining the previous installation in a
  timestamped backup, and `rollback-local.sh --list`/
  `rollback-local.sh` restore the latest backup while retaining the failed install.
  Windows/Linux installers remain untested.
- Shared-server authentication: local accounts with reader/annotator/reviewer/admin roles,
  SHA-256 hashed keys, rotation/disable, auth audit, opt-in per-project membership, invitation
  UI, advisory presence and server-issued TTL sessions exist. SSO/refresh-token policy, edit
  locks and a full session-management panel remain open; do not expose an unconfigured instance
  beyond localhost.


## Migration/rollback rehearsal

`scripts/migration-rehearsal.sh` builds the pre-v6 CLI (`226a612`), creates a store with it,
opens/migrates it with the current CLI, then verifies the old binary **refuses** the newer store
with `SchemaVersionUnsupported`. Result: **PASS** (2026-10-20). This proves the documented
rollback boundary: restore the pre-upgrade backup and old binaries, not a downgrade of a migrated
store.

## Backup/restore rehearsal

`scripts/backup-restore-rehearsal.sh` creates a store, snapshots it with
`leviathan backup`, adds post-snapshot state, restores into a **different** store, and checks
that only the pre-snapshot project survives. Result: **PASS** (2026-10-20). This exercises the
manifest/checksum restore path; it is not a substitute for a full pre-upgrade backup on real data.

## Upgrade, migration and rollback (pilot)

1. **Stop the API and worker.** Never copy a live SQLite file while writes continue.
2. **Back up first:** `leviathan --store pilot.db backup ./snapshots/pre-upgrade`
   (`VACUUM INTO` + checksummed image copies).
3. Replace binaries/assets, then start the new API. Store schema migrations run on open:
   - v1/v2 → v3 adds `users`/`auth_audit`; v4 adds `project_members`; v5 adds `runs`; v6 adds `presence`; v7 adds `invites`; v8 adds the optimistic project `version` column; v9 adds `edit_sessions`;
   - a store written by a **newer** schema is refused with `SchemaVersionUnsupported` (downgrades
     are unsupported).
4. Verify `/`, `/api/v1/projects`, a login (`/api/v1/me`) and one read/export before resuming work.
5. **Rollback:** stop services, restore the pre-upgrade backup with the old binaries. A store
   already migrated to v3 cannot be opened by a v1/v2 binary, so the backup is mandatory.

Model packages are independent of the store schema: recognition packages verify labels,
architecture and manifest digest; layout packages verify architecture, weights digest and data
digest, and carry a model card. A package that fails verification is rejected, not guessed at.


## Dependency vulnerability check (2026-10-20)

`dotnet list LeviathanText.slnx package --vulnerable --include-transitive` reported **no known
vulnerable packages** at that time. Re-run before a release; this is a snapshot, not a guarantee.

The [November 10 authorized official refresh](../evaluation/dependency-audit-2026-11-10.md)
found six advisories for the remaining SixLabors.ImageSharp 3.1.11 dependency
(four high, two moderate). The macOS arm64 package rehearsals establish
local installation and ordinary generated workflow behavior. The imaging
dependency migration and release clearance remain open.

## Overnight macOS package rehearsal (2026-11-04)

The local osx-arm64 pilot package's 175 payload files matched both its manifest
and tar archive. The package records the base commit and dirty working tree
separately. A baseline tar included 181 AppleDouble members outside the
manifest. The corrected tar excludes those entries. Twelve architecture
checks covered TorchSharp, libtorch, SkiaSharp and PDFium across CLI, API and
worker outputs. The packaged API served the Angular shell and both scripts,
and the packaged worker completed a no-op submitted through that API.
Disposable install, update and rollback also passed.

The local native graph supplies libtorch for macOS ARM64. The other target
rows still require a compatible libtorch bundle and an actual host smoke.
The package contains framework-dependent pilot binaries. Acceptance of weights
and platform support stays separate from packaging integrity.

[Overnight verification](../handoffs/overnight-todo-2026-11-05.md#recognition-and-package-checkpoints).

## Install a frozen local package

Run the installer commands below from a LeviathanText source checkout. To
start an unpacked package, see [packaged workspace hosting](../operations.md#packaged-workspace-hosting).

Pass an unpacked release directory containing `release-manifest.json`. Use a
disposable install prefix for rehearsals and point `LEVIATHAN_STORE` at a
separate disposable store if running commands that write data.

```sh
scripts/install-local.sh /path/to/disposable-app --package /path/to/release-a
scripts/update-local.sh /path/to/disposable-app --package /path/to/release-b
scripts/rollback-local.sh /path/to/disposable-app --list
scripts/rollback-local.sh /path/to/disposable-app
```

This path uses local files and the installed runtime, without a build or package
download. It verifies the file inventory, sizes, digests, and recorded modes,
then runs a smoke check in a staging directory next to the destination. Update
retains the previous prefix as a timestamped backup. Rollback restores the
application files and retains the replaced candidate. Manage database backup
and restore separately. The manifest verifies consistency with the package;
obtain the package and its expected digest from a trusted source.

Keep the operator store outside the active install and backup directories.
The [installer path guard](../evaluation/operator-store-install-overlap-2026-11-11.md)
refuses a configured store that would move with either tree. Read-only
`rollback-local.sh --list` remains available.

Updates built from the checkout use the same staged publication. The
installed application stays at its original path through the build and
smoke check; a failed build leaves its directory and store unchanged.
Three generated source-update cases verify successful staging, build failure,
and refusal before building if no existing installation is present. Existing
`.pre-update-*` backups remain eligible for rollback.

For a backup with a separately recorded release manifest digest, add
`--manifest-sha256 <64-lowercase-hex-digits>` to the rollback command.
It checks the selected backup's manifest and listed payload before starting
the backup CLI, then checks again before moving either installation. Use
`--backup <listed-directory>` when restoring a specific release. Installer
wrappers and `INSTALL.txt` are outside the release manifest; this digest
does not authenticate their contents. An older backup without a release
manifest still uses the usual smoke check when no digest is supplied.

Two generated controls verify pinned restore, wrong-digest refusal and
changed binary refusal before smoke. Read-only verification also matched
all 847 manifest payload files in the retained disposable macOS arm64
installation.

A separate actual macOS arm64 rehearsal copied the retained 451-file
and 823-file installations to a fresh prefix. The wrong digest refused
without changing either copy. The matching digest restored the exact older
tree and retained the exact newer tree. The copied SQLite store and the
two original installs remained byte-identical; both owned groups were
independently absent. Receipts:
`.artifacts/experiments/pinned-rollback-actual-2026-11-11/`.

On November 10, the disposable macOS arm64 rehearsal independently matched all
451 old and 823 new manifest entries and the installed wrappers. Seven child
commands exited zero and their groups were gone. The disposable SQLite store
was byte-identical through update and rollback, passed SQLite integrity, and
both CLI listings matched. Five generated controls also covered tampering,
a failed staged smoke, invalid entries and successful rollback. Receipts:
`.artifacts/experiments/tester-package-offline-2026-11-10/actual-offline-install-v1/`
and its sibling `external-offline-install-v1-exit.json`. This was a local
rehearsal on frozen packages; other targets and database rollback remain open.

Rollback now matches the install prefix literally, checks the retained
destination before moving the current install, and rechecks the selected
backup and active directory identities after smoke verification. Three
generated controls cover brackets in the prefix, an occupied retention path
and a replaced active directory. Keep the install stopped while updating or
rolling back; publication is two directory moves.

The release builder streams member digests and records file modes. Identical
payload bytes and manifest metadata yield an identical archive. The builder
checks every member against the manifest and
verifies the gzip stream before publishing. The archive contains regular
files only; it does not depend on host tar metadata or AppleDouble filtering.

The checkout's [macOS arm64 checkpoint 10 report](../evaluation/tester-package-checkpoint10-2026-11-11.md)
records independent verification of all 1,076 archive entries,
including the manifest, and packaged smoke against a generated store.
The [pinned rollback rehearsal](../evaluation/tester-package-checkpoint10-rollback-2026-11-11.md)
verified the exact checkpoint 9 and 10 install trees and a separate
SQLite canary. The archive includes documentation frozen at its
source gate; later checkout reports are separate.

For an exact package identity check, add
`--manifest-sha256 <64-lowercase-hex-digits>` to the install or update command.
Use an expected digest obtained separately from the package. The installer
checks it against the bounded manifest bytes before staging or running the
candidate. The refreshed macOS arm64 package accepted its recorded manifest
digest and matched all 847 payload entries in a fresh prefix. A wrong digest
refused without creating the prefix, and the disposable store stayed unchanged.
Receipts: `.artifacts/experiments/package-manifest-pin-2026-11-11/`.

If two backups share the newest timestamp, rollback refuses to choose one by
filename order. Use `--list` to review the recovery points, then select one
explicitly:

```sh
scripts/rollback-local.sh /path/to/disposable-app --backup /path/to/disposable-app.backup-YYYYMMDDTHHMMSSZ
```

Only a timestamped directory returned for that install prefix can be
selected. The generated rollback and installer suite passed 16 tests,
including a tied newest timestamp, explicit older selection, and refusal of
an unrelated directory without running its CLI.
