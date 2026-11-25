# Resource analyzer v8 external report publication

The source-only v8 CLI fixes a self-invalidating output path. **Six generated CLI controls pass**, including repeat independent validation after report publication. No decoder/resource visit or OS qualification rerun occurred. Root/peer review and exact resource admission remain required.

Root found that the old `analyze-v5.py` writes `analysis.json` inside the sealed inner output directory after the pure library verifies its complete outer inventory. That extra file makes later independent validation fail. The new generated old-control reproduces this exact behavior through the actual original CLI source; original files and failed evidence remain unchanged.

New `analyze-v8.py` requires a fresh explicit report path outside **both** sealed inner and outer output trees. Canonical path resolution also refuses a parent alias into those trees. Existing files/symlinks are refused before publication; the final write is exclusive. The callable analyzer library remains pure and byte-identical. Driver, outer-v7 group mechanics, fixtures, runtime and fixed study limits/counts are unchanged, so this report does not repeat or broaden the accepted harmless OS method proof.

Future command shape:

```text
PINNED_PYTHON -B analyze-v8.py REGISTRATION REGISTRATION_SHA SEALED_INNER ROOT_OBSERVATION ROOT_OBSERVATION_SHA FRESH_EXTERNAL_REPORT
```

The six generated controls exercise actual CLI execution on generated closed receipts with process/socket/thread boundaries disabled. They reproduce the original defect, verify external publication leaves every closed file's bytes/mode and complete file inventory unchanged, then successfully rerun both the pure analyzer and independent outer validation. Negative cases refuse inner paths, outer paths, existing report overwrite and a resolved parent alias into sealed inner output. No actual study outputs are analyzed by these controls.

Evidence is in `.artifacts/experiments/sec01-fork6-resource-qualification-2026-11-10/`: `analyze-v8.py`, `test-analyzer-external-v8.py`, `analyze-v8-source-delta.diff`, generated receipts and `source-qualification-freeze-v8.json`.

Resource registration v8 SHA256 is `07eab8e29768b0ff4614cf233cd1050f88409cb752eceb5e1e2d0b6203d455c4`; all **818** source/runtime/input pins verify. All prior registrations and sources remain preserved. The new registration is unexecuted and `executionAuthorized:false`; actual resource/quiet admission remains a separate root decision.
