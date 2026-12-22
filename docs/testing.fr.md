# Essais

[English](testing.md) · Français

## Essais des règles

```powershell
powershell -ExecutionPolicy Bypass -File outils\essayer.ps1 -SansIntegration
```

Cette commande compile le programme et joue environ 2 200 assertions en une dizaine de secondes, sans toucher au bureau. GitHub
lance la même à chaque proposition. Si Design tourne, seuls les essais sont recompilés, car Windows verrouille un exécutable en
marche.

Les essais se répartissent entre plusieurs processus. `sortie\Essais.exe /serie` les garde dans un seul.

Pour ne jouer qu'un groupe : `sortie\Essais.exe /groupes:Menus /chrono`.

Pour voir tous les widgets d'un coup, avec des données d'exemple : `sortie\Essais.exe /planche-remplie widgets.bmp`.

## Essais à l'écran

Ils se servent de la vraie souris et du vrai clavier : ne touchez pas à la machine pendant ce temps. Ils supposent un écran de
1920 × 1080 à 100 % et un Windows en français.

| Script | Ce qu'il vérifie |
|---|---|
| `outils\essayer.ps1` | Les essais des règles, puis `essais\integration.ps1` |
| `essais\integration.ps1` | Lance Design, se sert de la barre, du dock, de l'île, du lanceur et des widgets, puis vérifie que Windows est rendu |
| `essais\verrou.ps1` | Une fenêtre que Windows refuse de passer devant ne cache pas la barre. À lancer depuis un terminal |
| `essais\premier_plan.ps1` | La fenêtre choisie passe devant, même quand Windows refuse la première demande |
| `essais\tailles.ps1` | Toutes les façons de changer la taille d'une fenêtre : double-clic, boutons, Win+flèches, ancrage, plein écran |
| `essais\corbeille.ps1` | Fichiers, dossiers et épingles lâchés sur la Corbeille du dock |
| `essais\cartes.ps1` | Widgets glissés, annulés et déposés |
| `essais\galerie.ps1` | Widgets ajoutés et retirés depuis la galerie |
| `essais\lecteur_ecran.ps1` | Ce qu'un lecteur d'écran obtient de la barre, du dock et du lanceur, demandé par un autre programme |

Les cinq derniers demandent que Design tourne. Tous rendent vos réglages, vos épingles, le volume et la souris, même après une
erreur. Si l'un d'eux est tué en route, l'essai suivant ou `outils\relancer.ps1` remet les réglages et les épingles.

Codes de sortie : 0 réussi, 1 échec, 3 non jugé (une autre fenêtre gênait, quelqu'un d'autre a bougé la
souris, ou Windows n'a pas présenté le cas).

`integration.ps1 -RelancerExplorateur` redémarre aussi l'Explorateur, ce qui ferme les dossiers ouverts.

## Mutants

```powershell
powershell -ExecutionPolicy Bypass -File outils\mutants.ps1 -Niveau regles
```

Ajoutez `-Modifies` pour ne jouer que les défauts des fichiers changés depuis le dernier commit, ou `-Fichiers "Menu.cs,Volet.cs"`
pour choisir les fichiers.

Chaque ligne de `essais\mutants.txt` décrit un défaut. Le script les introduit un par un dans une copie des sources, et les
essais doivent échouer à chaque fois. S'ils passent encore, il manque un essai.

Les mutants « maquette » ont besoin du prototype HTML qui a servi à dessiner la première version ; il n'est pas dans le dépôt.
Sans lui, ils sont « non jugés » et le script sort avec le code 3.
