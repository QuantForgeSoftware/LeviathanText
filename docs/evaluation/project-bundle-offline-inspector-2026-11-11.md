# Offline project bundle inspector

Run `python3 -I -B scripts/inspect-project-bundle.py /absolute/path/to/bundle.zip` for a read-only structural report. Add `--trusted-sha256 <independently supplied archive digest>` to require the complete selected archive to match that digest. The tool prints member paths, lengths, CRCs and computed SHA-256 digests, plus manifest/native consistency flags. It prints no native document or export contents and performs no extraction or import.

An explicit `imageFilesRequested: false` must agree with the inventory:
ordinary image payloads and image-specific omission records contradict that
flag. Native rescue omission records remain valid. An older manifest that
omits the request flag still reports it as unknown.

The inspector requires exact manifest membership, matching native and manifest project IDs and contract strings, readable CRC-valid members, and an unchanged archive throughout inspection. Ordinary bundles and the four-file native rescue inventory are supported. The manifest's file list contains paths. Computed member digests provide new inventory evidence; their values are compared with an independent source only when the caller provides a trusted archive digest.

The fixed bounds are a 64 MiB archive, 2 MiB central directory, 2,048 members, 32 MiB per member and 128 MiB total expanded data. JSON nesting is capped at 64. A pre-parse budget counts at most 500,000 container/value starts and object keys, with a second decoded-node check. Archive hashing reads only the original observed length plus one byte and rejects growth or truncation. The accepted ZIP subset contains stored or deflated regular file entries. Original decoded central-directory names must be safe and match the names used by the ZIP reader, including rejection of NUL truncation. Unsafe paths, duplicates, links, encrypted entries, ZIP64 extra fields, members requiring ZIP version 4.5 or later, and multipart archives are refused. A refusal may indicate a supported bundle exceeding these diagnostic limits.

Eleven generated test methods passed, including a controlled overlong-integer refusal, including a same-length NUL header-name mutation and conservative ZIP64 refusals, including growth-bounded hashing and refusal before JSON parser allocation, with ordinary/rescue positive cases, exact digest checks, mismatch and corruption cases, path and link refusals, JSON and file bounds, and CLI regular-file-only behavior. The retained generated `known.zip` from the relative-capture downstream CLI rehearsal passed inspection with 26 members and 12,106 expanded bytes. Its SHA-256 before and after inspection was `db7e6c2fba7377a9c11a7546e5439aa4682f048256ec31fd81b9a11ce442db8c`. Reports are retained under `.artifacts/experiments/project-bundle-inspector-2026-11-11/`. Targeted searches in the retained data-ownership and annotation-rescue test scopes found no surviving native-rescue ZIP, so rescue coverage at that checkpoint came from the generated format fixture. These searches did not inspect scholarly ZIP contents.

The report establishes archive structure and internal ID/contract agreement. It cannot establish scholarly accuracy, source-image completeness, authorization to import, native project semantic integrity or whether the originating application completed a save.

A later isolated [product native-rescue probe](project-bundle-native-rescue-probe-source-2026-11-11.md) produced a four-member generated ZIP. The inspector matched its trusted archive hash and exact native member digest.

The inspector also reports the count of archive members under `images/`.
If the manifest declares an included image count, it must match. Missing
declarations stay unknown. The report flags ordinary image omission records
and native-rescue omission records, without reading source paths or claiming
that the archive contains every intended image.

Twelve generated controls pass. A second read-only check used the trusted
digests of the retained ordinary export (26 members, one image) and an
[actual generated product rescue ZIP](project-bundle-native-rescue-probe-source-2026-11-11.md)
(four members, no images, explicit omission record). Both archive hashes and
declared counts matched. Independent ZIP replay matched the rescue native
member digest and the exact observed exit and child closure receipts.
