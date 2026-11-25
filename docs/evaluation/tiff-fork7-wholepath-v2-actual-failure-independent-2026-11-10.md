# Fork 7 whole-path v2 independent failure review

The whole-path run failed. The external tool observed root invoker exit 1 after approximately 4.525 seconds. The root failure receipt recorded runner exit 1, reap and group absence. The 223 slots reconcile to 14 with receipts, one failed or partial slot at index 014, and 208 unattempted slots. The run produced neither a terminal success receipt nor a successful root observation.

Independent review reverified all 1,130 input pins, the exact runtime inventories, the source freeze and the root invoker binding. Each of the first 14 read-only case receipts binds the retained result, assembly attestation and streams by hash. The reviewer replayed every outcome comparison against the original cohort. All 14 matched exactly, reported positive sampled RSS within the registered cap, and attested the exact Fork 7 DLL at its expected path in the default load context. The failed campaign left some payload files writable. The review records their current hashes separately, and the completed receipts bind their expected bytes.

Case 014 was the matrix route for `rgb8-v19-holdout-v2/latebad-lzw-MM-strip-p2.tif`. Its retained result matches the frozen oracle and its observer payload reports the exact Fork 7 load. These are diagnostics. The case did not publish a receipt binding its PID, exit, RSS sample and artifacts, and the attestation PID is self-reported. The case remains failed or partial.

The runner traceback ends at the range check `0 < value <= 512 MiB`. The rejected value was not recorded. The evidence cannot distinguish a zero sample from one above the cap. A future separately scoped source revision could retain a bounded diagnostic with the raw RSS field, parsed bytes, sampler exit code, retained child PID, post-sample poll state, and an explicit rejection reason. That would preserve the same limit and failure behavior while making the failure interpretable.

The independent replay and artifact hash inventory are under `.artifacts/experiments/sec01-fork7-wholepath-v2-independent-2026-11-10/`. The campaign remains failed without rerun, threshold changes or adoption.
