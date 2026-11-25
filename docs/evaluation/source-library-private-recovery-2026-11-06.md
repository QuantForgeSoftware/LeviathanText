# Source Library withheld-reference recovery — 2026-11-06

Private, evaluation-only recovery from ordinary public primary sources produced **9 exact SHA256 matches out of 17 withheld references**. Eight remain unaccepted. This is a separately recorded extension, not a change to the original public-reference reproduction or its 27 included references. No reference was supplied to a model, no provider/model was called, and no training occurred. This report contains metadata only, not the recovered passages.

All source pages, extraction scripts, provenance, recovered text and integrity manifests are confined on disk to the ignored directory `.artifacts/vlm/source-library-private-references-2026-11-06/`. It carries an explicit no-redistribution/no-training notice. The private overlay `recovered-references.private.json` has SHA256 **`e39f5e07c020922549b92053f4c5acb5aa79e1be44930faad1888fa0a7369b8d`**. The metadata-only status file has SHA256 `7ef4b62cceb98da10d705f0ce1117a610b92553f3893cfb626f70865efbeac04`; private manifest SHA256 is `f459b6432284cfcb1dedf17d27c55939378089cc63eb8ea41bfd4bd283d71f0e`. Do not include the private directory or overlay in a release/package/public artifact upload.

## Exact recovery accepted for private scoring

| Benchmark slug | Primary source and extraction evidence |
|---|---|
| `armenian-zohrab-john-1` | [TITUS John](https://titus.uni-frankfurt.de/texte/etcs/arm/zohrab/armnt/armnt069.htm), source text spans and whitespace boundaries. |
| `armenian-zohrab-1chronicles-1` | [TITUS Chronicles](https://titus.uni-frankfurt.de/texte/etcs/arm/zohrab/armat/armat339.htm), source text/punctuation spans; removes numeric markup markers, parentheses and combining acute to reproduce the benchmark's exact convention. |
| `armenian-xorenatsi-patmutiwn-2-13` | [TITUS II.13](https://titus.uni-frankfurt.de/texte/etcs/arm/mokhor/mokho049.htm), source text spans and whitespace boundaries. |
| `armenian-xorenatsi-patmutiwn-2-60` | [TITUS II.60](https://titus.uni-frankfurt.de/texte/etcs/arm/mokhor/mokho095.htm), source text spans and whitespace boundaries. |
| `armenian-xorenatsi-patmutiwn-3-35` | [TITUS III.35](https://titus.uni-frankfurt.de/texte/etcs/arm/mokhor/mokho161.htm), source text spans and whitespace boundaries. |
| `armenian-eznik-elc-alandoc-109` | [TITUS §142](https://titus.uni-frankfurt.de/texte/etcs/arm/eznik/eznik142.htm) and directly linked §143; source spans, numeric-marker removal and whitespace boundaries. |
| `armenian-eznik-elc-alandoc-70` | [TITUS §70](https://titus.uni-frankfurt.de/texte/etcs/arm/eznik/eznik070.htm) and directly linked §71; source spans, numeric/braced/slash markup-marker removal and whitespace boundaries. |
| `armenian-eznik-elc-alandoc-203` | [TITUS §293](https://titus.uni-frankfurt.de/texte/etcs/arm/eznik/eznik293.htm) and directly linked §294; source spans, numeric/slash-marker removal and whitespace boundaries. |
| `latin-vita-vergilii-donatus-auctus` | [Living Poets, Donatus auctus](https://livingpoets.dur.ac.uk/w/index.php/Draft:Donatus_auctus); current primary HTML text, numeric footnote-marker removal and whitespace boundaries. |

Every accepted final UTF-8 string hashes to its **original deposited** `reference_sha256`, and its Unicode character length matches the original reference count. Strings were selected from current primary HTML-derived text after documented extraction conventions. Publisher repository boundary files were used only to locate/identify target passages, not as a license or substitute for primary-source evidence. Chronicles' late-added boundary is absent from the July pinned reference-work file; its current publisher boundary file is separately hashed, while its target hash remains the original pinned deposit's hash. None of these conventions establishes the fidelity of the benchmark reference to its historical page image.

The TITUS pages were accessible through normal public HTTPS requests. Their inspected footer prohibits republication without permission; it does not state a private-reading/download prohibition. Consequently this work retains the passages privately for the authorized numerical evaluation and makes **no redistribution/training-license claim**. [Living Poets' own copyright page](https://livingpoets.dur.ac.uk/w/index.php/Copyright) declares its collections public domain, while the text page has a default CC BY/public-domain footer; the benchmark's modern-critical-edition provenance remains a reason to avoid asserting unrestricted redistribution from that default alone.

## Remaining eight gaps

- **Six Chinese passages:** ordinary requests to the exact `ctext.org` source URLs returned HTTP 200 security-challenge pages rather than source text. The response directs researchers toward institutional subscription/API arrangements. No challenge was executed or bypassed, no credentials were used, and no alternate mirror/edition was substituted. These are access-blocked, not recovered or hash-verified references.
- **`armenian-eznik-elc-alandoc-157`:** current TITUS §220 and linked §221 are available, but the boundary candidate has a full stop absent from the extracted primary passage. An exact hash was not obtained; no punctuation was invented or inserted to force a match. This is an exact-text gap, not a claim that the work is unavailable.
- **`hebrew-sefer-hayirah-blessings`:** the ordinary Sefaria page returned the intended Vilna 1886 version metadata, but its edition license is explicitly `unknown`. [Current Sefaria terms](https://www.sefaria.org/terms), updated April 15, 2026, permit licensed data/API access while separately restricting commercial exploitation without consent and automated crawling. The version-specific permission remains unresolved; no recovered passage was accepted and no additional scraping/API recovery was attempted. Public readability is not treated as blanket permission.

No authors or institutions were contacted, no login/subscription/403 bypass was attempted, and no large archives/images were acquired. One metadata-inspection command accidentally emitted upstream boundary-reference values into the tool transcript because its field redaction omitted the actual `reference` key. The parent was notified and further inspection was restricted to metadata/hashes. This cannot be erased retroactively; no such passage was placed in tracked files, public reports, external-provider prompts or model inputs.

## Reproduce the separate private pass

The original input files must remain unchanged; choose a **fresh ignored private output directory**. The optional overlay path and SHA256 are explicit, avoiding implicit recovery or replacement of the public references:

```sh
node scripts/reproduce-source-library.mjs \
  .artifacts/vlm/source-library-reproduction-2026-11-06/original \
  .artifacts/vlm/source-library-audit-2026-11-06/metrics.mjs \
  .artifacts/vlm/source-library-private-references-2026-11-06/scored-output-v1 \
  .artifacts/vlm/source-library-private-references-2026-11-06/recovered-references.private.json \
  e39f5e07c020922549b92053f4c5acb5aa79e1be44930faad1888fa0a7369b8d
```

This command is a recipe, **not evidence that this reviewer executed the private pass**. The root reproduction owner runs it separately. The wrapper records `referenceAccess` as published/private-recovered/withheld, preserves original tables and published values, verifies original and recovered exact hashes, pins the entire overlay's bytes, and refuses duplicate/unknown/already-published overlay identities. Recovered references and output must never be supplied to the local vision model: the model receives the page image and transcription prompt only.

Added seven hermetic private-overlay controls to the existing fifteen wrapper tests: **22/22 pass** under Node v22.22.2. They check exact text/hash, unknown/duplicate/included override refusal, missing/invalid provenance and source-URL mismatch, silent preservation of original withholding and unrecovered entries, empty overlays, and refusal of absent/wrong overlay pins before JSON use. The tests use generated strings only and do not read private passage text or call providers. Receipt: `.artifacts/vlm/source-library-audit-2026-11-06/wrapper-private-tests.log`.
