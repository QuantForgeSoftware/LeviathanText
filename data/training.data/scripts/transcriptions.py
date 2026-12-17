#!/usr/bin/env python3
"""Parse the three supplied diplomatic transcriptions into versioned structured JSON.

The input files are treated as read-only ground truth.  This parser preserves every
nonblank content row in source order, including text that appears before the first
``Col`` header, and records source character/byte offsets.  Diplomatic text is kept
separate from the cleaned visible training label; editorial restorations, omissions,
uncertain spans, unmatched braces, ``OM`` tokens and unusually long rows are marked.

Outputs (version 2; the original v1 snapshots are preserved):
  data/training.data/sources/transcriptions-v2.json
  data/training.data/sources/transcriptions-summary-v2.json
"""
from __future__ import annotations

import hashlib
import json
import re
import unicodedata
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

WITNESSES = [
    dict(
        id="bezae",
        title="Codex Bezae (Cambridge UL MS Nn.2.41)",
        file="Bezae_VMR-published_MAJ_spaced_TS-format.txt",
        script="majuscule",
        manifest_url="https://cudl.lib.cam.ac.uk/iiif/MS-NN-00002-00041",
    ),
    dict(
        id="bnf_grec17",
        title="BnF Grec 17",
        file="BnF-Grec17_init_JMW_MAJ_spaced_TS-format.txt",
        script="majuscule",
        manifest_url="https://gallica.bnf.fr/iiif/ark:/12148/btv1b10515747h/manifest.json",
    ),
    dict(
        id="trinity_o424",
        title="Trinity College Cambridge MS O.4.24",
        file="Cam-Trin-O.4.24_init_JMW_MIN_spaced_TS-format.txt",
        script="minuscule",
        manifest_url="https://mss-cat.trin.cam.ac.uk/Manuscript/O.4.24/manifest.json",
    ),
]

FOLIO_RE = re.compile(r"^Folio[ \t]+(.+?)[ \t]*\r?$", re.M)
COL_RE = re.compile(r"^Col\s+(\d+)\s*$")
LONG_LINE_CHARACTERS = 100


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def bezae_canvas_label(folio_display: str) -> str:
    """Map transcription folio label to CUDL canvas label."""
    base = re.sub(r"\s+Suppl$", "", folio_display).strip()
    base = re.sub(r"^0+", "", base)
    return base


def trinity_canvas_label(folio_display: str) -> str:
    m = re.fullmatch(r"(\d+)([rv])", folio_display)
    if not m:
        raise ValueError(f"Unexpected Trinity folio label: {folio_display!r}")
    return f"f{int(m.group(1)):03d}{m.group(2)}"


def bnf_canvas_label(folio_display: str) -> str:
    # Gallica's canvas labels are the plain folio side ('1r', '1v', ...).
    return folio_display.strip()


def is_greek_letter(ch: str) -> bool:
    """Greek and Coptic plus Greek Extended base letters remain training symbols."""
    return ("\u0370" <= ch <= "\u03ff") or ("\u1f00" <= ch <= "\u1fff")


def clean_training_label(raw: str) -> str:
    """Remove editorial bracketed restorations/lacuna marks; keep visible text.

    Preserves case, Greek and Greek Extended letters, word spaces and combining
    marks attached to Greek letters.  Other editorial punctuation is dropped.
    """
    text = raw.replace("\u00a0", " ")
    prev = None
    while prev != text:
        prev = text
        text = re.sub(r"\[[^\[\]]*\]", "", text)
        text = re.sub(r"\{[^{}]*\}", "", text)
    text = unicodedata.normalize("NFC", text)
    kept = []
    for ch in text:
        if ch.isspace():
            kept.append(" ")
        elif ch.isalpha() and is_greek_letter(ch):
            kept.append(ch)
        elif unicodedata.combining(ch):
            if kept and kept[-1] != " ":
                kept.append(ch)
    return re.sub(r"\s+", " ", "".join(kept)).strip()


def editorial_metadata(raw: str) -> dict:
    restorations = []
    omissions = []
    for match in re.finditer(r"\[([^\[\]]*)\]", raw):
        content = match.group(1).strip()
        if not content or set(content) <= {"-" , " ", "?", "."}:
            omissions.append(match.group(0))
        else:
            restorations.append(match.group(0))
    uncertain = [m.group(0) for m in re.finditer(r"\{[^{}]*\}", raw)]
    unmatched_brackets = raw.count("[") + raw.count("]") != 2 * (len(restorations) + len(omissions))
    unmatched_braces = len(uncertain) != raw.count("{") or len(uncertain) != raw.count("}")
    om_tokens = re.findall(r"(?<![A-Za-z])OM(?![A-Za-z])", raw)
    return dict(
        restorations=restorations,
        omissions=omissions,
        uncertainSpans=uncertain,
        unmatchedBrackets=unmatched_brackets,
        unmatchedBraces=unmatched_braces,
        omTokens=len(om_tokens),
        hasEditorialMarkers=bool(re.search(r"[\[\]{}]", raw)),
    )


def parse_file(spec: dict) -> tuple[dict, dict]:
    path = ROOT / spec["file"]
    raw_bytes = path.read_bytes()
    raw_sha = sha256_bytes(raw_bytes)
    text = raw_bytes.decode("utf-8")
    blocks = list(FOLIO_RE.finditer(text))
    pages = []
    stats = Counter()
    chars = Counter()
    training_chars = Counter()
    editorial_stats = Counter()
    long_lines = []
    for i, match in enumerate(blocks):
        block_start = match.start()
        body_start = match.end()
        block_end = blocks[i + 1].start() if i + 1 < len(blocks) else len(text)
        body = text[body_start:block_end]
        folio_display = match.group(1).strip()
        # Walk source lines with exact character and UTF-8 byte offsets.
        cursor = body_start
        byte_cursor = len(text[:body_start].encode("utf-8"))
        pending_lines = []
        columns: list[dict] = []
        current_column: dict | None = None
        for segment in body.splitlines(keepends=True):
            content = segment.rstrip("\r\n")
            stripped = content.strip()
            char_start = cursor
            char_end = cursor + len(content)
            byte_len = len(segment.encode("utf-8"))
            line_meta = dict(
                source_text=content,
                sourceCharStart=char_start,
                sourceCharEnd=char_end,
                sourceByteStart=byte_cursor,
                sourceByteEnd=byte_cursor + len(content.encode("utf-8")),
            )
            cursor += len(segment)
            byte_cursor += byte_len
            if not stripped:
                continue
            col_match = COL_RE.fullmatch(stripped)
            if col_match:
                number = int(col_match.group(1))
                current_column = dict(column=number, synthesized_header=False, header_line=stripped,
                                      preambleLines=0 if current_column is not None else len(pending_lines),
                                      lines=[])
                if current_column["preambleLines"]:
                    # Rows before the first Col header belong to that first column in source order.
                    for pending in pending_lines:
                        current_column["lines"].append(pending)
                    pending_lines = []
                columns.append(current_column)
                continue
            if current_column is None:
                pending_lines.append(dict(text=stripped, **line_meta))
            else:
                current_column["lines"].append(dict(text=stripped, **line_meta))
        if current_column is None:
            stats["pages_without_col_header"] += 1
            columns = [dict(column=1, synthesized_header=True, header_line=None,
                            preambleLines=0, lines=pending_lines)]
        elif pending_lines:
            raise AssertionError(f"unassigned preamble lines on {folio_display}")
        # Confirm each source line is represented once, in order, within this page.
        represented = [line["text"] for col in columns for line in col["lines"]]
        source_content = [ln.strip() for ln in body.splitlines()
                          if ln.strip() and not COL_RE.fullmatch(ln.strip())]
        if represented != source_content:
            raise AssertionError(f"source row order/count mismatch on {folio_display}")
        if spec["id"] == "bezae":
            label = bezae_canvas_label(folio_display)
        elif spec["id"] == "trinity_o424":
            label = trinity_canvas_label(folio_display)
        else:
            label = bnf_canvas_label(folio_display)
        page = dict(
            folio_display=folio_display,
            folio_key=label,
            canvas_label=label,
            sourceCharStart=block_start,
            sourceCharEnd=block_end,
            columns=[],
        )
        for col in columns:
            out_lines = []
            for idx, item in enumerate(col["lines"], 1):
                raw_line = item["text"]
                label_text = clean_training_label(raw_line)
                ed = editorial_metadata(raw_line)
                out_lines.append(dict(
                    line=idx,
                    raw=raw_line,
                    training=label_text,
                    visible_training=label_text,
                    has_editorial_markers=ed["hasEditorialMarkers"],
                    editorial=ed,
                    source_text=item["source_text"],
                    sourceCharStart=item["sourceCharStart"],
                    sourceCharEnd=item["sourceCharEnd"],
                    sourceByteStart=item["sourceByteStart"],
                    sourceByteEnd=item["sourceByteEnd"],
                ))
                chars.update(raw_line)
                training_chars.update(label_text)
                if not label_text:
                    stats["training_empty_lines"] += 1
                if ed["hasEditorialMarkers"]:
                    stats["lines_with_editorial_markers"] += 1
                if ed["restorations"]:
                    stats["lines_with_restorations"] += 1
                    editorial_stats["restoration_spans"] += len(ed["restorations"])
                if ed["omissions"]:
                    stats["lines_with_omissions"] += 1
                    editorial_stats["omission_spans"] += len(ed["omissions"])
                if ed["uncertainSpans"]:
                    stats["lines_with_uncertain_spans"] += 1
                if ed["unmatchedBrackets"]:
                    stats["lines_with_unmatched_brackets"] += 1
                if ed["unmatchedBraces"]:
                    stats["lines_with_unmatched_braces"] += 1
                if ed["omTokens"]:
                    stats["lines_with_om_tokens"] += 1
                    editorial_stats["om_tokens"] += ed["omTokens"]
                if len(raw_line) > LONG_LINE_CHARACTERS:
                    stats["long_lines"] += 1
                    long_lines.append(dict(folio=folio_display, column=col["column"], line=idx,
                                           characters=len(raw_line),
                                           preview=raw_line[:80]))
            page["columns"].append(dict(
                column=col["column"], synthesized_header=col["synthesized_header"],
                preamble_lines=col["preambleLines"], header_line=col.get("header_line"), lines=out_lines))
            stats["columns"] += 1
            stats["text_lines"] += len(out_lines)
            if col["preambleLines"]:
                stats["pages_with_preamble_before_header"] += 1
                stats["preamble_lines"] += col["preambleLines"]
            if not out_lines:
                stats["empty_columns"] += 1
        pages.append(page)
        stats["pages"] += 1
    parsed = dict(
        witness=spec["id"],
        title=spec["title"],
        script=spec["script"],
        source_file=spec["file"],
        source_sha256=raw_sha,
        source_bytes=len(raw_bytes),
        manifest_url=spec["manifest_url"],
        pages=pages,
    )
    summary = dict(
        witness=spec["id"],
        title=spec["title"],
        source_file=spec["file"],
        source_sha256=raw_sha,
        source_bytes=len(raw_bytes),
        page_count=stats["pages"],
        column_count=stats["columns"],
        line_count=stats["text_lines"],
        pages_without_col_header=stats["pages_without_col_header"],
        pages_with_preamble_before_header=stats["pages_with_preamble_before_header"],
        preamble_lines=stats["preamble_lines"],
        empty_columns=stats["empty_columns"],
        lines_with_editorial_markers=stats["lines_with_editorial_markers"],
        lines_with_restorations=stats["lines_with_restorations"],
        lines_with_omissions=stats["lines_with_omissions"],
        lines_with_uncertain_spans=stats["lines_with_uncertain_spans"],
        lines_with_unmatched_brackets=stats["lines_with_unmatched_brackets"],
        lines_with_unmatched_braces=stats["lines_with_unmatched_braces"],
        lines_with_om_tokens=stats["lines_with_om_tokens"],
        editorial_span_counts=dict(sorted(editorial_stats.items())),
        long_lines=stats["long_lines"],
        long_line_threshold=LONG_LINE_CHARACTERS,
        long_line_examples=long_lines[:20],
        training_empty_lines=stats["training_empty_lines"],
        first_folio=pages[0]["folio_display"] if pages else None,
        last_folio=pages[-1]["folio_display"] if pages else None,
        single_column_pages=[p["folio_display"] for p in pages if len(p["columns"]) == 1],
        pages_with_preamble=[p["folio_display"] for p in pages if p["columns"][0]["preamble_lines"]],
        raw_characters=sorted(chars),
        training_characters=sorted(training_chars),
        raw_character_counts=dict(sorted(chars.items())),
    )
    return parsed, summary


def main() -> None:
    out_dir = ROOT / "sources"
    out_dir.mkdir(parents=True, exist_ok=True)
    all_pages = []
    summaries = []
    for spec in WITNESSES:
        parsed, summary = parse_file(spec)
        summaries.append(summary)
        all_pages.append(parsed)
        print(
            f"{spec['id']}: {summary['page_count']} pages, {summary['column_count']} columns, "
            f"{summary['line_count']} lines, preamble={summary['preamble_lines']}, "
            f"editorial={summary['lines_with_editorial_markers']}, empty visible labels={summary['training_empty_lines']}"
        )
    total_rows = sum(s["line_count"] for s in summaries)
    assert total_rows == 16837, total_rows
    combined = dict(
        schema="leviathan-training-transcriptions-v2",
        totalRows=total_rows,
        witnesses=all_pages,
    )
    (out_dir / "transcriptions-v2.json").write_text(
        json.dumps(combined, ensure_ascii=False, indent=1) + "\n", encoding="utf-8"
    )
    (out_dir / "transcriptions-summary-v2.json").write_text(
        json.dumps(summaries, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )


if __name__ == "__main__":
    main()
