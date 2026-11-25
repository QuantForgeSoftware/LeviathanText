# Project creation reserves retained membership and invitation IDs

API project creation now requires the generated project ID to be absent from the projects table and from retained membership and invitation references. The exact case-sensitive checks run inside the existing authorized creation transaction. An existing or reserved ID returns the revision conflict mapped to HTTP 409. The check leaves retained records intact and does not change raw store or CLI creation.

Four generated fixed-ID baseline cases recreated a project whose ID was retained by another member, an unused invitation, an expired invitation, or a used invitation. The candidate refused all four and kept every existing membership and invitation column exact. The case-distinct and unrelated records still allowed creation at version 1 and remained exact. All 27 focused lifecycle tests passed. The fixed-ID tests exercised the direct authorized creation entry and its typed error rather than substituting an API-generated ID.

Job references and surface-scoped presence or edit sessions are outside this reservation check. Baseline and candidate evidence is under `.artifacts/project-create-orphan-id-2026-11-10/`.
