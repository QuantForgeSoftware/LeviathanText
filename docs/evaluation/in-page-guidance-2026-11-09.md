# In-page workspace guidance — November 9, 2026

The workspace now explains the first actions beside the controls, so a tester can proceed without reading chat or an external manual. This responds to the owner's difficulty with sign-in, queued noop jobs and the empty experiment registry.

- A visible **Start here** sequence links to sign-in, collections, Jobs and Experiment runs.
- Sign-in is before protected collections and explains key contents versus file path, Save and Retry access. No key or machine-specific credential path is embedded in the product.
- Collections explain surface selection; surfaces explain line selection, visible L1 versus editorial L2, saving and reviewer permissions.
- Export guidance points to loss reports and preservation of native bundles.
- Jobs explains Refresh/Watch, noop behavior and pending/running/succeeded. It does not claim the browser can detect a worker.
- Experiment runs explains recorded results and makes clear that editing needs no training. The misleading empty-state “train via the CLI” instruction is removed.
- Recovery guidance tells users to preserve the open tab and avoid repeating uncertain writes or clearing storage.

Only templates, CSS and regression assertions changed. Authentication/state/request handlers, coordinate logic and mutation behavior remain unchanged. Independent source review found no blocker. New guidance tests verify working section targets, sign-in order, contextual selection hints, pending noop instructions and the empty-experiment workflow.

The final integrated frontend passes **688/688** headless tests and its production build, with **446809 initial JavaScript bytes**, below the unchanged500000byte warning budget. A prior passing iteration is retained separately; the final v2 includes the export guidance. No backend suite was rerun because backend code did not change.

The running disposable workspace was updated without restarting API/worker or resetting its store. The original static tree is retained in `environment/web-before-guidance-v1/`; the new version is `environment/web-guidance-v1/`. Hashed assets were published first and index.html atomically last; earlier assets remain for mounted clients. `package-manifest.json` from initial preparation is historical; its original index bytes remain in the rollback tree. The new deployment manifest identifies the changed assets.

Actual browser checks verify Start here/sign-in order, Jobs anchor navigation, collection/surface/editor steps, unchanged image display, saved readings and export instructions. The user's existing tab was not reloaded or edited; an independent verification tab was closed. Fresh HTTP checks bind the served index to the tested bundle. Existing tester data, including the user's additional collection, remained visible. Browser navigation creates ordinary session presence but no transcription edits were submitted.

To see the new page, the tester should **save and resolve existing text, forms and geometry before reloading**. Do not reload while an uncertain write or persistence warning remains. A safe new tab can show the new guidance without discarding an existing editor.

Evidence: `.artifacts/ui-guidance-2026-11-09/` contains bounded test/build logs and exit receipts, `deployment.json`, `verification.json`, `start-here.png`, full landing/editor accessibility snapshots and the verification runner. Both final child processes exited/reaped. No training, recognition, providers, dependency change, commit or push occurred.
