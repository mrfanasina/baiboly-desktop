# Baiboly Desktop (squelette C# / Avalonia)

Réécriture desktop du projet Android `com.fa.baiboly`, focalisée en priorité
sur la **projection double écran** contrôlable depuis le **mobile**, comme
discuté. .NET 9 + Avalonia 11 + Kotlin/Java restent sur le mobile existant.

## Architecture

```
                    ┌─────────────────────────────────────────────┐
                    │  BaibolyDesktop (Avalonia)                  │
                    │                                             │
   écran 1 (PC) ──► │  MainWindow (contrôle)                      │
                    │      │ ProjectionViewModel (état partagé)   │
                    │      ├── ProjectionWindow ──► écran 2 (*)   │
                    │      └── RemoteControlServer (Kestrel:8085) │
   mobile ──────────┤          ├─ GET  /ping  (token de pairing)  │
   (app existante)  │          └─ WS   /ws    {action:next|…}     │
                    │                                             │
                    │  BibleData → data/baiboly_mg.db (SQLite)    │
                    │  GeminiExplanationService (API REST)        │
                    └─────────────────────────────────────────────┘
```

(*) plein écran sur le 2e moniteur si présent, sinon le principal.

## Base de données — stratégie "même fichier, rien à migrer"

Le mobile embarque `baiboly_mg.db` (SQLite pré-rempli) dans ses assets.
Le desktop réutilise **exactement ce fichier** : même SGBD, mêmes tables
(`bible_books`, `bible_books_full`, `bible_verses`, `bible_fts`, `songs`, …),
mêmes numérotations de livres — donc une commande mobile « Gen 1 »
désigne exactement la même lecture côté PC, sans conversion ni mapping.

Étape à faire une fois (voir `data/README-db.txt`) :
copier `app/src/main/assets/baiboly_mg.db` → `data/baiboly_mg.db`.

## Correspondances Android → Desktop

| Android (Java)                    | Desktop (C#)                          |
|-----------------------------------|---------------------------------------|
| `models/Book|Chapter|Verse|Song`  | `Models/` (mêmes champs, plus title)  |
| `DatabaseHelper` + `BibleRepository` | Data/BibleDatabase (mêmes SQL)     |
| `AiExplanationService` + `GeminiClient` | Services/GeminiExplanationService |
| `models/Note|History|ChatMessage` | `Models/` (squelette, portage plus tard) |
| Transfert WiFi (nanohttpd + QR)   | Services/RemoteControlServer (Kestrel + WS, QR en TODO) |
| `AiExplanationActivity`           | (TODO — fenêtre chat)                 |

## Actions du mobile (protocole, à écrire côté Android)

```json
{"action":"next"} {"action":"previous"} {"action":"blank"}
{"action":"select","verse_index":0}
{"action":"show","reference":"Gen 1","book_number":1,"chapter":1}
```
(les 3 dernières sont dans MainViewModel.HandleRemoteCommand ; `show`
sera branché sur BibleDatabase.GetVerses au portage de l'UI mobile)
