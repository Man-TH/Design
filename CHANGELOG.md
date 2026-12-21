# Changelog

Versions follow [semantic versioning](https://semver.org).

## 1.1.0 (2026-12-21)

- Alt+Space opens the launcher from any app. It now finds open windows, runs commands, does sums and conversions, and puts the apps
  you launch most first.
- The system menu has the settings that used to need a text file: notifications and copied text in the island, the launcher
  shortcut, starting at sign-in.
- The clock and the first day of the week follow the regional settings of Windows.
- The island no longer flashes when an app reports progress for less than a second.
- The launcher can be searched before its icons are read, and Enter pressed too early waits for the results. Icons are read four at
  a time and no longer hold up typing.
- Screen readers can read and press everything in the bar, the dock, the menus, the launcher, the island and the widgets.
- Backgrounds turn solid when transparency effects are off or a contrast theme is on in Windows.
- Settings, pins and launch history are saved in the background. Dropping an icon in the dock no longer freezes it for a quarter of a
  second, and a busy File Explorer no longer holds up the notification icons.
- Windows restarts Design if it crashes after running for a minute.
- Drawing and pointer handling run slightly above normal priority, ahead of background calculations.
- The island shows playing media even when Windows is slow to answer at sign-in.
- Temporary files left by an interrupted save are removed at the next start.
- Design loads its libraries, Notepad and File Explorer from the Windows folder only, never from the folder it was unzipped into.
- `ile.redemarrage=0` hides the notice that Windows Update is waiting for a restart.
- Building and testing are faster: unchanged programs are not rebuilt, tests run in parallel, and `mutants.ps1 -Modifies` tries only
  what has changed.

*Alt+Espace ouvre le lanceur depuis n'importe quelle application. Il trouve les fenêtres ouvertes, exécute des commandes, fait des
calculs et des conversions, et met devant les applications que vous lancez le plus. Le menu système contient les réglages qui
demandaient un fichier texte : notifications et texte copié dans l'île, raccourci du lanceur, lancement à l'ouverture de session.
L'heure et le premier jour de la semaine suivent les paramètres régionaux de Windows. L'île ne clignote plus quand une application
annonce une progression de moins d'une seconde. Le lanceur cherche avant d'avoir lu ses icônes, et Entrée tapée trop tôt attend les
résultats. Les icônes se lisent quatre à la fois et ne retiennent plus la frappe. Les
lecteurs d'écran lisent et actionnent toutes les surfaces. Les fonds deviennent pleins quand Windows coupe la transparence ou passe en
contraste élevé. Les enregistrements se font en arrière-plan : déposer une icône dans le dock ne le fige plus. Windows relance Design
s'il plante. Le dessin et la souris passent devant les calculs de fond. L'île montre la lecture en cours même
quand Windows tarde à répondre à l'ouverture de session. Les fichiers provisoires d'un enregistrement interrompu
sont retirés au lancement suivant. Les bibliothèques et les programmes de Windows ne se chargent plus que depuis son dossier. Compilation et essais sont plus rapides.*

## 1.0.1 (2026-12-21)

- The release now includes a ready-to-run `Design.zip`, built by GitHub Actions.
- English is the default language of the documentation; French versions end in `.fr.md`.
- Documentation and code comments rewritten to be shorter and clearer. The program itself has not changed.

*La version contient maintenant un `Design.zip` prêt à l'emploi, compilé par GitHub Actions. La documentation s'ouvre en anglais ;
les versions françaises finissent par `.fr.md`. Documentation et commentaires sont réécrits, plus courts et plus clairs. Le
programme n'a pas changé.*

## 1.0.0 (2026-12-21)

First public release: top bar, dock, live island, launcher and 25 widgets, in English and French, for Windows 11 and Windows 10
version 1809 and later.

*Première version publique : barre du haut, dock, île active, lanceur et 25 widgets, en français et en anglais, pour Windows 11
et Windows 10 à partir de la version 1809.*
