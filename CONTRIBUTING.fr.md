# Contribuer

[English](CONTRIBUTING.md) · Français

Les tickets et les propositions de code sont acceptés en français ou en anglais.

## Signaler un bogue

Ouvrez un [ticket](../../issues/new/choose) avec votre version de Windows (`winver`), les étapes et les lignes utiles de
`donnees\journal.txt`, le journal rangé à côté de `Design.exe`. Relisez ces lignes avant de les publier : le journal nomme vos
applications, vos appareils, les morceaux écoutés et des chemins de fichiers, qui contiennent en général votre nom de session.

Pour un changement important, ouvrez d'abord un ticket afin de se mettre d'accord sur l'approche.

## Compiler

Clonez le dépôt. Il n'y a rien d'autre à installer.

```powershell
powershell -ExecutionPolicy Bypass -File outils\compiler.ps1
powershell -ExecutionPolicy Bypass -File outils\essayer.ps1 -SansIntegration
```

La seconde commande compile et joue les essais des règles en moins d'une minute. Quittez Design avant, car Windows verrouille
un exécutable en marche. Les essais à l'écran et les mutants sont décrits dans [docs/testing.fr.md](docs/testing.fr.md).

## Où se trouve quoi

| Dossier | Contenu |
|---|---|
| `src/Natif/` | Appels à Windows : barre des tâches, zone de notification, fenêtres, son, réseau, notifications, DirectWrite |
| `src/Interface/` | Thème, dessin, fenêtre de base, menus |
| `src/Barre/` | Barre du haut et ses menus |
| `src/Dock/` | Dock |
| `src/Capsule/` | Île active |
| `src/Lanceur/` | Lanceur et sa recherche |
| `src/Widgets/` | Widgets, leur placement et la galerie |
| `src/Langue.cs` | Textes en français et en anglais |
| `essais/` | Essais des règles (`Essais*.cs`), essais à l'écran (`*.ps1`), mutants (`mutants.txt`) |
| `outils/` | Scripts pour compiler, essayer, capturer et relancer |
| `sortie/` | Produit de la compilation et données locales, ignorés par Git |

Les couleurs et les dimensions viennent toutes de `src/Interface/Theme.cs`.

## Contraintes

- **Aucune dépendance.** .NET Framework 4.8 et les fonctions de Windows, sans paquet NuGet ni code tiers.
- **C# 5**, la version que comprend le compilateur de Windows. Donc ni `$"…"`, ni `?.`, ni membres `=>`, ni `nameof`.
- **Les deux langues.** Un texte affiché s'écrit `Langue.T("français", "English")` ; un essai refuse ceux qui n'en ont qu'une.
  Si vous n'en parlez qu'une, dites-le dans la proposition et nous ajouterons l'autre. Le journal reste en français.
- **Pas de sondage.** On réagit aux événements de Windows : quand rien ne change, le programme ne fait rien.
- **Tout remettre en place.** Un réglage de Windows est noté avant d'être changé, et rétabli à l'arrêt.
- **Vie privée.** Pas de nouvelle connexion, pas de contenu personnel dans le journal.
- **Noms en français**, sans accents. Commentez la raison quand le code ne la montre pas. Enregistrez les scripts PowerShell en
  UTF-8 avec BOM, sinon PowerShell 5 abîme les accents.

## Proposer un changement

Un sujet par proposition, sur une branche partie de `main`. Ajoutez un essai qui échoue sans votre changement, et une ligne dans
`essais/mutants.txt` si vous ajoutez une règle. Joignez une capture si le rendu change.

Les contributions sont publiées sous [licence MIT](LICENSE).
