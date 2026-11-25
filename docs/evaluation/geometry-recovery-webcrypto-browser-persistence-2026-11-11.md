# Isolated geometry recovery WebCrypto browser persistence

The frozen browser codec passed an isolated generated Chrome
persistence check. A private static loopback page used WebCrypto
and native localStorage to write one unknown line-geometry record
and one acknowledged line-order record. A genuine reload produced a
new document and loader, and both exact canonical byte strings
survived.

With the same supplied owner, frame and target, inspection returned
unresolved and recorded acknowledgement respectively. Both reported
no replay authority. Six owner, frame or target mismatch checks
returned only the refusal status and false replay authority. The two
known keys were absent and storage was empty at a separate loopback
origin. Returning to the original origin recovered both exact bytes.

The detached verifier reconstructed both canonical records and their
hashes, checked four distinct navigation loaders and verified ten
static fixture GETs. Tool session 63068 exited zero, chunk `c8ba7e`.
Chrome and its CDP client exited zero and were reaped. A filtered
census found none of the four recorded PIDs or two groups. The
detached receipt binds 13 public files.

- Terminal SHA-256 `05791b3997bc485bac1eb48f1b6a21003e4968eab98cd55dda8ea767d667a122`.
- Detached receipt SHA-256 `f011d1af35e614119772ab2ce6f4c9985e48e4d56248f7560aaa723e37d84991`.

Source and receipts are under
`.artifacts/experiments/geometry-recovery-browser-persistence-source-2026-11-11/`.
This verifies only the static generated codec fixture and ordinary
origin isolation. It provides no production integration, live access
authorization, encryption, replay or timing evidence.
