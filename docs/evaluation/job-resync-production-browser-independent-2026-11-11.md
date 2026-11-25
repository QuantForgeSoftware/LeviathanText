# Independent production-browser JOB-01 replay

The frozen browser proof exited zero in tool session 30514. I rehashed the exact source freeze, held launcher and Chrome/CDP helper inputs, and the five production assets from the 897-pass job-resync web gate. The replay matched all 16 sealed result files, the exact generated approval, the retained owner receipt, and both direct browser/client invocation and exit receipts. The retained owner exited zero with empty target census rows. Root independently verifies final host process absence.

The browser and stub agreed on one exact `/api/v1/jobs/job-a/events` request and exactly two `/api/v1/jobs/job-a` GETs, all with the generated captured credential and no URL credential. The history-trimmed frame preceded capture of the exact Pending response. The slow-consumer frame was consumed while Pending remained held. The second GET occurred after Pending release and returned the exact held Running response. Both frames had empty SSE IDs. The retained raw frames and JSON bodies match their sealed digests.

The mounted table started in B Pending, A Pending order. It remained in that order after both markers and while the trailing Running response was held. Publishing the older selected-job snapshot would have prepended A. After Running release, the table showed A Running then B Pending, with the same watched job and exactly two advisory resync rows. No third read, terminal event or reconnect participated.

- Source freeze SHA-256 `ccd163c4208e690a6c7c05e5d993a98d6465c970b582b5c2c393b2bf534bac33`
- Observation SHA-256 `c40b561fd92c0934a9150e24d098c7565868aaa47e12cb12451631900608989f`
- Terminal SHA-256 `1bace39e4c7efe10069b5c0119c0bb414627fcd6067c90c7c2a3a0ce6f1ab3e4`

The proof exercises production static web code and real browser HTTP and SSE against a generated loopback stub. It makes no production SQLite, server bus, worker, authorization, or performance claim. No browser, app, process census or network request was rerun during replay.

Root observed tool session 30514 exit zero, joined both direct child
exits to their exact launch records, and checked five recorded IDs
and two owned groups against a separate filtered host census. None
remained. The observation SHA-256 is
`c40b561fd92c0934a9150e24d098c7565868aaa47e12cb12451631900608989f`.
