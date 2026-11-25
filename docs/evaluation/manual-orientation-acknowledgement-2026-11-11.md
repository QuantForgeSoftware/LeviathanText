# Line orientation checks the returned line and values

The line editor now acknowledges orientation only when the response echoes the captured line and the exact submitted direction and trimmed script, including explicit null when clearing either field. The existing route returns those three values; its backend only trims a nonblank valid script.

Wrong or missing fields leave the exact submitted payload and loaded L1 ancestor in the existing unknown-outcome journal. Newer raw input stays mounted, with no baseline change, reload, repeated write or discard. The first response settles observation, so a later emission cannot release the lock. Valid acknowledgements still normalize unchanged raw input and preserve newer edits.

On the unchanged editor, all five malformed success cases failed and 199 nearby cases passed. The corrected full suite passed all 1,001 ChromeHeadless tests; the production build passed at 499.51 kB. A compile-only fixture error and a candidate check that identified one stale positive DTO fixture are retained separately. Exact source pins and logs are in `.artifacts/experiments/manual-orientation-ack-2026-11-11/`.

This evidence uses generated frontend fixtures. It does not resolve an unknown write or authorize replay.
