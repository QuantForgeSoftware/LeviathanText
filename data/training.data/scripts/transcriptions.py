#!/usr/bin/env python3
"""Parse the three supplied diplomatic transcriptions into structured JSON.

The input files are treated as read-only ground truth.  Output:
  data/training.data/sources/transcriptions.json
  data/training.data/sources/transcriptions-summary.json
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

FOLIO_RE = re.compile(r"^Folio\s+(.+?)\s*$", re.M)
COL_RE = re.compile(r"^Col\s+(\d+)\s*$", re.M)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def bezae_canvas_label(folio_display: str) -> str:
    """Map transcription folio label to CUDL canvas label.

    Transcription uses zero-padded 3-digit folios and 'NNNv Suppl' for inserted
    leaves.  CUDL canvas labels are unpadded and omit the ' Suppl' suffix.
    """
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


def clean_training_label(raw: str) -> str:
    """Remove editorial bracketed restorations/lacuna marks; keep visible text.

    Preserves case, Greek letters, word spaces that exist in the diplomatic
    reference, and combining marks (e.g. overlines).  Other editorial punctuation
    (hyphens, parentheses, digits) is dropped.
    """
    text = raw.replace("\u00a0", " ")
    # Remove bracketed editorial material, including nested harmless forms.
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
        elif ch.isalpha() and "\u0370" <= ch <= "\u03ff":
            kept.append(ch)
        elif unicodedata.combining(ch):
            # Preserve combining marks only when attached to a Greek letter.
            if kept and kept[-1] != " ":
                kept.append(ch)
    return re.sub(r"\s+", " ", "".join(kept)).strip()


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
    for i, match in enumerate(blocks):
        start = match.end()
        end = blocks[i + 1].start() if i + 1 < len(blocks) else len(text)
        body = text[start:end]
        folio_display = match.group(1).strip()
        col_matches = list(COL_RE.finditer(body))
        columns = []
        if not col_matches:
            # Bezae f. 299r omits the 'Col 1' heading; its lines are one column.
            stats["pages_without_col_header"] += 1
            line_texts = [ln.strip() for ln in body.splitlines() if ln.strip()]
            columns.append(dict(column=1, lines=line_texts, synthesized_header=True))
        else:
            for j, cm in enumerate(col_matches):
                cstart = cm.end()
                cend = col_matches[j + 1].start() if j + 1 < len(col_matches) else len(body)
                lines = [ln.strip() for ln in body[cstart:cend].splitlines() if ln.strip()]
                columns.append(dict(column=int(cm.group(1)), lines=lines, synthesized_header=False))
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
            columns=[],
        )
        for col in columns:
            out_lines = []
            for idx, raw_line in enumerate(col["lines"], 1):
                label_text = clean_training_label(raw_line)
                out_lines.append(
                    dict(
                        line=idx,
                        raw=raw_line,
                        training=label_text,
                        has_editorial_markers=bool(re.search(r"[\[\]{}]", raw_line)),
                    )
                )
                chars.update(raw_line)
                training_chars.update(label_text)
                if not label_text:
                    stats["training_empty_lines"] += 1
                if out_lines[-1]["has_editorial_markers"]:
                    stats["lines_with_editorial_markers"] += 1
            page["columns"].append(dict(column=col["column"], synthesized_header=col["synthesized_header"], lines=out_lines))
            stats["columns"] += 1
            stats["text_lines"] += len(out_lines)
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
        empty_columns=stats["empty_columns"],
        lines_with_editorial_markers=stats["lines_with_editorial_markers"],
        training_empty_lines=stats["training_empty_lines"],
        first_folio=pages[0]["folio_display"] if pages else None,
        last_folio=pages[-1]["folio_display"] if pages else None,
        single_column_pages=[p["folio_display"] for p in pages if len(p["columns"]) == 1],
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
            f"{summary['line_count']} lines, editorial lines={summary['lines_with_editorial_markers']}, "
            f"empty training labels={summary['training_empty_lines']}"
        )
    combined = dict(
        schema="leviathan-training-transcriptions-v1",
        witnesses=all_pages,
    )
    (out_dir / "transcriptions.json").write_text(
        json.dumps(combined, ensure_ascii=False, indent=1) + "\n", encoding="utf-8"
    )
    (out_dir / "transcriptions-summary.json").write_text(
        json.dumps(summaries, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )


if __name__ == "__main__":
    main()
