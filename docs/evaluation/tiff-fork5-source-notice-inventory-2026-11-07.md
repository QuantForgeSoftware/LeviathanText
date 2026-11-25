# Candidate fork5 source and notice inventory

A candidate-only source/notice archive now binds the exact existing fork5 tree, observed source headers and qualified reference binary identity. Main notices, vendor source and production dependencies remain unchanged. This is source/package evidence; no license-compatibility, security, maintenance or production-adoption gate is declared passed.

## What is actually present

The pinned vendor source contains153 C# files,65,048 lines and2,818,474 bytes:79 managed-TIFF files,60 managed-JPEG files and14 managed-zlib files by source-directory grouping. Those labels describe file paths, not legal classification. The cumulative fork differs from the independently verified base in three vendor files (`Tiff.cs`, `Internal/Tiff_Read.cs`, `Internal/Tiff_DirRead.cs`) plus two owned project/version files. The full source footprint remains a maintenance obligation; a three-file semantic patch is not a three-file dependency.

The existing umbrella `license.txt` is preserved byte-for-byte and records Bit Miracle plus IJG/Thomas G. Lane, Sam Leffler/Silicon Graphics and ComponentAce credits/text. The compiled zlib source headers additionally retain complete ymnk/JCraft and Lapo Luchini copyright/redistribution/disclaimer blocks and credits to zlib authors. A package notice collector that copies only the umbrella file would omit those source-header texts. This is a concrete candidate-distribution inventory gap, not proof current production ships this fork or that the upstream umbrella sublicenses every incorporated component.

The bundle preserves every original source byte and includes deduplicated **exact source-prefix byte copies** of those observed zlib headers with source path, length and SHA256 provenance. It does not rewrite dates, remove comments, assign a blanket MIT/SPDX label or infer umbrella sublicensing. It keeps the actual umbrella license, complete source files, textual cumulative diffs, original Git-blob verification receipt, source inventory and declared fork version separately.

## Archive and identity

Artifacts: `.artifacts/experiments/sec01-fork5-source-notices-v1/`.

- Final candidate archive `fork5-source-notices-v2.zip`:560,556bytes,172entries, SHA256 `4ad2285d7d3b43ea6a71c107922666c06e2aa7cb838398fabd4f2b9f0531c395`.
- `bundle-manifest-v2.json` binds every entry's bytes/SHA, generator, input closure and archive readback. Every ZIP member was read back and matched exactly; names are relative and contain no traversal. Fixed entry timestamps/modes/order avoid incidental packaging drift.
- `source-inventory-v2.json` retains every source file's origin/component-path group, exact current/base hashes, verified upstream Git blob where available, and declared modifications. All unmodified baseline files were rechecked against the existing official commit receipt `5ad1a8053becd52fa6ad91ca120aec1ad2763024`; the retained original upstream ZIP checksum also matches that receipt. A separate `base-git-blob-recheck-v1.json` independently recomputes the Git SHA1 blob-object hashes for all155 cached verified base files, matching their previously verified official-tree identities; no new network/release audit is implied.
- The exact referenced fork5 DLL/PDB hashes are included as identity metadata, alongside the old compiled-pair receipt hash and declared source assembly/file/informational versions. The archive contains **no binary** and does not assert reproducible correspondence to the NuGet2.4.660 published binary.

The first private archive draft is retained; v2 corrects only README wording about the surrounding historical build graph. The fork's own source project is not asserted to contain absolute references. The full Imaging/native release graph and independent clean rebuild remain unqualified; no standalone release-build claim follows from this source bundle.

## Remaining release obligations

A release owner must review the full notice set and distribution format, decide a fork-specific published identity/source recipe, appoint maintenance/security monitoring ownership and qualify relevant upstream issues against the actual managed implementation. The package graph's lack of a NuGet advisory does not audit this source fork. A source/notice ZIP does not close workspace/OJPEG policy, archive latency/allocation, full-path output compatibility, model compatibility or execution on other RIDs. A22's separate guard experiment does not authorize production dependency removal.

No build, decoder, model, provider, corpus or training operation was run by this source inventory step. No third party was contacted and nothing was published externally.
