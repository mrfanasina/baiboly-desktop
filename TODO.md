# Baiboly Desktop — TODO (à faire quand on aura du réseau / data)

## 1. Environnement & premier build
- [ ] Installer le SDK .NET 9 (dotnet-sdk) — une seule fois
- [ ] `dotnet restore` puis `dotnet build` — corriger le péage de versions (Avalonia 11.3.x x .NET)
- [ ] `dotnet run --project src/BaibolyDesktop` pour la première exécution
- [ ] Copier la base : `app/src/main/assets/baiboly_mg.db` → `data/baiboly_mg.db`
- [ ] Créer la solution : `dotnet new sln && dotnet sln add src/BaibolyDesktop`

## 2. Vérifications comportementales (sur vraie machine)
- [ ] Projection sur 2e écran : vérifier `Screens.All` + `WindowState.FullScreen`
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
- [x] Fenêtre discussion IA complète (chat, historique restauré comme
      `reprendreConversation` côté Java)
- [x] Rendu Markdown des réponses (contrôle maison `MarkdownTextBlock`,
      équivalent Markwon, sans dépendance)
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
- [x] Lecteur : choix compact toko / andininy voalohany / andininy farany
      avec aperçu du passage (plus de grille de chiffres), bouton Vakio et
      Projection de la plage, plein écran texte seul (référence, +/-, retour),
      marges réduites, texte plus grand par défaut (18 → 150) ; le clic sur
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
- [x] Mofonaina : lecture biblique réelle en haut, article en dessous,
      verset du jour, chants cliquables et archive dans une colonne latérale
- [x] Fihirana : réglage A-/A+ du texte des paroles, interligne proportionnel
- [x] Shell PC : navigation active, raccourcis Ctrl+K / Ctrl+I / Ctrl+H /
      Ctrl+, et Échap, navigation toko précédent/suivant dans le lecteur
- [x] Détecteur global partagé (accueil, recherche, Mofonaina, historique) :
      référence complète ou hira ouvert directement, sans grille de choix ;
      « Sal 1 » = Salamo 1 entier, « Lev 5:1-6 » = passage direct
- [x] ViewModel principal découpé par bloc : `MainViewModel.Bible.cs`,
      `.Home.cs`, `.References.cs`, `.Projection.cs`, `.Search.cs`,
      `.Background.cs`
- [x] Vues rangées en un dossier par écran sous `Views/` (Home, Bible,
      Search, Fihirana, Fanekena, Mofonaina, Reader, History, Settings,
      Shell, Dialogs, Projection, Shared) + `ARCHITECTURE.md`
- [x] Fond d'écran image sur l'accueil, le choix des livres et la liste des
      chants, choix dans les réglages, image prise dans `images/` ; les pages
      de lecture restent sur fond clair uni

Reste à porter, écran par écran (référence : app/src/main/java/com/fa/baiboly) :
- [ ] Fihirana : solfa (SolfaActivity), playback (PlaybackService /
      PlaybackManager), mini-lecteur global, mode session de programme
- [ ] Fandaharana : programmes, AddContentSheet, SongPickerSheet,
      BiblePickerSheet, drag & drop des items
- [ ] Litorjia : LitorjiaListActivity/DetailActivity, templates, import JSON,
      éditeur de nœuds
- [ ] Notes : NotesActivity/NoteEditorActivity + RichTextCodec (JSON)
- [x] Chat IA complet : fenêtre de discussion, historique restauré
      (équivalent ChatHistoryDbHelper), rendu Markdown, nouvelle conversation
- [ ] Réglages IA dédiés (AiSettingsActivity) : ton, longueur, modèle
- [ ] Recherche globale (GlobalSearchService) : chants, fanekena, IA, notes
- [x] Historique : liste, ouverture, suppression unitaire et effacement total
- [ ] Transfert WiFi : TransferActivity, QR, serveur/clients (le serveur de
      contrôle desktop existe, le transfert de fichiers non)
- [x] Détection des références bibliques à l'intérieur des paragraphes
      (`LinkedTextBlock` dans le Mofonaina), même ouverture directe
- [ ] Annotations de versets (notes libres)
- [x] Réglages : tailles de texte lecteur/plein écran, numéros de versets,
      « un verset par ligne », mémorisation de la fenêtre (persistés en JSON)
- [ ] Réglages : thème (mode nuit), langue, à propos
- [ ] Mofonaina : calendrier (MofonainaCalendarActivity) et liste annuelle
- [ ] Aina sy Fahasalamana (AinaOfDayActivity, AinaMofonainaRepository)
- [ ] Widgets : sans objet sur desktop

