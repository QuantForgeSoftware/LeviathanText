# Native revision container audit and bundle recovery

The native integrity audit reports explicit null revision lists and entries. When the entire inventory is null, the audit leaves revision-dependent references undetermined. A present list can still support ancestry, annotation range, expansion and review checks for its valid rows. Empty and omitted lists retain the existing missing-reference findings.

Bundle export now uses the existing four-file native rescue for these defects. It records the affected surface and preserves the exact native project bytes. The rescue manifest records a null revision count when the entire list is unavailable. The ordinary archive writer body matched the baseline source byte for byte.

The baseline crashed in both audit cases and all four bundle cases, preserving the previous bundle destinations. Two empty or omitted controls already passed. The candidate passed all eight controls within an 85-test focused Release integrity and bundle suite. The tests checked exact native serialization, surviving sibling diagnostics, explicit omission reasons and removal of staging archives. Baseline source, logs and pins are in `.artifacts/native-revision-container-2026-11-10/`.
