# Current L1 in project profile QA

The profile report used by the CLI, API and project bundle now inspects
only the uniquely resolved current diplomatic revision for each line.
The dashboard counts the same resolved lines as transcribed. A missing
pointer or a pointer to another line, another layer or an ambiguous ID
does not supply text. An unrelated duplicate no longer prevents valid
siblings from being inspected. The separate native integrity audit
continues to report malformed bindings; the profile report is about
the character content of resolved text.

Seven generated cases serialized and reloaded native projects before
checking the exact reported characters and scalar positions, the
dashboard counts, preserved L2 inventory and byte-identical native
serialization. The original implementation failed five cases: it
inspected foreign scope/layer text, counted a missing target as
transcribed and threw for both current and unrelated duplicate IDs.
Two controls passed. An earlier test fixture accidentally assumed two
seed lines and failed before reaching the report; those receipts are
retained separately.

The focused successor ran 19 application, dashboard and bundle tests
with no failures. The integrated gate passed 3,412, with 18
intentionally not executed and zero build warnings or errors.
Checkpoint 4 was sealed before this checkout change. The focused
receipts and source hashes are in
`.artifacts/experiments/profile-report-current-l1-2026-11-11/`; the
15 integrated TRX files are in
`.artifacts/engineering-2026-11-11-profile-foreign-parent/`.
