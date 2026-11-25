# Isolated UTF8 digest prototype

Source-only implementation of [the prospective experiment](../../docs/tasks/perf02-bounded-utf8-digest-contract-2026-11-07.md). No main project reference, package dependency, provider, API endpoint, model or training. Main NativeAiProposalService/Core/GC/index are unchanged. This has **not been compiled or executed**; generated Python oracle bytes are not C# equivalence evidence.

`Digests.Baseline` copies the production expression exactly. Candidate uses a fresh bounded stack buffer, short-input span hashing up to1024UTF16units, and stateful incremental UTF8 above1024. It preserves the framework null throw by calling baseline on null. There is no pooled buffer, checksum bypass, text normalization, static mutable digest state or cache. The harness has static metadata arrays; those do not retain source text or buffers.

`generate-oracle.py` independently maps explicit UTF16 units to valid pairs or U+FFFD per unpaired surrogate, then uses Python strictUTF8/SHA256. The42vectors include Greek NFC/NFD, exact malformed/split pairs and threshold/chunk boundaries. Each large case has exactly524,288UTF16units: ASCII UTF8=524,288bytes, Greek/astral UTF8=1,048,576bytes. Generation refuses to overwrite `oracle-v1.json`. Do not confuse UTF16 storage payload with object size or UTF8 bytes.

Build and timing require root's separate review and scheduled authorization. Use an isolated artifacts directory, cached framework-only restore with an explicit empty local feed, all four fitting/corpus/locked/live flags0, and no main solution/test build. This console has no fitting tests or ML dependency. Compiler diagnostics must be0warnings/errors. All source/harness/oracle/project pins must freeze before compilation. Compiled DLL/deps/runtimeconfig/host/runtime crypto dependencies and exact configuration must freeze in the admission manifest before execution; source-only pins alone cannot admit execution.

No-argument invocation is metadata-only preflight. Explicit commands, **not yet authorized/executed**, are:

```
dotnet /absolute/isolated-build/LeviathanText.Utf8Digest.Prototype.dll --semantics /absolute/compiled-admission.json /absolute/fresh-results
dotnet /absolute/isolated-build/LeviathanText.Utf8Digest.Prototype.dll --measure /absolute/compiled-admission.json /absolute/fresh-results
```

Admission JSON uses protocol `UTF8-DIGEST-ADMISSION-1`, absolute sourceDirectory/fixtureRoot, pins array of `{path,sha256}`, oracleSha256/f1Sha256/f1000Sha256/executableSha256 and explicit quietWindowAuthorized/measurementAuthorized booleans. Mandatory source pins include Digests, Program, project, generator and oracle; executing assembly must appear in pins. Every pin and generated fixture hash rechecks after execution. Actual runtime component enumeration/admission remains operator/reviewer-owned, not silently guaranteed by the runner. F1/F1000 paths are fixed filenames under a pinned generated-fixture root and must identify the generated PERF02 project.

No argument may contain a token. There are no network calls. Output directory must be fresh. A180second cooperative deadline is checked throughout the harness, but operators must additionally enforce an owned process wall cap and cleanup because individual framework hashing/loading calls cannot be interrupted cooperatively. No subprocess is launched here.

The recorded console GC mode is actual observation, **not API serverGC equivalence**. No collection is forced. Warmups/ABBA×3 and8passes are fixed in the contract; outputs/counters are preallocated or excluded from measured windows. Complete measured visits are written append-only outside timing; any later failure retains them with a fixed failure record. Exit3 means a retained performance-gate failure; exit1 means refused/failed qualification; neither accepts adoption. Source/semantic failure cannot qualify even if earlier timing looked favorable. No attempt is made to attribute or repair prior1GiB process-RSS/index failures.
