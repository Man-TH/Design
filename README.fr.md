<div align="center">

# Design

Une barre du haut, un dock, une île active, un lanceur et des widgets pour Windows, dans un seul exécutable de 750 Ko.

[![Vérifications](https://github.com/Man-TH/design/actions/workflows/verifier.yml/badge.svg)](https://github.com/Man-TH/design/actions/workflows/verifier.yml)
[![Licence MIT](https://img.shields.io/badge/licence-MIT-blue.svg)](LICENSE)

[English](README.md) · Français

<img src="docs/images/couverture.jpg" alt="Design : l'île active, cinq widgets et le dock, à contre-jour" width="100%">

</div>

Design cache la barre des tâches pendant qu'il tourne et la remet en place quand on le quitte. Il n'y a rien d'autre à
installer, il se passe des droits d'administrateur et occupe environ 70 Mo de mémoire au repos.

## Ce qu'il apporte

<img src="docs/images/bureau.jpg" alt="Le bureau de Windows avec la barre du haut, les widgets et le dock" width="100%">

**Barre du haut.** À gauche, l'application active et ses menus ; à droite, les icônes de notification, le réseau, le volume et
l'heure. La molette sur le volume le règle, un clic du milieu coupe le son.

**Dock.** Les icônes grandissent sous la souris et montrent l'aperçu vivant de leurs fenêtres, les téléchargements en cours et
les pastilles. Un document lâché sur une application s'ouvre avec elle ; tenu au-dessus, il fait d'abord remonter sa fenêtre.

**Clavier.** Win+T mène au dock, Win+B à la barre, et les flèches font le reste.

**Île active.** Ce qui se passe apparaît au milieu de la barre : le morceau en cours, une notification, un téléchargement
terminé, la capture que vous venez de faire. Quand une application écoute le micro, l'île la nomme, et un clic le coupe.

**Lanceur.** Alt+Espace ouvre un seul champ pour les applications, les fenêtres ouvertes, les pages des Paramètres, vos fichiers,
quelques commandes et les calculs. Tapez « luminosité » et vous arrivez sur Affichage ; tapez `15 % de 240` et Entrée copie le
résultat.

<img src="docs/images/demo.webp" alt="Le dock s'agrandit sous la souris, puis le lanceur s'ouvre et trouve une application" width="100%">

**Widgets.** Il y en a 25, en trois tailles au plus : calendrier, météo, rappels, notes, temps d'écran, charge du poste,
réseau, etc. La météo dit quand la pluie commence et quand elle s'arrête ; Appareils dit quelle batterie recharger d'abord.

<img src="docs/images/widgets.jpg" alt="Onze widgets remplis de données d'exemple" width="100%">

<table>
<tr>
<td width="50%"><img src="docs/images/menu.jpg" alt="Le menu système ouvert"></td>
<td width="50%"><img src="docs/images/dock.jpg" alt="Le dock, une icône agrandie sous la souris"></td>
</tr>
</table>

Tous les gestes et tous les réglages sont dans le [guide](docs/guide.fr.md).

## Installer

Il faut Windows 11, ou Windows 10 à partir de la version 1809, en 64 bits, avec .NET Framework 4.8 (déjà présent dans
Windows 11, et dans Windows 10 depuis la version 1903).

Téléchargez `Design.zip` depuis la [dernière version](../../releases/latest), extrayez-le dans un dossier que vous garderez et
lancez `Design.exe`. L'exécutable n'est pas signé : Windows peut afficher un avertissement ou refuser de le lancer. Si vous
préférez ne pas vous fier à un binaire, compilez-le ; cela prend quelques secondes avec le compilateur C# livré avec Windows :

```powershell
git clone https://github.com/Man-TH/design.git
cd design
powershell -ExecutionPolicy Bypass -File outils\compiler.ps1 -Cible programme
sortie\Design.exe
```

`Bypass` ne vaut que pour cette commande et ne change pas les réglages de PowerShell.

Pour quitter : menu système (le logo à gauche de la barre), puis Design > Quitter Design. Si un plantage vous laisse sans barre
des tâches, lancez `Design.exe /restaurer`.

<details>
<summary>Lancer Design à l'ouverture de session</summary>

Design ne s'ajoute jamais de lui-même au démarrage. Pour le faire, cochez Design > Lancer à l'ouverture de session dans le menu
système. Décochez pour l'annuler.

</details>

<details>
<summary>Changer la langue</summary>

Design est en français sur un Windows en français, et en anglais partout ailleurs. Pour choisir, quittez Design, ajoutez
`langue=fr` ou `langue=en` dans `donnees\reglages.txt`, à côté de `Design.exe`, puis relancez-le.

</details>

<details>
<summary>Désinstaller</summary>

Quittez Design, retirez-le du démarrage si vous l'y avez mis, puis supprimez son dossier. Les réglages, les épingles et les
journaux sont dans le sous-dossier `donnees` et partent avec lui.

</details>

## Limites connues

- La barre, le dock et les widgets ne s'affichent que sur l'écran principal.
- La compatibilité avec Windows 10 repose sur la vérification de toutes les fonctions de Windows appelées. Personne n'a encore
  signalé d'essai réel ; si vous le faites, [dites-nous ce que ça donne](../../issues).
- Les widgets Agenda et Courriels lisent Outlook classique, pas le nouvel Outlook.

## Ce qu'il touche

Design n'injecte pas de code dans les autres programmes, n'intercepte pas le clavier et n'installe pas de service. Avant de
changer un réglage de Windows, il en écrit la valeur d'origine sur le disque, pour pouvoir la rétablir même après un plantage.
[La liste complète des changements est dans le guide](docs/guide.fr.md#ce-que-design-change-dans-windows).

Il n'y a ni télémétrie ni compte. Le seul service contacté est [Open-Meteo](https://open-meteo.com), pour le widget Météo, avec
une position arrondie au centième de degré. Tout le reste demeure dans le dossier `donnees`.

Pour signaler une faille : [SECURITY.md](SECURITY.md).

## Contribuer

Rapports de bogue, idées et correctifs sont bienvenus, en français ou en anglais. Le code est en C# 5, sans aucun paquet ;
[CONTRIBUTING.fr.md](CONTRIBUTING.fr.md) explique où se trouve chaque chose.

## Licence

[MIT](LICENSE). Les prévisions viennent d'[Open-Meteo](https://open-meteo.com), sous licence
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) ; son service gratuit est réservé à un usage non commercial.

Design n'a aucun lien avec Microsoft. Windows est une marque de Microsoft Corporation.
