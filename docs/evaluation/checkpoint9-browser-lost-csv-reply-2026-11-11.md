# Checkpoint 9 browser retains a CSV after the genuine reply is lost

One generated CSV upload through the sealed checkpoint 9 API committed a multiline diplomatic revision. The actual server returned a valid partial 200 with one applied row, one skipped row, authorization denied at logical record 4 and two unattempted records. The browser controller captured the genuine bytes and failed only delivery of that exact response. Chrome observed `net::ERR_FAILED`.

The mounted editor showed **Import outcome unavailable** and kept the exact same selected file and bytes. It issued no refresh, retry or outside request. Independent read-only SQLite replay confirmed one L1 child, `rev-1ba76e4b63ae`, from the original parent, the exact multiline reading, version 2 to 3, the untouched second line, and only the expected generated membership removal.

Actual observer `27722` / `d02ae5` exited zero; detached replay `18653e` exited zero. It verified 28 public files, the actual served assets and the absence of seven owned IDs and both process groups. Detached receipt SHA-256: `2433a084299e3f67858fe663658c5ba4b5b866d668898c72758d5a82ab2e8d6a`. The frozen sources and receipts are under `.artifacts/experiments/checkpoint9-packaged-lost-csv-reply-source-2026-11-11/`.

This generated test demonstrates a possible committed row behind a lost reply. It gives no operator or product path authority to replay the file.
