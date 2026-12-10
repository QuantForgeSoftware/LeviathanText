# Patriarchal Greek New Testament reference

`patriarchal-1904.tsv` contains all 7,958 verses of eBible.org's GRCBYZ edition. The Ecumenical Patriarchate of Constantinople published the Greek edition in 1904. The eBible.org distribution includes 20 corrections from later editions and identifies its Greek text as public domain. Open.Bible independently lists the eBible.org edition as public domain. [eBible.org edition and reuse notice](https://ebible.org/find/details.php?id=grcbyz) · [Open.Bible public-domain listing](https://open.bible/bibles/1904-patriarchal-greek-new-testament-with-20-corrections-from-later-editions)

Each UTF-8 row has four tab-separated fields and a terminating LF. In order these fields are the OSIS book code, decimal chapter, decimal verse, and exact verse text. The file has no header. Conversion maps the original SIL/UBS book codes to OSIS and changes the field separators. The verse text, including accents, punctuation, and editorial brackets, and the source order are preserved. Mark 7:16 is absent from the source numbering. [Upstream verse-per-line download](https://ebible.org/Scriptures/grcbyz_vpl.zip)

The reference supports location by approximate matching and comparison with the manuscript reading. A reported difference describes the reading relative to this edition and requires checking against the manuscript image before classifying it as an attested variant.

| File | SHA-256 |
| --- | --- |
| Published `grcbyz_vpl.zip`, edition dated 2026-10-30 | `b18fa65234dbb2f037f64fa91084743788dc199503fd47b1f5a86134c6351ead` |
| Upstream UTF-8 `grcbyz_vpl.txt` inside the archive | `bd36836c5a5b5247194dc182246a39bf53b4c12d81585ea86e0d845ac7dfa1c4` |
| Converted `patriarchal-1904.tsv` | `2b4c19d9880b0af19130fb1c60cfdc3e69c52b682c8f72d453a0a2bac7d3bad0` |

## Runtime reference selection

The app’s New Testament lookup panel accepts a named custom GNT in the same four-column TSV format. CLI identification, `--new-testament` OCR metadata, and `assist`/`apply` support `--reference <path> --reference-name <edition>`. No rebuild is needed. This does not replace the distributed default file.

Use these case-sensitive OSIS book codes: `Matt Mark Luke John Acts Rom 1Cor 2Cor Gal Eph Phil Col 1Thess 2Thess 1Tim 2Tim Titus Phlm Heb Jas 1Pet 2Pet 1John 2John 3John Jude Rev`. Each row must contain a positive chapter and verse, and nonblank Greek text. Locations must increase within each contiguous book group; duplicate locations, repeated book groups, headers, extra columns and malformed UTF-8 are rejected. A BOM and CRLF are accepted; the identity checksum covers the exact UTF-8 bytes, including these differences. Maximum size is 4 MiB, with at most 20,000 rows and 2,000 UTF-16 code units per verse. Partial references are allowed and the result reports the number of supplied verses.

A reference’s edition name and SHA-256 accompany every lookup and review. Changing the text or name invalidates an existing correction review. User-supplied references are comparison inputs; raw recognition and accepted manuscript readings remain separate. In the app, project editors can save the named reference for all manuscript pages in a project. It persists in the native project record across sessions. Choose and save the bundled edition to restore the default.
