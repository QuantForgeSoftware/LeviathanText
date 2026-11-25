# Harmless OS qualification v2 source freeze

The revised source-only proposal passes **7/7 pure controls**. **No actual OS fixture, decoder or resource visit launched.** Original OS v1 files and the v6 resource group repair remain unchanged; this packet still requires peer review and separate root admission.

New scope: `.artifacts/experiments/sec01-owned-os-qualification-2026-11-10-v2/`. Registration `os-qualification-registration-v2.json` SHA256 is `eb2fead50a393480ff142ddaa176898cdfc2c310c3e5c116dc429831fca5b375`; all 200 source/host/tool pins match. `source-freeze-v2.json` binds exact sources, minimal deltas and generated receipts.

Root/peer review identified three v1 seams, corrected here:

1. The interrupt fixture now installs its explicit SIGINT exit-12 handler **before** publishing readiness. A pure control invokes that handler at the readiness-write boundary and observes exit 12 without sending an OS signal.
2. Directory/watchdog startup and `command.json` setup publication now belong to the case try/finally. A generated setup-write error yields a failed case, zero dispatch and a joined watcher; no background watchdog later signals the controller.
3. The case's 15-second budget now includes output hashing, receipt writing, publication observation and watchdog join. The work watcher remains active through publication. A post-receipt observation records the completed write; a postpublication cap check writes a failure marker and blocks the campaign. The caller also independently measures the whole `run_case` call through return, including all case file/cleanup work, and refuses any overrun.

A generated clock jump during receipt publication produces a retained provisional receipt plus a **failed** final in-memory/caller outcome, a postpublication elapsed observation of 16 seconds and `case-failure.json`. It cannot produce a qualified campaign. Provisional case receipts are explicitly insufficient without postpublication/caller closure; failed evidence is preserved rather than rewritten as success.

The original seven cases, ≤15-second total per case, ≤180-second total campaign, finite single-descendant fixture, independent retained-group supervisor cleanup and externally observed whole-controller exit requirement remain unchanged. The source/handler/module/primary-failure controls all pass. These pure controls do not establish real OS TERM/KILL/group-absence behavior or universal cleanup guarantees.

No actual approval file exists for v2. Root must review/admit the exact new registration and independently observe the eventual actual qualification-controller exit/cleanup within the full campaign envelope before using any outcome for resource admission.
