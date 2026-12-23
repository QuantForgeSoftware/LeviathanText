#!/usr/bin/env python3
"""Deterministic train/validation line selection for fine_tune.py.

Validation crop IDs are held fixed across seeds: the validation subset is
ranked with a constant seed so every seed is scored on the same crops.
Train subsets still depend on the run seed (sampling and shuffling order).
"""
from __future__ import annotations
import hashlib

VALIDATION_SELECTION_SEED = 20261217


def stable_rank(seed: int, identifier: str) -> bytes:
    return hashlib.sha256(f"{seed}:{identifier}".encode()).digest()


def select_lines(records: list[dict], split: str, limit: int | None, seed: int) -> list[dict]:
    usable = [r for r in records if r["split"] == split and r.get("trainingLabel")]
    usable.sort(key=lambda r: r["id"])
    if limit is not None and len(usable) > limit:
        usable = sorted(usable, key=lambda r: stable_rank(seed, r["id"]))[:limit]
        usable.sort(key=lambda r: r["id"])
    return usable


def select_train(records: list[dict], limit: int | None, seed: int) -> list[dict]:
    return select_lines(records, "train", limit, seed)


def select_validation(records: list[dict], limit: int | None) -> list[dict]:
    """Validation selection independent of the run seed."""
    return select_lines(records, "validation", limit, VALIDATION_SELECTION_SEED)
