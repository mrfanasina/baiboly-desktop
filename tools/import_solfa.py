#!/usr/bin/env python3
"""Importe les solfa (partition SVG décodée) dans la base des chants.

Source : solfa.db produit par le projet solfa (tables songs / notes).
Destination : data/baiboly_mg.db, tables song_solfa_meta et song_solfa.

Les chants sont reliés par la clé stable du mobile : <sokajy>_<laharana>
(ex. ffpm_91), ce qui correspond à collection + numéro côté solfa.
Le script est idempotent : les deux tables sont recréées à chaque passage.
"""

from __future__ import annotations

import argparse
import sqlite3
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_SOURCE = ROOT.parent / "solfa" / "solfa.db"
DEFAULT_DEST = ROOT / "data" / "baiboly_mg.db"

SOLFA_LETTERS = set("drmfslt")
SYLLABLES = {"DO", "RÉ", "RE", "MI", "FA", "SOL", "LA", "SI", "TI", "SÔ"}
PUNCTUATION = set("'’`,.:;|-_–— ")


def classify(content: str) -> str:
    """solfa / lyric / mark, avec une règle plus stricte que la source.

    Un token n'est une note que s'il ne contient QUE des lettres de solfège
    et des marques de rythme : "fi-" ou "hi-trao" sont des paroles, pas des
    notes. Les syllabes toniques (DO, RÉ, SÔ…) restent de la notation.
    """
    text = content.strip()
    if not text:
        return "mark"

    bare = text.strip("'’`,.:;|-_–— ")
    if bare.upper() in SYLLABLES:
        return "solfa"

    for char in text:
        if char.lower() in SOLFA_LETTERS:
            continue
        if char in PUNCTUATION or char.isdigit() or char == "/":
            continue
        return "lyric"

    return "solfa" if any(c.lower() in SOLFA_LETTERS for c in text) else "mark"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE)
    parser.add_argument("--dest", type=Path, default=DEFAULT_DEST)
    args = parser.parse_args()

    if not args.source.exists():
        print(f"Base solfa introuvable : {args.source}", file=sys.stderr)
        return 1
    if not args.dest.exists():
        print(f"Base des chants introuvable : {args.dest}", file=sys.stderr)
        return 1

    src = sqlite3.connect(f"file:{args.source}?mode=ro", uri=True)
    dst = sqlite3.connect(args.dest)

    song_ids = {row[0] for row in dst.execute("SELECT id FROM songs")}
    solfa_songs = src.execute(
        "SELECT id, collection, number, key_sig, time_sig, tempo, pages, note_count "
        "FROM songs WHERE number IS NOT NULL ORDER BY id"
    ).fetchall()

    dst.executescript(
        """
        DROP TABLE IF EXISTS song_solfa;
        DROP TABLE IF EXISTS song_solfa_meta;

        CREATE TABLE song_solfa_meta (
            song_id    TEXT PRIMARY KEY,
            key_sig    TEXT,
            time_sig   TEXT,
            tempo      TEXT,
            pages      INTEGER NOT NULL DEFAULT 0,
            note_count INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE song_solfa (
            song_id  TEXT NOT NULL,
            page     INTEGER NOT NULL,
            line_no  INTEGER NOT NULL,
            seq      INTEGER NOT NULL,
            kind     TEXT NOT NULL,
            content  TEXT NOT NULL,
            PRIMARY KEY (song_id, page, line_no, seq)
        );

        CREATE INDEX idx_song_solfa_song ON song_solfa(song_id);
        """
    )

    imported = 0
    tokens = 0
    skipped: list[str] = []

    for solfa_id, collection, number, key_sig, time_sig, tempo, pages, note_count in solfa_songs:
        song_id = f"{collection.lower()}_{number}"
        if song_id not in song_ids:
            skipped.append(song_id)
            continue

        dst.execute(
            "INSERT INTO song_solfa_meta (song_id, key_sig, time_sig, tempo, pages, note_count) "
            "VALUES (?, ?, ?, ?, ?, ?)",
            (song_id, key_sig, time_sig, tempo, pages or 0, note_count or 0),
        )

        rows = src.execute(
            "SELECT page, line_no, seq, kind, content FROM notes "
            "WHERE song_id = ? ORDER BY page, line_no, seq",
            (solfa_id,),
        )
        batch = [
            (song_id, page, line_no, seq, classify(content), content)
            for page, line_no, seq, kind, content in rows
        ]
        dst.executemany(
            "INSERT INTO song_solfa (song_id, page, line_no, seq, kind, content) "
            "VALUES (?, ?, ?, ?, ?, ?)",
            batch,
        )
        tokens += len(batch)
        imported += 1

    dst.commit()

    meta_count = dst.execute("SELECT COUNT(*) FROM song_solfa_meta").fetchone()[0]
    token_count = dst.execute("SELECT COUNT(*) FROM song_solfa").fetchone()[0]
    orphan = dst.execute(
        "SELECT COUNT(*) FROM song_solfa_meta WHERE song_id NOT IN (SELECT id FROM songs)"
    ).fetchone()[0]

    print(f"Chants avec solfa : {meta_count} (importés : {imported})")
    print(f"Notes importées   : {token_count}")
    print(f"Orphelins         : {orphan}")
    if skipped:
        print(f"Chants absents de la base : {len(skipped)} → {skipped[:5]}")
    return 0 if orphan == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main())
