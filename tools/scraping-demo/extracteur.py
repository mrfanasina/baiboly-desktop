#!/usr/bin/env python3
"""
Extrait le lien direct d'une page de telechargement "type hebergeur".

Demonstration pedagogique, concue pour le serveur local
tools/scraping-demo/serveur_test.py.

Avertissement : ne l'utilise pas sur un site reel sans autorisation.
Le scraping est souvent interdit par les CGU, et le contournement de
mesures techniques de protection est encadre par la loi dans de nombreux
pays (en France, art. 323-1 et suivants du code penal).

Usage :
    python extracteur.py http://127.0.0.1:8765/d/s0
    python extracteur.py http://127.0.0.1:8765/d/s0 -o liens.txt
    # le fichier produits est directement lisible par tools/dl.py
"""
import argparse
import hashlib
import re
import sys
import time
from urllib.parse import urljoin

import requests
from bs4 import BeautifulSoup

UA = "Mozilla/5.0 (X11; Linux x86_64) scraping-demo/1.0"


def extraire_lien(url_page, session=None, verbeux=True):
    """Retourne (lien_direct, nom_fichier) pour une page de telechargement."""
    s = session or requests.Session()
    s.headers["User-Agent"] = UA

    # 1. Charger la page : le serveur renvoie aussi un cookie de session
    r = s.get(url_page, timeout=20)
    r.raise_for_status()
    soup = BeautifulSoup(r.text, "html.parser")
    if verbeux:
        print(f"  statut {r.status_code}, cookie recu : {'oui' if s.cookies else 'non'}",
              file=sys.stderr)

    # 2. Lire les champs caches du formulaire
    form = soup.find("form", id="dl")
    if form is None:
        raise RuntimeError("formulaire #dl introuvable dans la page")

    champs = {
        champ.get("name"): champ.get("value", "")
        for champ in form.find_all("input")
        if champ.get("name")
    }
    for requis in ("op", "id", "rand", "file"):
        if requis not in champs:
            raise RuntimeError(f"jeton manquant dans le formulaire : {requis}")
    if verbeux:
        print(f"  jetons : op={champs['op']} id={champs['id']} "
              f"rand={champs['rand']} file={champs['file']}", file=sys.stderr)

    # 3. Le delai impose est declare dans le JS. Le serveur refuse un POST trop tot,
    #    donc il faut attendre. C'est ce qui casse un simple `requests.get`.
    m = re.search(r"DELAI\s*=\s*(\d+(?:\.\d+)?)", r.text)
    delai = float(m.group(1)) if m else 0.0
    if delai:
        if verbeux:
            print(f"  attente imposee : {delai:.0f}s", file=sys.stderr)
        time.sleep(delai)

    # 4. La signature n'est pas dans le HTML : le site la calcule en JS.
    #    Ici la formule est lisible dans le <script> : md5(op + id + rand).
    signature = hashlib.md5(
        (champs["op"] + champs["id"] + champs["rand"]).encode()
    ).hexdigest()

    # 5. POST sur la meme session (cookie), avec le Referer de la page
    cible = urljoin(url_page, form["action"])
    rep = s.post(
        cible,
        data={**champs, "signature": signature},
        headers={"Referer": url_page},
        timeout=20,
    )
    if rep.status_code != 200:
        raise RuntimeError(f"POST refuse ({rep.status_code}) : {rep.text.strip()}")

    donnees = rep.json()
    nom = donnees.get("nom", champs["file"])
    return urljoin(url_page, donnees["url"]), nom


def main():
    p = argparse.ArgumentParser(description="Extrait un lien direct d'une page de telechargement")
    p.add_argument("url", help="URL de la page de telechargement")
    p.add_argument("-o", "--sortie", help="fichier ou ajouter 'lien#nom' (lisible par dl.py)")
    p.add_argument("-q", "--quiet", action="store_true", help="silencieux")
    args = p.parse_args()

    try:
        lien, nom = extraire_lien(args.url, verbeux=not args.quiet)
    except Exception as e:
        sys.exit(f"Echec : {e}")

    print(f"{lien}#{nom}")
    if args.sortie:
        with open(args.sortie, "a", encoding="utf-8") as f:
            f.write(f"{lien}#{nom}\n")
        if not args.quiet:
            print(f"  ajoute a {args.sortie}", file=sys.stderr)


if __name__ == "__main__":
    main()
