# XML document admission before content processing

PAGE, ALTO, hOCR, ABBYY, TEI, EpiDoc and legacy detection now use a shared
XML reader for import. It prohibits DTD processing and leaves the external
resolver unset. Each caller keeps its prior whitespace policy, and its
original source string remains available for attachment and provenance.
Malformed or prohibited XML produces a fixed data error; detailed parser
errors stay in the inner exception.

Six generated importer baselines attempted to read an unresolved body
reference before they rejected the document type. The repaired reader
refuses the declaration during reading, before materializing that content.
Legacy detection already wrapped the parse error; its refusal remains
typed. The tests used a benign generated in-memory string and accessed no
external entity resources. [Microsoft XML reader documentation](https://learn.microsoft.com/en-us/dotnet/api/system.xml.xmlreader)
describes the reader settings and external-resolution policy.

The full audited gate passed **3,078 tests**, 18 intentionally not executed
and zero build warnings/errors. It also covers the bounded
[explicit ALTO space mapping](alto-explicit-space-source-2026-11-11.md).
This is a parser admission change; it does not introduce a new document-size
quota or claim complete format support.

Evidence: `.artifacts/experiments/xml-import-prohibit-2026-11-11/`.
A first broad run began before the importer call sites were applied and
reproduced the same six baseline failures. The accepted successor is
`.artifacts/engineering-2026-11-11-xml-import-alto-sp-verified/`.
