# Patriarchal Greek New Testament reference

`patriarchal-1904.tsv` contains all 7,958 verses of eBible.org's GRCBYZ edition. The Ecumenical Patriarchate of Constantinople published the Greek edition in 1904. The eBible.org distribution includes 20 corrections from later editions and identifies its Greek text as public domain. Open.Bible independently lists the eBible.org edition as public domain. [eBible.org edition and reuse notice](https://ebible.org/find/details.php?id=grcbyz) · [Open.Bible public-domain listing](https://open.bible/bibles/1904-patriarchal-greek-new-testament-with-20-corrections-from-later-editions)

Each UTF-8 row has four tab-separated fields and a terminating LF. In order these fields are the OSIS book code, decimal chapter, decimal verse, and exact verse text. The file has no header. Conversion maps the original SIL/UBS book codes to OSIS and changes the field separators. The verse text, including accents, punctuation, and editorial brackets, and the source order are preserved. Mark 7:16 is absent from the source numbering. [Upstream verse-per-line download](https://ebible.org/Scriptures/grcbyz_vpl.zip)

The reference supports location by approximate matching and comparison with the manuscript reading. A reported difference describes the reading relative to this edition and requires checking against the manuscript image before classifying it as an attested variant.

| File | SHA-256 |
| --- | --- |
| Published `grcbyz_vpl.zip`, edition dated 2026-10-30 | `b18fa65234dbb2f037f64fa91084743788dc199503fd47b1f5a86134c6351ead` |
| Upstream UTF-8 `grcbyz_vpl.txt` inside the archive | `bd36836c5a5b5247194dc182246a39bf53b4c12d81585ea86e0d845ac7dfa1c4` |
| Converted `patriarchal-1904.tsv` | `2b4c19d9880b0af19130fb1c60cfdc3e69c52b682c8f72d453a0a2bac7d3bad0` |
