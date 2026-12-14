#!/usr/bin/env python3
"""
Serveur de test local imitant le mecanisme d'un hebergeur de fichiers.

Mecanisme reproduit :
  - la page /d/<slug> contient des jetons caches dans un <form> (op, id, rand) ;
  - un delai est impose avant de pouvoir envoyer le formulaire ;
  - le POST /api/download doit porter une signature md5 calculee a partir des jetons ;
  - une session (cookie) obtenue sur la page est exigee.

Tout est genere ici, sur 127.0.0.1. Aucun rapport avec un site reel.

Usage :
    python tools/scraping-demo/serveur_test.py [port]     # defaut 8765
    puis ouvrir http://127.0.0.1:8765/d/s0
"""
import hashlib
import http.server
import json
import secrets
import sys
import time
import urllib.parse
from string import Template

PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8765
DELAI = 3  # secondes de "preparation" imposees

FICHIERS = {
    "demo-part001.bin": b"contenu factice - partie 1\n" * 4000,
    "demo-part002.bin": b"contenu factice - partie 2\n" * 4000,
}
SLUGS = {f"s{i}": nom for i, nom in enumerate(sorted(FICHIERS))}

SESSIONS = {}  # sid -> timestamp d'emission


def signature(op: str, ident: str, rand: str) -> str:
    return hashlib.md5((op + ident + rand).encode()).hexdigest()


PAGE = Template("""<!doctype html>
<html lang="fr"><head><meta charset="utf-8"><title>Telechargement</title></head>
<body>
<h1>Votre fichier est pret</h1>
<p class="nom" data-slug="$slug">$nom</p>

<form id="dl" action="/api/download" method="post">
  <input type="hidden" name="op"   value="$op">
  <input type="hidden" name="id"   value="$ident">
  <input type="hidden" name="rand" value="$rand">
  <input type="hidden" name="file" value="$nom">
  <button type="submit">Telecharger</button>
</form>

<p>Preparation : <span id="compte">$delai</span> s</p>

<script>
  var DELAI = $delai;
  // Signature attendue par le serveur : md5 hexadecimal de op + id + rand.
  function signer(op, id, rand) {
    return md5hex(op + id + rand);
  }
</script>
</body></html>
""")


class Handler(http.server.BaseHTTPRequestHandler):
    server_version = "DemoHost/1.0"

    def log_message(self, fmt, *args):
        sys.stderr.write("[serveur] %s\n" % (fmt % args))

    def _repondre(self, code, corps, ctype="text/html; charset=utf-8", cookies=()):
        data = corps.encode("utf-8") if isinstance(corps, str) else corps
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        for cookie in cookies:
            self.send_header("Set-Cookie", cookie)
        self.end_headers()
        self.wfile.write(data)

    def _json(self, code, payload):
        self._repondre(code, json.dumps(payload), "application/json; charset=utf-8")

    def do_GET(self):
        chemin = urllib.parse.urlparse(self.path).path

        if chemin.startswith("/d/"):
            slug = chemin[3:]
            nom = SLUGS.get(slug)
            if nom is None:
                return self._repondre(404, "slug inconnu")
            sid = secrets.token_hex(8)
            SESSIONS[sid] = time.time()
            ident = hashlib.sha1((slug + sid).encode()).hexdigest()[:16]
            html = PAGE.substitute(
                slug=slug,
                nom=nom,
                op=secrets.token_hex(8),
                ident=ident,
                rand=secrets.token_hex(6),
                delai=DELAI,
            )
            return self._repondre(200, html, cookies=[f"sid={sid}; Path=/"])

        if chemin.startswith("/files/"):
            contenu = FICHIERS.get(chemin[7:])
            if contenu is None:
                return self._repondre(404, "fichier inconnu")
            return self._repondre(200, contenu, "application/octet-stream")

        return self._repondre(404, "page inconnue")

    def do_POST(self):
        if urllib.parse.urlparse(self.path).path != "/api/download":
            return self._repondre(404, "api inconnue")

        longueur = int(self.headers.get("Content-Length") or 0)
        corps = self.rfile.read(longueur).decode("utf-8")
        form = {k: v[0] for k, v in urllib.parse.parse_qs(corps).items()}

        sid = ""
        for morceau in (self.headers.get("Cookie") or "").split(";"):
            cle, _, valeur = morceau.strip().partition("=")
            if cle == "sid":
                sid = valeur

        if sid not in SESSIONS:
            return self._json(403, {"erreur": "session manquante ou invalide"})

        ecoule = time.time() - SESSIONS[sid]
        if ecoule < DELAI - 0.5:
            return self._json(
                429,
                {"erreur": f"trop tot, patientez encore {DELAI - ecoule:.1f}s"},
            )

        manquants = {"op", "id", "rand", "file", "signature"} - form.keys()
        if manquants:
            return self._json(400, {"erreur": f"champs manquants : {sorted(manquants)}"})

        if not secrets.compare_digest(
            signature(form["op"], form["id"], form["rand"]), form["signature"]
        ):
            return self._json(403, {"erreur": "signature invalide"})

        if form["file"] not in FICHIERS:
            return self._json(404, {"erreur": "fichier inconnu"})

        # Une seule utilisation par session, comme la plupart des hebergeurs
        SESSIONS.pop(sid, None)
        return self._json(200, {"url": "/files/" + form["file"], "nom": form["file"]})


def main():
    with http.server.ThreadingHTTPServer(("127.0.0.1", PORT), Handler) as httpd:
        print(f"Serveur de test sur http://127.0.0.1:{PORT}")
        print(f"Pages de telechargement : " + ", ".join(
            f"http://127.0.0.1:{PORT}/d/{s}" for s in SLUGS
        ))
        try:
            httpd.serve_forever()
        except KeyboardInterrupt:
            print("\nArret.")


if __name__ == "__main__":
    main()
