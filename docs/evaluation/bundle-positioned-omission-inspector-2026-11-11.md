# Offline inspection of positioned bundle omissions — November 11, 2026

The inspector now checks each recognized per-surface omission record
against its exact archive inventory. A listed format member must be
absent; the other positioned members must remain present or have
their own omission. The report counts records and omitted files
without returning line or region IDs. It still neither extracts
nor authorizes import.

The previous inspector accepted all eight contradictory or malformed
fixtures and did not report the valid record. The candidate passed 14
focused inspector tests and the full **294-test** Python gate.

An actual generated CLI export produced a 208,021-byte ZIP, SHA-256
`ede74acfc0689f136afd175d455f31cbcfd6db6191feeca5ae010ac9f4cbbd41`.
It kept TEI and searchable PDF, listed exactly three absent positioned
members, and preserved the generated PNGs, source PAGE XML, and SQLite
bytes. The canonical native graph matched after using the persisted
row version exposed by LocalStore. The first verifier assumed the
pre-save JSON body's version was authoritative; its failed comparison
and read-only inspector receipt remain intact. The corrected actual
proof used a new fixture.

Local evidence: `.artifacts/bundle-positioned-omission-inspector-2026-11-11/`
and `.artifacts/engineering-scripts-2026-11-11-v9/python-full.log`.
