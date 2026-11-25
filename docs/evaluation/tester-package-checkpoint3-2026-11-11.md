# Disposable macOS arm64 package, checkpoint 3

The local candidate is frozen at **3,179 backend passes**, 18 intentional
exclusions and **895 frontend passes** plus the production build. It
captures 224 compiled inputs, five browser files and 740 packaging inputs.
Later source changes are outside this archive.

The installed .NET 10.0.301 SDK restored and published the CLI, API and
Worker in six stages using the existing package cache and an explicit
empty local feed. No registry access occurred in the build. Actual tool
exit and independent process absence were verified, and 166 compiled
outputs matched the staged directory by size, mode and SHA-256. This
does not pin the complete SDK and cache as reproducible inputs.

- Archive: `leviathantext-disposable-osx-arm64-checkpoint3.tar.gz`
- Archive size: 249,039,522 bytes
- Archive SHA-256: `9a372f9f45a3c90df2278e581390d911e9bcd5dff73c0449dbfd1297ce6cb428`
- Manifest SHA-256: `3a4fa04542a4b6daf470763d6c578c18f7a14f192442daeaa0f954f629e2fa3b`
- Source checkpoint SHA-256: `05ed4b27348ad50f00b0a8e94cde1260ef3a669df91b57999a46e15349a5e900`

Independent streaming replay matched all 936 payload files plus the
manifest to the release directory and read the gzip stream through EOF.
The actual packaged smoke made six HTTP 200 requests on loopback and
matched the served UI index and JavaScript to the sealed files. Four
packaged children exited zero. Independent replay verified the generated
project, exact completed noop and unchanged SQLite bytes; all owned
process identities were absent.

The [separate read-only replay](tester-package-checkpoint3-independent-2026-11-11.md)
rechecked the input manifests, exact runtime and archive files, smoke
evidence and installation trees without launching an application.

A separate six-command rehearsal installed exact checkpoint 2, updated
to exact checkpoint 3, refused a wrong rollback digest without moving
either tree, then restored checkpoint 2 and retained checkpoint 3.
The independent observer matched the restored 906-file and retained
941-file installs, including their manifests and wrappers, and the
generated SQLite canary was byte-identical. The installed CLI still
listed its project. All eight recorded process identities were absent.

Package receipts are under
`.artifacts/experiments/tester-package-offline-2026-11-11-checkpoint3/`;
the installation rehearsal is under
`.artifacts/experiments/tester-package-checkpoint3-update-rollback-2026-11-11/`.
No tester installation, published release, browser acceptance, additional
architecture or dependency clearance is claimed.
