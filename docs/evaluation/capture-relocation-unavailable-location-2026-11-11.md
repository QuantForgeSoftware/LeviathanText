# Capture relocation preserves unavailable locations

Capture relocation now leaves null, empty, and whitespace-only locations in place before interpreting paths. These captures stay in the native project and outside the relocation receipt. Other captures in the selected tree still require the existing checks.

The generated CLI baseline exited 1 for both dry run and apply when a null location preceded a verified capture. Empty and whitespace cases passed. The candidate verified the moved image in dry run with exact database bytes, then relocated the verified capture in apply and recorded only that capture in the receipt. The unavailable native record, image bytes, and other project content stayed exact.

All 56 focused CLI tests passed. The initial candidate run exposed an incorrect test comparison that discarded one original capture. The corrected comparison preserved both and retained the first run's receipt. Evidence is under `.artifacts/capture-relocation-unavailable-location-2026-11-11/`.
