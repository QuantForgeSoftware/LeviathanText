#!/usr/bin/env python3
"""Fit the training-only Greek word-boundary logistic models from v2 references.

Only rows on training physical leaves contribute. No validation/test text,
lexicon lookup, passage matching or recognizer output enters fitting. Output is
the JSON schema consumed by `image edition-draft --local-word-division`.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
import re
import sys
import unicodedata
from pathlib import Path

import numpy as np
from scipy import optimize, sparse, special

sys.path.insert(0, str(Path(__file__).resolve().parent))
import prepare_dataset as prep  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
TRANSCRIPTIONS = ROOT / "sources/transcriptions-v2.json"


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def pages_for(witness: str) -> list[dict]:
    parsed = json.loads(TRANSCRIPTIONS.read_text(encoding="utf-8"))
    for entry in parsed["witnesses"]:
        if entry["witness"] == witness:
            return entry["pages"]
    raise ValueError(f"unknown witness {witness}")


def line_examples(line: dict):
    """Yield ((left, right) context, is_gap) for every inter-letter boundary."""
    text = unicodedata.normalize("NFD", line["training"]).lower().translate(
        str.maketrans("ϲς", "σσ"))
    text = "".join(ch for ch in text if not unicodedata.combining(ch))
    for raw in re.findall(r"[α-ω ]+", text):
        word = ""
        gaps = set()
        for ch in raw:
            if ch == " ":
                gaps.add(len(word))
            else:
                word += ch
        for j in range(1, len(word)):
            left = ("\x02" * 4 + word[:j])[-4:]
            right = (word[j:] + "\x03" * 4)[:4]
            yield (left, right), int(j in gaps)


def examples(witness: str, skip_folios: frozenset[str] = frozenset()):
    for page in pages_for(witness):
        if prep.split_for_folio(page["folio_display"]) != "train":
            continue
        if page["folio_display"] in skip_folios:
            continue
        for line in prep.ref_page_lines(page):
            yield from line_examples(line)


def features(left: str, right: str):
    yield "bias"
    for i in range(1, 5):
        yield f"L{i}:" + left[-i:]
        yield f"R{i}:" + right[:i]
    for a, b in [(1, 1), (1, 2), (2, 1), (2, 2), (1, 3), (3, 1),
                 (2, 3), (3, 2), (3, 3)]:
        yield f"LR{a}:" + left[-a:] + "|" + right[:b]


def fit(witness: str, output: Path, skip_folios: frozenset[str] = frozenset()) -> None:
    counts: dict[tuple[str, str], list[int]] = collections.defaultdict(lambda: [0, 0])
    for key, is_gap in examples(witness, skip_folios):
        counts[key][is_gap] += 1
    totals: collections.Counter[str] = collections.Counter()
    for key, (negative, positive) in counts.items():
        for feature in features(*key):
            totals[feature] += negative + positive
    vocabulary = {feature: i for i, feature in enumerate(
        sorted(feature for feature, count in totals.items() if count >= 3))}
    columns: list[int] = []
    pointers = [0]
    for key in counts:
        columns.extend(vocabulary[f] for f in features(*key) if f in vocabulary)
        pointers.append(len(columns))
    matrix = sparse.csr_matrix((np.ones(len(columns)), columns, pointers),
                               shape=(len(counts), len(vocabulary)))
    positive = np.array([p for _, p in counts.values()])
    total = np.array([negative + p for negative, p in counts.values()])

    def objective(x: np.ndarray):
        z = matrix @ x
        value = float((np.logaddexp(0, z) * total - positive * z).sum() + .5 * (x * x).sum())
        gradient = matrix.T @ (special.expit(z) * total - positive) + x
        return value, gradient

    result = optimize.minimize(objective, np.zeros(len(vocabulary)), jac=True,
                               method="L-BFGS-B", options={"maxiter": 100})
    model = dict(formatVersion=1, additionThreshold=.70, removalThreshold=.15,
                 lexicon={}, features=vocabulary, weights=result.x.tolist())
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(model, ensure_ascii=False, indent=1) + "\n",
                      encoding="utf-8")
    print(json.dumps(dict(witness=witness, output=str(output), features=len(vocabulary),
                          contexts=len(counts), trainingGaps=int(positive.sum()),
                          trainingLetters=int(total.sum()), iterations=int(result.nit),
                          sha256=sha256_file(output)), indent=2))


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--witness", required=True, choices=["bezae", "bnf_grec17", "trinity_o424"])
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    fit(args.witness, args.out)


if __name__ == "__main__":
    main()
