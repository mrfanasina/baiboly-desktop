#!/usr/bin/env python3
"""
Telechargeur parallele avec reprise et retries.

Usage:
    python tools/dl.py urls.txt -o ./dossier -w 3

Format de urls.txt (une entree par ligne) :
    https://exemple.com/fichier1.zip
    https://exemple.com/fichier2.zip#nom_local.zip     <- renomme le fichier
    # les lignes vides et les commentaires sont ignores
"""
import argparse
import os
import sys
import time
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path
from urllib.parse import urlparse

import requests

CHUNK = 1024 * 256


def nom_depuis_url(url: str) -> str:
    chemin = urlparse(url).path
    base = os.path.basename(chemin.rstrip("/"))
    return base or "fichier"


def telecharger(url: str, nom: str, dossier: Path, retries: int = 5, timeout: int = 60):
    dest = dossier / nom
    part = dest.with_name(dest.name + ".part")

    if dest.exists():
        print(f"[skip] {nom} deja present", flush=True)
        return dest

    for tentative in range(1, retries + 1):
        pos = part.stat().st_size if part.exists() else 0
        entetes = {"Range": f"bytes={pos}-"} if pos else {}
        total = 0
        recu = pos

        try:
            with requests.get(url, headers=entetes, stream=True, timeout=timeout) as r:
                if pos and r.status_code == 200:
                    # le serveur ignore le Range : on repart de zero
                    pos = 0
                    recu = 0
                    part.unlink(missing_ok=True)

                r.raise_for_status()
                total = int(r.headers.get("Content-Length", 0)) + pos
                debut = time.time()

                with open(part, "ab" if pos else "wb") as f:
                    for bloc in r.iter_content(CHUNK):
                        if not bloc:
                            continue
                        f.write(bloc)
                        recu += len(bloc)
                        ecoule = max(time.time() - debut, 1e-6)
                        vitesse = (recu - pos) / ecoule / 1024 / 1024
                        pct = f"{recu * 100 / total:5.1f}%" if total else "  ?  "
                        print(
                            f"\r[{nom[:40]:<40}] {pct} "
                            f"{recu / 1024 / 1024:7.1f} Mo  {vitesse:5.2f} Mo/s",
                            end="",
                            flush=True,
                        )
            print(flush=True)

            if total and recu < total:
                raise IOError(f"fichier incomplet ({recu}/{total} octets)")

            part.replace(dest)
            print(f"[ok]   {nom}", flush=True)
            return dest

        except Exception as e:
            reste = retries - tentative
            print(f"\n[err]  {nom} (tentative {tentative}/{retries}): {e}", flush=True)
            if reste == 0:
                raise
            time.sleep(min(2 ** tentative, 30))

    return None


def lire_liste(chemin: Path):
    entrees = []
    for ligne in chemin.read_text(encoding="utf-8").splitlines():
        ligne = ligne.strip()
        if not ligne or ligne.startswith("#"):
            continue
        if "#" in ligne:
            url, nom = ligne.split("#", 1)
            url = url.strip()
            entrees.append((url, nom.strip() or nom_depuis_url(url)))
        else:
            entrees.append((ligne, nom_depuis_url(ligne)))
    return entrees


def main():
    p = argparse.ArgumentParser(description="Telechargement parallele avec reprise")
    p.add_argument("liste", help="fichier texte contenant les URLs")
    p.add_argument("-o", "--dossier", default=".", help="dossier de destination")
    p.add_argument("-w", "--workers", type=int, default=3, help="telechargements simultanes")
    p.add_argument("-r", "--retries", type=int, default=5, help="tentatives par fichier")
    args = p.parse_args()

    dossier = Path(args.dossier)
    dossier.mkdir(parents=True, exist_ok=True)

    entrees = lire_liste(Path(args.liste))
    if not entrees:
        sys.exit("Aucune URL dans la liste.")

    print(f"{len(entrees)} fichier(s), {args.workers} en parallele -> {dossier.resolve()}\n")

    ok, ko = 0, []
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        futurs = {
            pool.submit(telecharger, u, n, dossier, args.retries): n
            for u, n in entrees
        }
        for fut in as_completed(futurs):
            try:
                fut.result()
                ok += 1
            except Exception as e:
                ko.append((futurs[fut], str(e)))

    print(f"\nTermine : {ok}/{len(entrees)} reussis")
    for nom, err in ko:
        print(f"  echec {nom}: {err}")
    sys.exit(1 if ko else 0)


if __name__ == "__main__":
    main()
