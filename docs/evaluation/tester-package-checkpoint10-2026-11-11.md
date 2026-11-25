# Final overnight disposable package: checkpoint 10

Checkpoint 10 is the sealed macOS arm64 candidate for the November 10–11 work cycle. It includes the cross-surface revision-parent cycle guard and returned CSV surface and quote checks, plus the earlier editor acknowledgement, restore and interchange fixes. Use the exact candidate below for any later authorized disposable test.

| Artifact | Exact result |
| --- | --- |
| Archive | `leviathantext-disposable-osx-arm64-checkpoint10.tar.gz`, 249,243,325 bytes |
| Archive SHA-256 | `8ceec647fe66c9f7ef037e29c64436ecb2f76b50e180db528b44bf55459364d2` |
| Manifest SHA-256 | `bf03954b4c41090b0c458210bc592c087ec14ce4c270fae72a76d9ee1eaed948` |
| Inventory | 1,075 payload files; 1,076 files including manifest |
| Final source gate | 3,603 backend passes, 18 intentional NotExecuted, zero backend build warnings/errors; 1,025 ChromeHeadless passes |
| Production bundle | 501.00 kB initial, 124.35 kB estimated transfer; existing 500 kB budget warning retained |
| Offline build | Six CLI/API/Worker restore and publish stages, 168 runtime files, eight known processes and owned group absent |
| Packaged smoke | Four child calls, six loopback requests, 24 closed files, generated SQLite byte-identical, owned group absent |

The archive and receipts are in `.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint10/`. The final gate joined 812 exact declared source files. Independent freezer verification matched 232 build inputs, five browser assets and 877 packaging inputs. The browser assets are byte-identical to checkpoint 9. The first C10 Chrome run retained three workspace admission failures and 1,022 passes. An isolated 11-case diagnostic and the separately recorded full run on unchanged source passed. The failed run is under `.artifacts/experiments/tester-package-checkpoint10-gates-2026-11-11/failed-web-workspace-boundary/`. The trigger remains unconfirmed.

Offline build observer `57262` / `1eb440` and sealer `84355` / `411c8b` closed at zero. Independent replay `88136` / `b04974` matched the exact package and archive and verified the gzip stream through EOF. Seal receipt SHA-256: `cd24788ef9f8a13e80c12225dbc1bbc978936601a1cbf5e5a4885e3cb20ec5d1`. Independent seal SHA-256: `48b2a6e6ba7c9093ba6a3bb16bc51d5a4c72ccdad4c3b5269bd00cf94cb1665d`. The fixed generated smoke closed at `31427` / `285af3`; external receipt SHA-256: `abdba647f65d0c0921cd82f8d2af04162a3a1d837799d1bfcc6eb4d5c3f0b508`.

Independent checks on the exact package:

- [C9 → C10 → C9 rollback](tester-package-checkpoint10-rollback-2026-11-11.md) restored all 1,072 C9 files, retained all 1,080 C10 files, and preserved the generated canary.
- [Archive navigation and native dependency custody](tester-package-checkpoint10-navigation-and-native-custody-2026-11-11.md) resolved 121 local links and matched 33 native copies and the associated notice files.
- [Returned CSV surface evidence](csv-surface-evidence-c10-packaged-2026-11-11.md) skipped both contradictory rows without changing SQLite and verified the compatible appends.
- [Malformed CSV quote placement](csv-malformed-quote-c10-packaged-2026-11-11.md) refused four files before writing and preserved literal quoting and CRLF in the valid control.
- [Cross-surface parent cycles](tester-package-checkpoint10-cross-surface-cycle-2026-11-11.md) reproduced C9 acceptance, verified C10 refusal before destination publication, and retained the one-way historical control.

Use the [frozen install instructions](../release/packaging.md#install-a-frozen-local-package), [tester checklist](../handbook/tester-preparation-checklist.md) and [tester manual](../handbook/user-tester-manual.md). The sealed archive's documentation describes the frozen interval. Later reports and the checkout are separate.

The checkout added the [explicit headless test launcher](chrome-history-suite-isolation-2026-11-11.md),
tighter [offline draft inspection](region-order-draft-offline-inspector-2026-11-11.md),
[review CSV surface checks](review-csv-surface-evidence-2026-11-11.md), and
[duplicate binding header refusal](csv-duplicate-binding-evidence-2026-11-11.md)
after the seal. These do not change the C10 artifact.

This macOS arm64 package is for disposable local testing. Human tester and specialist sign-off, production hosting, authorized corpus and redistribution rights, and dependency review remain open. The [official authorized audit](dependency-audit-2026-11-10.md) reports six ImageSharp advisories; the package smoke does not remediate them.
