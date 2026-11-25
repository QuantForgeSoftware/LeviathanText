# Fork6 resource v5 source qualification

**Source qualification only: 35 generated controls pass; zero actual decoder/resource visits, binary rebuilds or production changes.** The v5 registration remains unexecuted and requires fresh independent review, root admission/quiet release and real controller qualification. A provisional child finalizer no longer suffices to analyze a campaign.

## Why v4 was not admitted

The [earlier source review](tiff-fork6-resource-source-review-2026-11-10.md) and all original/v4 packets remain unchanged. A different reviewer subsequently reproduced two v4 defects in `.artifacts/experiments/sec01-fork6-resource-independent-2026-11-10/`:

- `registration-reread-finding.json`: the driver hashed registration bytes, then parsed a second path read. A generated replacement registration caused an unverified helper to execute before pin verification, with no decoder/OS call.
- `finalizer-envelope-finding.json`: advancing the generated clock during finalizer publication crossed the approved deadline, yet the child published completion and the old analyzer accepted it. Joining a watchdog before final publication left that work outside its effective protection.

The reviewer also identified that the 609 v4 pins covered application/native/source bytes but did not bind the selected `dotnet` host/framework. Root authorized a new v5 correcting all three issues, keeping original counts and thresholds.

## Corrected packet and boundaries

The new files are in `.artifacts/experiments/sec01-fork6-resource-qualification-2026-11-10/`: `resource-driver-v5.py`, `resource-protocol-v5.py`, `outer-v5.py`, `analyze-v5.py`, `test-qualification-v5.py`, `resource-registration-v5.json` and `source-qualification-freeze-v5.json`.

Final registration SHA256: `1d7ed936f9b7f50ca83c6a63597ea59c647857311568f4aab165fa1ade000335`. All **807 source/runtime/input pins** verify. These include **191 dotnet/framework pins**, the complete .NET 10.0.9 framework inventory, installed hostfxr inventory, exact `/usr/local/share/dotnet/dotnet` and pinned Python executable. No native tool was invoked to discover these values: they are local file inventories/hashes. Each resource child uses the fixed absolute host and `exec --fx-version 10.0.9`; the result must independently report `.NET 10.0.9`.

Registration is read once; the exact hash-verified bytes are parsed. Helpers likewise execute their already verified captured bytes. Inputs/runtime/fixtures retain their exact original hashes and are rechecked; no original file was normalized or rewritten.

The outer controller starts one owned driver process group. Resource children remain within that group, while the inner driver individually terminates/reaps only its owned direct children. The outer observes driver exit and absence of that owned group, closes streams, hashes every inner output and retains its own complete stream/receipt inventory. A prospective 20-second cleanup/publication reserve is taken **inside** the unchanged 1,200-second total; inner work stops earlier. Per-resource-child 60s wall/45s CPU/512MiB sampled RSS/64KiB output limits and the fixed 12 visits/96 calls/72 measured calls remain unchanged.

There is deliberately no recursive self-attestation of the outer process's own eventual exit. **Root must independently observe the outer process**: PID, zero exit, reap, owned-group absence, actual monotonic total and UTC end no later than the approved deadline, exact registration and outer receipt hash. The analyzer requires that separate root-observation file **and its externally supplied hash**. It verifies the observation against the approved deadline, exact outer/inner output inventories, immutable receipts, child finalizer and all per-call source/oracle/assembly evidence. Missing/incomplete/late root observation or any failure marker refuses analysis, even if a provisional child or outer receipt exists. Store the independent root observation outside the closed inner/outer output directories.

Future separately approved command shapes are:

```text
PINNED_PYTHON -B outer-v5.py REGISTRATION_PATH REGISTRATION_SHA APPROVAL_PATH APPROVAL_SHA
PINNED_PYTHON -B analyze-v5.py REGISTRATION_PATH REGISTRATION_SHA RESULTS_V5 ROOT_OBSERVATION_PATH ROOT_OBSERVATION_SHA
```

The approval must bind the exact registration/driver hashes, deadline, quiet window, 50% free-memory requirement and fixed `results-v5` output. No actual approval/root-observation file was created here. Root's independent observation must include the entire outer process lifetime through its exit, rather than trusting a pre-exit timestamp printed by that process.

## Generated evidence and remaining work

`test-qualification-v5.py` passes **35/35**, zero failures; retained receipt is `generated-v5-third.stderr`. Its generated boundaries exercise actual inner driver orchestration, outer orchestration and analyzer CLI, with all decoder/child/native/OS operations doubled. Controls cover registration/helper substitution, both inner and outer final-publication deadline crossings, independently observed late outer exit, missing observation, owned-group survivor, exact host drift, output/stream mutation and extras, prior caps/attribution/oracles, zero CPU ratios and fixed denominators. Two earlier passing v5 runs (29 and 33 tests) remain retained.

These controls establish source behavior under explicit generated observations. They do not establish real operating-system TERM/KILL/group-absence behavior, quiet availability, memory headroom or universal cleanup bounds. Real finite controller/host qualification and independent source review remain open before any resource measurement. Root requested the independent reviewer to reassess both original v4 failures against this new packet.

The old A21 latency regression remains failed. Two input sources and two fresh processes per arm/input cannot establish full-format, supported-RID, model or production acceptance. Source qualification grants no imaging dependency removal, pixel-policy relaxation or automatic adoption.
