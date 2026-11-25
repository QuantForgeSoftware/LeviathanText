# Dependency advisory audit — November 10

The current frontend dependency audit is clean: `npm audit --json --fetch-timeout=20000 --fetch-retries=0` reports zero informational/low/moderate/high/critical advisories and exits0. No packages, lockfiles or dependency declarations changed. Registry execution is bounded by an owned90second process envelope; actual completion was under1second. Command, complete JSON/stderr and execution receipt are retained under `.artifacts/dependency-audit-2026-11-10/`.

The first online NuGet attempt was rejected by automatic approval review before command execution. The stated reason was the possibility of disclosing private dependency metadata without authorization for the destination. The owner later explicitly authorized the official audit. No attempt was made between the rejection and that authorization.

The intervening local audit inspected 29 existing source/test `project.assets.json` files and recorded their hashes. They still contained SixLabors.ImageSharp 3.1.11. Empty cached NU190x logs did not establish a clean current audit. `nuget-local-assets.json` retains that limitation.

## Authorized official NuGet refresh

At 21:00 CST on November 10 (03:00 UTC on November 11), .NET SDK 10.0.301
ran `dotnet package list --no-restore --vulnerable --include-transitive`
against the solution with a temporary NuGet configuration. It cleared
package sources, selected only the official NuGet audit source, and used
an empty HTTP cache. The cache received the service and vulnerability
indexes and both vulnerability data pages. NuGet documents that this
operation acquires its advisory data from the
[VulnerabilityInfo resource](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-package-list#options).
The tool exited zero in 3.53 seconds with empty stderr; exit zero reports
successful collection, not a clean dependency set.

All 29 projects were included. The audit reported six distinct advisories
for **SixLabors.ImageSharp 3.1.11**, four high and two moderate. Each appeared
in one direct and 15 transitive project contexts. No other package appeared
in this advisory report.

| Severity | Reported advisories |
| --- | --- |
| High | [GHSA-j3p4-wp97-rph4](https://github.com/advisories/GHSA-j3p4-wp97-rph4), [GHSA-j9gm-c75j-xc9q](https://github.com/advisories/GHSA-j9gm-c75j-xc9q), [GHSA-jjfr-hcj7-qf5w](https://github.com/advisories/GHSA-jjfr-hcj7-qf5w), [GHSA-v76p-62qx-wwq2](https://github.com/advisories/GHSA-v76p-62qx-wwq2) |
| Moderate | [GHSA-gwg2-r3hj-4w44](https://github.com/advisories/GHSA-gwg2-r3hj-4w44), [GHSA-wmxv-xphr-5c9g](https://github.com/advisories/GHSA-wmxv-xphr-5c9g) |

The exact config, execution receipt, raw JSON, cache hashes and sanitized
summary are under `.artifacts/dependency-audit-2026-11-11-authorized/`.
This refresh made no package, lockfile, source configuration or deployment
change. It closes the advisory refresh only; MID-23/SEC-01 and the
source/RID/license/pixel/resource/maintenance gates remain open.

## Match the audited version to the final sealed package

A read-only local check joined the C10 manifest with the API, CLI and
Worker dependency metadata. All three specify SixLabors.ImageSharp
3.1.11 and contain the exact same DLL as the retained NuGet archive's
`lib/net6.0/SixLabors.ImageSharp.dll`. The DLL SHA-256 is
`27ef3f04651914be319d3c75a890e985f7e77f9c340ad9bc7bb0b337a9730588`.
The local receipt SHA-256 is
`18ba543cca04727c7d26f1256a8e1c64a95fe6170500c7ce91092250a1874111`
under `.artifacts/experiments/tester-package-checkpoint10-imagesharp-byte-custody-2026-11-11/`.
This join did not contact a registry or refresh or remediate the advisories.
