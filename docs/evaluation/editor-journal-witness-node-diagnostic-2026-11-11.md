# Exact journal append diagnostic in Node

The fresh fixed generated campaign closed all 14 visits, 96 measured
attempts, 16 excluded timed warmup-visit attempts and 28 within-visit
warmups. Every retained and appended digest matched. The controls kept
the exact same storage sequence and 512-record result; the baseline
made 1,023 JSON parses per controlled append and the candidate made
one.

| Arm | Pooled median | Range of six visit medians |
| --- | ---: | ---: |
| Baseline | 17.824 ms | 17.306–18.291 ms |
| Witness parse candidate | 7.687 ms | 7.529–7.911 ms |

The candidate median was 56.87% lower in this generated in-memory Node
fixture. This is separate from browser storage and does not change
the historical native-storage 9.50% improvement that missed its 10%
gate. No optimization was adopted.

The [independent replay](editor-journal-witness-native-actual-independent-2026-11-11.md)
recomputed the results from the retained raw rows. Seven cooperative
quiet frames covered actual guardian exit; this does not establish
exclusive host use. A separate host check found all 30 recorded PIDs
and two recorded groups absent after actual observer exit. The terminal
SHA-256 is
`f513cb461ea01bcf3b9d598639974cd62577393e032b4469dad4d4af4b7ad1bc`.
Receipts are under
`.artifacts/experiments/editor-journal-witness-native-composition-source-2026-11-11/`.
