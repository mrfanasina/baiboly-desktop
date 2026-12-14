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
- [x] Générer le vrai QR dans ce carré (paquet QRCoder 1.9.0) — même UX que
      le transfert WiFi du mobile ; serveur arrêté → message au lieu du QR
- [ ] Écrire le mini-client Android (OkHttp WebSocket ~150 lignes) qui envoie
      `{"action":"next|previous|blank|select","verse_index":n}`
- [ ] Décider des vraies valeurs d'actions partagées avec l'app mobile existante

## 4. IA (compléter le portage du mobile)
- [x] Fenêtre discussion IA complète (chat, historique restauré comme
      `reprendreConversation` côté Java)
- [x] Rendu Markdown des réponses (contrôle maison `MarkdownTextBlock`,
      équivalent Markwon, sans dépendance)
- [x] Système instruction : thème du mois (lohahevitra) et verset à
      mémoriser réinjectés depuis `baiboly_mg.db` (`GetMonthTheme` /
      `GetMemoryVerse`), comme côté `GeminiClient.java`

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
- [x] Fihirana : solfa (SolfaActivity), playback (PlaybackService /
      PlaybackManager) — versions locales dans `playbacks.db`, import d'un
      fichier du PC, téléchargement depuis le serveur, lecture via
      `mpv`/`ffplay` ou lecteur système
- [x] Fihirana : mini-lecteur global (barre en bas, visible sur toutes les
      pages : titre du hira, ouverture de la page, arrêt)
- [x] Fihirana : mode session — dans une session Fandaharana, les hira se
      jouent tout seuls et la session avance à la fin du morceau
      (case « Hira auto », arrêt avec « Ajanona » ou la fin de session)
- [x] Fandaharana : programmes, ajout d'andininy / hira / fanekena,
      favoris, réordonnancement, session de lecture (pas de drag & drop :
      boutons ↑/↓)
- [x] Litorjia : catalogue de gabarits, génération depuis le perikopa,
      arbre éditable, import / export JSON
- [x] Dictionnaire biblique : recherche, fiche, occurrences cliquables et
      « teny anio »
- [x] Notes : NotesActivity/NoteEditorActivity + RichTextCodec (JSON) —
      même `baiboly_notes.db`, même JSON, liste/filtres/épinglage/copie/
      suppression, éditeur avec blocs et couleurs, notes attachées à un
      verset (« Manoratra ») et à un hira
- [x] Chat IA complet : fenêtre de discussion, historique restauré
      (équivalent ChatHistoryDbHelper), rendu Markdown, nouvelle conversation
- [x] Réglages IA dédiés (AiSettingsActivity) : style, niveau, langue,
      longueur — persistés dans settings.json et injectés dans le prompt
      système (le choix de modèle reste la chaîne de repli automatique)
- [x] Recherche globale (GlobalSearchService) : versets, chants, fanekena,
      notes
- [x] Recherche globale : inclure les entrées du dictionnaire (l'écran
      Rakibolana existe, la recherche globale ne l'interroge pas encore)
- [x] Historique : liste, ouverture, suppression unitaire et effacement total
- [ ] Transfert WiFi : TransferActivity, QR, serveur/clients (le serveur de
      contrôle desktop existe, le transfert de fichiers non)
- [x] Notes : gras / italique / souligné / couleur de segment dans
      l'éditeur PC (boutons G I S, palette de couleurs, Ctrl+B/I/U),
      styles conservés ligne par ligne et JSON toujours compatible mobile
- [x] Détection des références bibliques à l'intérieur des paragraphes
      (`LinkedTextBlock` dans le Mofonaina), même ouverture directe
- [x] Annotations de versets (mots annotés) dans le lecteur desktop
- [x] Réglages : tailles de texte lecteur/plein écran, numéros de versets,
      « un verset par ligne », mémorisation de la fenêtre (persistés en JSON)
- [x] Réglages : thème clair/sombre (mode nuit) et page « À propos »
      (palette de ressources DynamicResource, appliquée à chaud) — restent la
      langue et l'écran de réglages Android complets
- [x] Mofonaina : calendrier (MofonainaCalendarActivity) et liste annuelle
      (fenêtre dédiée, modes Mofonaina / Perikopa)
- [x] Aina sy Fahasalamana (AinaOfDayActivity, AinaMofonainaRepository)
- [ ] Widgets : sans objet sur desktop

## 8. PowerPoint habillé + contrôleur de présentation (passe du 14/12/2026)

Fait :
- [x] Image de fond en vrai fond de diapositive (blipFill), voile de lisibilité
      réglable dans le modèle (ProjectionStyle.ImageVeil)
- [x] Transitions entre diapositives : fondu, glissement, balayage, cercle,
      zoom, aucune — choisies dans le panneau Projection (`Transition`) et
      écrites dans le .pptx ; mémorisées dans settings.json
- [x] Texte animé : apparition en fondu au clic dans le PowerPoint
      (`AnimateText`)
- [x] Diapositives séparateur : grand titre, couleur d'accent `TitleColor` ;
      option « Séparateurs » qui insère un séparateur avant chaque étape
      d'un programme Fandaharana (Litorjia utilise déjà ses sections)
- [x] Contrôleur flottant (`ProjectionControllerWindow`) : premier / dernier,
      précédent / suivant, noir, saut par numéro, liste cliquable
- [x] Page web de contrôle (`/` du serveur 8085, token requis) : flèches,
      noir, saut de diapositive
- [x] Actions distantes `first` et `last` acceptées par le serveur
- [x] Tailles préréglées type PowerPoint : Petite (48 pt · 6 lignes),
      Moyenne (72 pt · 5 lignes), Grande (100 pt · 4 lignes), Très grande
      (120 pt · 3 lignes) ; le texte trop long est coupé en plusieurs
      diapositives ; A− / A+ agrandissent encore après le choix
- [x] PowerPoint : la taille choisie est écrite telle quelle en points
      (100 → 100 pt, au lieu de 62 pt avant)
- [x] Menu de présentation sur l'écran projeté (comme PowerPoint) : bouton
      discret en bas à droite, grille de toutes les diapositives, un clic
      saute directement dessus ; Échap ou `G` ouvre/ferme la grille

Reste à faire :
- [ ] Animation choisie diapositive par diapositive dans l'interface (le modèle
      `ProjectionSlide.Transition` est prêt, l'écran ne règle que le global)
- [ ] Autres animations PowerPoint : morphing, apparition mot par mot,
      trajectoires, durées réglables
- [ ] Animer aussi la fenêtre de projection desktop (aujourd'hui elle change
      seulement le texte ; seul le .pptx est animé)
- [ ] Fond image pris sur le PC (aujourd'hui seulement le dossier `images/`
      embarqué), et voile réglable depuis l'écran
- [ ] Formats 4:3 / 16:10 et modèles PowerPoint prédéfinis (Bookman, serif…)
- [ ] Son ou vidéo de fond dans les diapositives
- [ ] Importer un .pptx existant pour réutiliser son modèle
- [ ] Contrôleur web : le serveur n'envoie pas encore la position réelle
      (le numéro affiché reste « Miandry… »)
- [ ] Séparateurs pour Litorjia choisis à la main (aujourd'hui seulement les
      sections de l'arbre)
- [ ] Vérifier à l'écran l'ouverture du .pptx généré (PowerPoint / LibreOffice)
      et la validité des balises d'animation, faute de `dotnet` sur cette machine
- [ ] Re-découper tout de suite le deck déjà affiché quand on change de taille
      (aujourd'hui le nouveau découpage s'applique à la projection suivante)
- [ ] Nombre de lignes maximum réglable à la main (5, 6…) et non seulement
      par les quatre préréglages

