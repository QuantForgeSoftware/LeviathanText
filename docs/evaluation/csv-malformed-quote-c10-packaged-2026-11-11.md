# Packaged checkpoint 10 refuses malformed quote placement before writing

Five fixed CLI calls used a physical copy of the generated checkpoint 9 pre-annotation SQLite snapshot. Line-text import, annotation import, review preview and review apply each received a file containing an earlier valid row followed by an interior quote or text after a closing quote. All four returned the exact typed CSV refusal. Each closed database copy remained byte-for-byte equal to the original at version 2.

A valid line CSV then imported one revision, `rev-5d500c849c62`, from the original L1 parent. Its native text retained the literal comma, doubled quote and embedded CRLF. Version advanced once from 2 to 3. Independent comparison reconstructed the exact native change; the previous reading and all other fields remained intact. All five CSV files stayed unchanged.

The observer tool `96758` / `524096` and detached replay `b1c339` exited zero. Replay verified 33 exact files and found none of the seven known PIDs or held group `96530`. The detached receipt SHA-256 is `6bd3a8246f4c53ae9a01a4adf1b6ac0ed5cc3d50552534b8c146872911294f1d`; terminal SHA-256 is `eacf247e117e033f357229d78752f145e8f125919ac5e39883b631af9af6bbd5`. Source and receipts are under `.artifacts/experiments/csv-c10-malformed-quote-source-2026-11-11/`.

See the [source regression](csv-malformed-quote-placement-2026-11-11.md) and [exact C10 package](tester-package-checkpoint10-2026-11-11.md).
