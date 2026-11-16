Copier ici la base SQLite de l'app Android :

    <projet-android>/app/src/main/assets/baiboly_mg.db
      →  data/baiboly_mg.db

C'est LE MÊME fichier que le mobile utilise (SQLite, pré-rempli, MG'65) :
même sgbd, mêmes tables, mêmes données ⇒ aucune migration à faire.
(TODO.md : plus tard, la fonctionnalité transfert WiFi du mobile pourra
se réutiliser pour pousser ce fichier vers le PC en un clic.)
