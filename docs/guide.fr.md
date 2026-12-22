# Guide

[English](guide.md) · Français

L'installation, l'arrêt et le choix de la langue sont dans le [README](../README.fr.md).

- [Barre du haut](#barre-du-haut)
- [Dock](#dock)
- [Clavier](#clavier)
- [Lanceur](#lanceur)
- [Île active](#île-active)
- [Widgets](#widgets)
- [Fichiers de réglages](#fichiers-de-réglages)
- [Ce que Design change dans Windows](#ce-que-design-change-dans-windows)

## Barre du haut

À gauche se trouvent le menu système (le logo), puis le nom de l'application active et ses menus. Une fois un menu ouvert, passez
sur un autre titre pour ouvrir le sien. Le menu système mène à « À propos de ce PC », aux Paramètres, au Gestionnaire des tâches,
aux documents récents, à la veille, à l'arrêt et au verrouillage. Son sous-menu Design affiche ou masque l'île et les widgets, et
quitte le programme.

À droite, dans l'ordre :

| Icône | Clic | Autres gestes |
|---|---|---|
| Chevron | Icônes de notification | Clic droit sur une icône : menu de son application |
| Réseau | Réseaux disponibles | Clic droit : mode Avion et paramètres réseau |
| Volume | Sortie audio | Molette : régler ; clic du milieu : couper ; clic droit : mélangeur |
| Curseurs | Paramètres rapides | |
| Loupe | [Lanceur](#lanceur) | Clic droit : recherche de Windows |
| Heure | Notifications et calendrier | Clic droit : paramètres des notifications |

Survolez une icône pour voir son nom, son état et son raccourci Windows.

Dans tous les menus, les flèches déplacent la sélection, → ouvre un sous-menu, ← le referme, Début et Fin vont à la première et à
la dernière commande, Entrée ou Espace valide. Une lettre mène à la prochaine commande qui commence par elle. Un menu plus haut que
l'écran défile à la molette, aux flèches, ou quand la souris reste sur la flèche d'un de ses bouts.

## Dock

Le dock a deux sections, de part et d'autre d'un séparateur. À gauche, la Corbeille puis les épingles que vous y rangez ; à
droite, les épingles principales, suivies des applications ouvertes non épinglées. Un point signale une application qui a une
fenêtre, une barrette celle qui est devant.

**Souris**

| Geste | Effet |
|---|---|
| Clic | Affiche les fenêtres de l'application, les réduit si elle est déjà devant, ou la lance |
| Clic du milieu | Nouvelle fenêtre |
| Clic droit | Liste des fenêtres, nouvelle fenêtre, épingler ou retirer, afficher dans l'Explorateur, fermer |
| Survol | Nom de l'application, puis aperçus vivants. Un clic sur un aperçu va à la fenêtre, sa croix la ferme |

**Glisser-déposer**

- Glissez une icône pour la déplacer. Une application ouverte glissée parmi les épingles devient une épingle ; une épingle glissée
  hors du dock ou sur la Corbeille est retirée.
- Glissez une application, un fichier ou un dossier depuis l'Explorateur, le Bureau ou le menu Démarrer pour l'épingler.
- Lâchez des documents sur une application pour les ouvrir avec elle. Tenus au-dessus d'une application ouverte, ils font remonter
  sa fenêtre. Les applications du Microsoft Store ne s'éclairent que si elles savent ouvrir ce type de fichier.
- Lâchez des fichiers sur la Corbeille pour les supprimer. Ils restent restaurables.

**Progression et pastilles.** Une application qui montre une progression ou une pastille dans la barre des tâches les montre aussi
sur son icône du dock. La barre est jaune en pause et rouge en cas d'erreur. Une application qui demande votre attention rebondit
trois fois.

**Taille et affichage.** Étirez un bout du dock, ou tirez le séparateur vers le haut ou le bas, pour changer sa taille. Un clic
droit sur le fond active ou non l'agrandissement et le masquage automatique. Avec le masquage, les fenêtres agrandies prennent
toute la hauteur, et le dock revient quand la souris touche le bas de l'écran.

**Retour à l'origine.** Un double-clic sur le fond, un bout ou le séparateur rend la taille d'origine ; un second vous rend la
vôtre. Un double-clic sur un curseur de menu le remet aussi à l'origine. « Réglages d'origine », dans le clic droit du dock et dans
le menu système sous Design, remet tous les réglages de ce menu, puis propose de reprendre les vôtres. Les épingles et les notes ne
sont jamais touchées.

Au premier lancement, les épingles sont reprises de la barre des tâches de Windows.

## Clavier

Win+T mène au dock et Win+B à la barre.

| Touche | Effet |
|---|---|
| ← et →, Début, Fin | Passer d'un élément à l'autre, ou aller à un bout |
| Une lettre | Élément suivant dont le nom commence par elle |
| Entrée ou Espace | Comme un clic |
| ↓ dans la barre | Ouvrir le menu |
| ↑ dans le dock, ou la touche Menu | Menu du clic droit |
| Tab | Passer de la barre au dock, et retour |
| Échap | Revenir à l'application où vous étiez |

## Lanceur

Alt+Espace ou la loupe de la barre l'ouvre. Il liste toutes vos applications de A à Z, sans les liens web ni les fichiers
« lisez-moi » que les installateurs laissent dans le menu Démarrer.

Tapez pour chercher parmi :

- les applications ; entre deux qui conviennent autant, celle que vous lancez le plus passe devant
- les fenêtres ouvertes, par leur titre ou le nom de l'application ; Entrée ramène la fenêtre
- les commandes : verrouiller, redémarrer ou arrêter, couper le son, afficher le bureau, capturer l'écran, vider la corbeille,
  montrer ou masquer l'île et les widgets
- les pages des Paramètres, par leur nom ou un mot proche : « luminosité » mène à Affichage
- les fichiers de votre dossier personnel que Windows a indexés

Les accents, les majuscules et les tirets ne comptent pas : « wifi » trouve « Wi-Fi ». Le dernier résultat poursuit la recherche
dans l'Explorateur.

Les calculs et les conversions fonctionnent aussi : `1250 * 1,2`, `15 % de 240`, `12 km en mi`. Entrée copie le résultat sans
séparateur de milliers, prêt à coller dans un tableur.

Tant que Design tourne, Alt+Espace n'ouvre plus le menu de la fenêtre active. Pour le retrouver, décochez Design > Ouvrir le lanceur
avec Alt+Espace dans le menu système. Un autre raccourci se choisit dans les [fichiers de réglages](#fichiers-de-réglages). Si une
autre application utilise déjà ce raccourci, Windows le lui laisse et la case reste décochée.

Entrée ouvre le résultat choisi ; les flèches, Début et Fin en choisissent un autre. Échap efface la recherche, puis quitte le
dossier, puis ferme le lanceur.

## Île active

L'île est au milieu de la barre. Elle est vide quand il ne se passe rien et disparaît en plein écran.

**Ce qu'elle montre**

- La musique ou la vidéo en cours, avec sa pochette
- Les notifications, avec l'icône et le titre de l'application
- La progression des applications, les téléchargements terminés, les installations et mises à jour d'applications
- Les captures d'écran et le texte copié, sauf s'il est marqué protégé par un gestionnaire de mots de passe
- Les changements de volume, de sortie audio, de clavier, d'écran et de mode sombre
- Les appareils connectés ou retirés, avec leur charge quand ils la donnent
- L'alimentation : passage sur batterie ou onduleur, charge, batterie faible
- Le réseau perdu ou retrouvé, le Wi-Fi et le Bluetooth activés ou coupés
- Les avertissements : redémarrage demandé par Windows Update, antivirus ou pare-feu désactivé

Un point vert signale que la caméra est utilisée, un point orange le micro. Ouvrez l'île pour voir quelle application écoute ; un
clic sur cette ligne coupe ou rétablit le micro.

**Lecture.** Un clic sur l'île ouvre le lecteur. Un clic sur la piste avance la lecture, si l'application le permet. Quand
plusieurs applications jouent, les puces sous l'île passent de l'une à l'autre. Au clavier, Espace lance ou met en pause, ← et →
changent de morceau.

**Activités récentes.** Quand rien ne joue, l'île s'ouvre sur les activités en cours et récentes. Un clic sur une ligne rouvre ce
qu'elle annonçait, la molette fait défiler, un clic du milieu l'oublie. La liste garde vingt éléments, en mémoire seulement, et
jamais le texte copié.

**Notifications.** Tant que l'île les montre, Design coupe les bannières de Windows pour qu'elles n'apparaissent pas deux fois.
Elles arrivent toujours dans le centre de notifications. Les applications que vous avez rendues muettes dans Windows le restent,
et l'île se tait en mode Ne pas déranger.

Pour laisser les notifications à Windows, ou ne plus annoncer le texte copié, décochez-les dans le menu système, sous Design.

Pour masquer l'île, faites un clic droit dessus. Pour la retrouver : menu système, puis Design > Île active.

Si les effets d'animation sont désactivés dans Windows, l'île et le dock changent sans animation.

## Widgets

Les widgets sont posés sur le bureau, derrière vos fenêtres, et s'écartent des icônes.

**Galerie.** Faites un clic droit sur un widget puis « Ajouter des widgets… », ou passez par le menu système, Design > « Modifier
les widgets… ». La galerie montre chaque widget à sa vraie taille, avec vos données. Glissez-en un sur le bureau, ou cliquez dessus
pour l'ajouter. Survolez un widget et cliquez sur − pour le retirer. Tapez pour chercher par nom ou par famille.

Au clavier, les flèches, Début et Fin déplacent la sélection, Entrée ajoute le widget et Suppr le retire. Ses données sont gardées.

**Sur le bureau.** Glissez un widget pour le déplacer ; Échap annule. Un clic ouvre l'outil de Windows correspondant. Un clic droit
permet de changer sa taille, de le retirer ou de revenir à la disposition d'origine. La même commande vous rend ensuite la vôtre.

| Famille | Widgets |
|---|---|
| Journée | Calendrier, Météo, Soleil et Lune, Agenda, Rappels, Notes, Horloge, Progression, Comptes à rebours |
| Médias et notifications | Lecture en cours, Photo du jour, Notifications du jour, Temps d'écran |
| Outils | Raccourcis, Palette du fond d'écran, Calculs, Bureaux, Fichiers, Courriels, Corbeille |
| Machine | Poste, Activité, Réseau, Applications gourmandes, Appareils |

Quelques précisions :

- **Calculs** fait les opérations et les conversions : `12 km en mi`, `15 % de 240`, `4 Go en Mo`, `30 °C en °F`.
- **Calendrier** marque les jours fériés français quand Windows est réglé sur la France, ou avec `calendrier.pays=FR` dans les
  réglages. Pour ajouter les vôtres, écrivez-en un par ligne dans `donnees\feries.txt`, puis relancez Design :
  `06-24 Fête du village` pour une date fixe, `paques-2 Vendredi saint` pour une date comptée depuis Pâques.
- **Météo** annonce le prochain changement : l'heure où la pluie devrait commencer, ou s'arrêter.
- **Appareils** signale une batterie sous 20 %. Si un appareil dort, son dernier relevé est estompé et porte son heure.
- **Bureaux** montre chaque bureau virtuel ; un clic y mène.
- **Rappels** s'ajoutent depuis la carte : cliquez sur « Nouveau rappel » et tapez.
- **Agenda** et **Courriels** ont besoin qu'Outlook classique soit ouvert.
- **Réseau** donne les débits en bits par seconde, comme les fournisseurs d'accès.

Les widgets ne se mettent à jour que lorsque le bureau est visible.

## Fichiers de réglages

Ils sont dans le dossier `donnees`, à côté de `Design.exe`. Quittez Design avant de les modifier.

`reglages.txt` contient un `nom=valeur` par ligne :

| Réglage | Valeurs |
|---|---|
| `langue` | `fr` ou `en` |
| `dock.agrandissement` | Taille de l'icône sous la souris, de 100 à 300 % |
| `ile.affichee` | `1` affiche l'île, `0` la masque |
| `ile.copie` | `1` annonce le texte copié |
| `ile.notifications` | `1` montre les notifications dans l'île |
| `ile.redemarrage` | `1` montre dans l'île que Windows Update attend un redémarrage |
| `lanceur.raccourci` | Raccourci du lanceur, comme `Alt+Espace` ou `Ctrl+Maj+Espace` ; vide pour aucun |
| `widgets.affiches` | `1` affiche les widgets |
| `calendrier.pays` | `FR` pour les jours fériés français |

`dock.txt` liste les épingles : un identifiant d'application ou un chemin par ligne. `habitudes.txt` retient les applications que
vous ouvrez depuis le lanceur ; supprimez-le pour repartir de zéro.

L'heure et le premier jour de la semaine suivent les paramètres régionaux de Windows.

## Ce que Design change dans Windows

- **La barre des tâches** passe en masquage automatique et est cachée. Son réglage d'origine est d'abord noté dans
  `donnees\barre_windows.txt`, puis rétabli à l'arrêt. Après un plantage, `Design.exe /restaurer` fait de même.
- **De la place** est réservée en haut pour la barre (30 pixels) et en bas pour le dock, afin que les fenêtres agrandies tiennent
  entre les deux. En masquage automatique, le dock ne réserve rien.
- **Les icônes de notification** sont envoyées par les applications à la fenêtre de la barre des tâches. Design ouvre une fenêtre
  invisible qui les reçoit et transmet chaque message à l'Explorateur, qui reste à jour.
- **Les bannières de notification** sont coupées application par application tant que l'île les remplace. Leur état est noté avant ;
  s'il ne peut pas l'être, elles restent telles quelles.

Si l'Explorateur redémarre, Design cache la nouvelle barre et demande aux applications de renvoyer leurs icônes.
