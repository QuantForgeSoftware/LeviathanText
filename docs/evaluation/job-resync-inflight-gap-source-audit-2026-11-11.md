# JOB-01 in-flight resync gap

`JobsPanel.refreshWatched` returns immediately if its selected-job request remains open. Both history-gap and slow-consumer resync events call that path. The ordinary `job.progress` path appends an advisory event and does not refresh the table. The selected-job HTTP endpoint materializes its response from `LocalStore.LoadJob`, so its result describes the instant that read occurred, even when delivery is delayed. [Panel source](../../web/src/app/jobs-panel.ts#L179), [snapshot endpoint](../../src/LeviathanText.Api/Program.cs#L1871)

A deterministic ordering leaves the table behind SQLite.

1. A history gap starts selected-job request 1. SQLite returns Pending and the response remains in flight.
2. An external worker commits Running. The bounded stream then detects another live gap and sends a second resync marker.
3. The panel discards the second request while request 1 remains open. When the earlier response reaches the panel, its Pending row is accepted.
4. The stream's fresh Running observation enters the advisory log. In the absence of a terminal transition, later gap, or manual refresh, the table still shows Pending.

The worker's claim path can make this durable transition and the stream can independently observe it. Existing coalescing coverage emits two resyncs while request 1 remains open and explicitly expects one request. It then requires a third resync to start another read. That proves the second observation is dropped. [Durable claim](../../src/LeviathanText.Worker/WorkerHost.cs#L55), [stream reobservation](../../src/LeviathanText.Api/JobEventStream.cs#L55), [coalescing control](../../web/src/app/job-events-boundaries.spec.ts#L60)

A narrowly scoped future regression can reuse the existing deterministic Subjects. Emit gap 1, emit gap 2 while the first Subject is open, deliver the earlier Pending snapshot, and emit advisory Running. A bounded correction can keep one request in flight and one trailing authoritative demand. On completion, it should refresh again only if the current watch and credential still own the demand. Terminal or manual refresh, watch replacement and authorization revocation must clear superseded demand. Continue to derive table state from HTTP snapshots. This audit made no source change and ran no build, app, or browser.
