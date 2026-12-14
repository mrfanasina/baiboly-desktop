# Architecture de Baiboly Desktop

Ce fichier explique seulement l'organisation. Le detail de chaque ecran est
dans son dossier, avec des commentaires courts dans le code.

## Principe general

L'application suit un MVVM simple :

- `Models/` : objets lus dans la base ou venant du site.
- `Data/` : acces SQLite, parseur de references, repository des marques.
- `Services/` : reseau (Mofonaina), reglages, serveur de controle mobile.
- `ViewModels/` : etat et commandes des ecrans. Aucune vue n'est creee ici.
- `Views/` : une vue Avalonia par ecran, avec son code-behind.
- `Controls/` : controles reutilisables, par exemple le texte a liens.

## Dossiers des vues

```text
Views/
  Shell/        MainWindow : sidebar, page active, projection, lecteur
  Shared/       Styles.axaml et Icons.axaml communs
  Home/         accueil, lecture du jour, perikopa, historique recent
  Bible/        choix du livre, du toko et de la plage d'andininy
  Search/       recherche plein texte et ouverture de references
  Fihirana/     liste des chants et lecture d'un chant
  Fanekena/     liste et lecture des fanekem-pinoana
  Notes/        liste des notes, fenêtre d'édition et aperçu enrichi
  Fandaharana/  programmes de culte, items et session de lecture
  Litorjia/     gabarits, arbre du culte, import/export JSON
  Aina/         méditation quotidienne du livret Aina sy Fahasalamana
  Dictionary/   dictionnaire biblique, fiche et occurrences
  Mofonaina/    lecture du jour, article, chants, archive et calendrier
  Reader/       lecteur plein ecran et menu d'un verset
  History/      historique complet
  Settings/     reglages, taille du texte et fond d'ecran
  Dialogs/      chat IA et QR d'appairage
  Projection/   fenetre du second ecran
```

Chaque dossier contient le `.axaml` et le `.axaml.cs` de son ecran. Le
namespace suit le dossier : `BaibolyDesktop.Views.Bible`, par exemple.

## ViewModel principal

`MainViewModel` est une classe partielle, decoupee par bloc :

- `MainViewModel.cs` : etat commun, navigation, reglages.
- `MainViewModel.Home.cs` : donnees de l'accueil.
- `MainViewModel.Bible.cs` : livre, toko, plage, lecture, plein ecran.
- `MainViewModel.References.cs` : detecteur et ouverture directe.
- `MainViewModel.Projection.cs` : projection et marques de versets.
- `MainViewModel.Search.cs` : recherche et explication IA.
- `MainViewModel.Background.cs` : choix du fond d'ecran.

Les autres ecrans ont leur propre ViewModel : `FihiranaViewModel`,
`MofonainaViewModel`, `MofonainaCalendarViewModel`, `FanekenaViewModel`,
`FandaharanaViewModel`, `LitorjiaViewModel`, `AinaViewModel`,
`DictionaryViewModel`, `HistoryViewModel`, `ProjectionViewModel`,
`NotesViewModel`, `NoteEditorViewModel` et `AiChatViewModel`.

## Notes

Les notes utilisent `data/baiboly_notes.db`, le meme schema que le mobile
(`notes`) et le meme JSON de texte enrichi (`Data/RichTextCodec.cs`, miroir
de `RichTextCodec.java`). Une note peut etre libre ou attachee a un verset
ou a un hira ; le menu d'un verset et le bouton d'un chant ouvrent
l'editeur. L'aperçu est rendu par `Controls/NoteRichText.cs`.

Les reglages IA (style, niveau, langue, longueur) sont dans `settings.json`
et convertis en consignes par `Services/AiPreferences.cs` avant chaque
appel a Gemini.

## Navigation

`MainViewModel.CurrentPage` choisit la page affichee par `MainWindow` :

```text
0 accueil | 1 Baiboly | 2 recherche | 3 Mofonaina
4 Fihirana | 5 Fanekena | 6 reglages | 7 historique | 8 notes
```

Le lecteur plein ecran est une surcouche (`IsReaderFullscreen`), pas une
page. Une reference complete ouvre directement le lecteur, sans passer par
le choix du chapitre. En fermant, on revient a la page d'origine ; si
l'ouverture venait de l'onglet Baiboly, on revient au choix des livres.

Le choix toko / debut / fin reste dans l'onglet Baiboly. Il utilise trois
listes compactes et un apercu, pas une grille de numeros.

## Projection et PowerPoint

`ProjectionViewModel` porte un deck de `ProjectionSlide` (Models) et l'index
courant. Deux modes partagent le meme affichage : lecture (un verset, un hira
ou un fanekena) et culte (tous les items d'un programme Fandaharana / Litorjia,
construits par `Services/ProjectionDeckBuilder.cs`). Chaque diapositive peut
surcharger taille, police, couleur, gras et fond (couleur ou image de
`images/`) ; les valeurs par defaut sont dans `settings.json`
(`Projection*`).

`Services/PptxWriter.cs` ecrit un vrai `.pptx` 16:9 sans dependance : une
diapositive par diapositive de projection, meme style et meme fond, texte
centre avec reduction automatique. Le panneau de projection et les ecrans
Fihirana / Litorjia / Fandaharana ouvrent le selecteur d'enregistrement.

## Fond d'ecran

`MainViewModel.BackgroundImageUri` pointe vers une image du dossier
`images/`. Le choix est fait dans Reglages et sauvegarde dans
`settings.json`. L'image sert uniquement a l'accueil, au choix des livres et
a la liste des chants. Les pages de lecture restent sur fond clair uni.

## Verification

Depuis la racine du depot :

```bash
./.dotnet/dotnet build src/BaibolyDesktop/BaibolyDesktop.csproj
```
