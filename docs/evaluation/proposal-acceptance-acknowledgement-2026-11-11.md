# Proposal acceptance acknowledgement

The workspace now checks the first acceptance response against the dispatched proposal and captured source scope before releasing the proposal lock. A matching response carries accepted status, the exact proposal ID, L1 revision, task and range, a typed editorial revision ID, a boolean repeat marker, and a version-one receipt for the same project, line, proposal, source revision, range, task and editorial revision. Both fresh and previously accepted responses can acknowledge the request. The previous acceptor can differ from the current requester.

Contradictory successful responses now leave the exact proposal mounted and keep both the child busy state and parent pending state. They emit no saved or lock-release event and do not permit another acceptance attempt. The existing unconfirmed message explains the hold. An additional emission from the same response stream cannot clear it. Existing known refusal, authorization, advisory and forced-scope fences keep their behavior.

The generated baseline accepted all eighteen contradictory responses and passed thirteen adjacent or valid cases. Focused Chrome Headless 157 verification passed 151 cases, including both valid repeat-marker values, the native route contract, parent editor and pane integration, and mounted outcome controls. The parent and native route tests use the exact generated acknowledgement fields for their positive fixtures. Logs and the preserved baseline and candidate source are under `.artifacts/experiments/proposal-acceptance-ack-2026-11-11/`.

The checkpoint 7 source gate passed 981 ChromeHeadless tests and its production build (498.73 kB).

These controls use generated response bodies and local Angular test doubles. They do not contact a provider, use a model, resolve an unknown result, or establish a durable replay contract.
