# Baiboly Desktop — TODO (à faire quand on aura du réseau / data)

## 1. Environnement & premier build
- [ ] Installer le SDK .NET 9 (dotnet-sdk) — une seule fois
- [ ] `dotnet restore` puis `dotnet build` — corriger le péage de versions (Avalonia 11.3.x x .NET)
- [ ] `dotnet run --project src/BaibolyDesktop` pour la première exécution
- [ ] Copier la base : `app/src/main/assets/baiboly_mg.db` → `data/baiboly_mg.db`
- [ ] Créer la solution : `dotnet new sln && dotnet sln add src/BaibolyDesktop`

## 2. Vérifications comportementales (sur vraie machine)
- [ ] Projection sur 2ᵉ écran : vérifier `Screens.All` + `WindowState.FullScreen`
      avec 2 écrans de densités différentes (DPI scaling au cas par cas)
- [ ] Raccourcis clavier : ←  →  espace flytta entraîner la projection
- [ ] Tester le serveur : curl /ping, puis connexion WebSocket depuis le mobile
      (curl -i -N --upgrade… ou navigateur dev tools sur http://IP:8085)
- [ ] GEMINI_API_KEY : env var locale + TODO fichier de config applicatif

## 3. Pairing mobile ↔ PC
- [x] Bouton QR dans la barre haute → modale avec un carré réservé au QR
      et l'URL de `PairingUrl` à sa base (aucune dépendance ajoutée)
- [ ] Générer le vrai QR dans ce carré (paquet QRCoder) — même UX que le
      transfert WiFi du mobile
- [ ] Écrire le mini-client Android (OkHttp WebSocket ~150 lignes) qui envoie
      `{"action":"next|previous|blank|select","verse_index":n}`
- [ ] Décider des vraies valeurs d'actions partagées avec l'app mobile existante

## 4. IA (compléter le portage du mobile)
- [ ] Fenêtre discussion IA complète (chat, historique restauré comme
      `reprendreConversation` côté Java)
- [ ] Rendu Markdown des réponses (Markdig, équivalent Markwon)
- [ ] Système instruction : ré-intégrer le thème du mois (lohahevitra,
      PerikopaService) comme côté `GeminiClient.java`

## 5. Portage des autres dépôts (au rythme des besoins)
- [ ] Fihirana (chants) : tables songs/authors/song_authors + affichage
- [ ] Fanekena, Perikopa (fandaharana/lectures), Aina sy Fahasalamana
- [ ] Notes (RichTextCodec JSON), favoris/marks, recherche FTS (bible_fts)
- [ ] Tsiky/commentaires documents — même code que le mobile au max

## 6. Packaging (une fois que tout tourne)
- [ ] `dotnet publish -r win-x64 -c Release --self-contained` (Windows)
- [ ] `dotnet publish -r linux-x64 -c Release --self-contained` (Linux, sans .NET à installer)
- [ ] Isolement sécurité : port fixe 8085, token sur /ping, fermer /ws sans token
- [ ] README packing + création .sln propre + CI GitHub Actions win+linux

## Risques / vérif. compilation du squelette écrit "à l'aveugle"
- [ ] `Window.Screens` / `Screens.All` : confirmer l'API exacte d'Avalonia 11
      (sinon `TopLevel`). Ajuster dans ProjectionWindow.axaml.cs
- [ ] `Command="{Binding Projection.PreviousCommand}"` : vérifier les
      noms générés par CommunityToolkit (NextCommand, PreviousCommand,
      BlankCommand, SendToProjectionCommand, ExplainCommand)
- [ ] `FrameworkReference Microsoft.AspNetCore.App` + Avalonia WinExe :
      si casse à la publication, extraire RemoteControlServer dans un
      second process/assembly

## 7. Portage complet du mobile — état & reste à faire

Fait dans cette passe :
- [x] Icône principale de l'app reprise des mipmap Android (toolbar + fenêtre)
- [x] Remplacement des emojis de l'UI par les VectorDrawable du mobile
- [x] Thème clair uniquement (fond blanc, texte noir)
- [x] Lecteur de versets simplifié : un seul paragraphe continu, numéros
      colorés, pas de saut de ligne par défaut (comme fragment_verse_page)
- [x] Tap sur un verset → menu Adikaina / Fanazavana IA / Manoratra / Sarobidy
      (surlignage + favori persistés dans baiboly_marks.db, même schéma)
- [x] Projection : le verset ENTIER est projeté, mis à l'échelle de l'écran ;
      Manaraka / Aizima avancent verset par verset
- [x] Lecteur : sélection pas à pas comme ChapterFragment (tous les toko →
      andininy voalohany → andininy farany, y compris le toko suivant, puis
      lecture automatique), bouton du bas = référence cliquable pour lire
      directement, plein écran texte seul (référence, +/−, retour), marges
      réduites, texte plus grand par défaut (18 → 120, pas de 4) ; le clic sur
      un verset propose copie / IA / surlignage / favori
- [x] Accueil, Baiboly, recherche FTS, Mofonaina (scraper + archive)
- [x] Fihirana : catégories, pavnum 3x4 comme le mobile (0 refusé en tête,
      limite selon l'effectif de la catégorie), liste + recherche (titre et
      paroles), lecture couplets/refrain, copie, hira précédent/suivant
- [x] Fanekena : liste avec pastille + extrait, lecture serif justifiée,
      copie, fanekena précédent/suivant
- [x] Accueil : aperçu Mofonaina (titre, date, fitarihana, andininy, hira) ;
      la page complète s'ouvre au clic, plus d'onglet dédié
- [x] Baiboly : choix des livres en deux colonnes AT/NT, cartes au fond
      teinté selon bible_sections.color (alpha 12 %), puis toko + texte

Reste à porter, écran par écran (référence : app/src/main/java/com/fa/baiboly) :
- [ ] Fihirana : solfa (SolfaActivity), playback (PlaybackService /
      PlaybackManager), mini-lecteur global, mode session de programme
- [ ] Fandaharana : programmes, AddContentSheet, SongPickerSheet,
      BiblePickerSheet, drag & drop des items
- [ ] Litorjia : LitorjiaListActivity/DetailActivity, templates, import JSON,
      éditeur de nœuds
- [ ] Notes : NotesActivity/NoteEditorActivity + RichTextCodec (JSON)
- [ ] Chat IA complet : AiExplanationActivity, historique (ChatHistoryDbHelper),
      rendu Markdown (équivalent Markwon), réglages IA (AiSettingsActivity)
- [ ] Recherche globale (GlobalSearchService) : chants, fanekena, IA, notes
- [ ] Historique : HistoryActivity/HistoryManageActivity (lister/supprimer)
- [ ] Transfert WiFi : TransferActivity, QR, serveur/clients (le serveur de
      contrôle desktop existe, le transfert de fichiers non)
- [ ] Annotations de versets + détection des références bibliques cliquables
- [ ] Réglages : thème (mode nuit), taille de texte, « un verset par ligne »,
      langue, à propos
- [ ] Mofonaina : calendrier (MofonainaCalendarActivity) et liste annuelle
- [ ] Aina sy Fahasalamana (AinaOfDayActivity, AinaMofonainaRepository)
- [ ] Widgets : sans objet sur desktop

