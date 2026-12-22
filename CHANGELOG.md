# Changelog

Versions follow [semantic versioning](https://semver.org).

## 1.3.1 (2026-12-22)

- Fixed: a Logitech keyboard or mouse at rest can take over a second to answer. Design gave up too soon and kept showing an old
  battery level.
- Reading devices behind a wireless receiver takes under a second instead of five.
- Fixed: an app Windows has no shortcut for, such as a portable app, could show an empty space in the dock. It now gets the icon and
  the name of its program.
- Fixed: Design could sometimes start without the space of the top bar being reserved, and maximised windows went under the bar until
  Design was restarted.
- Fixed: pressing Win+D after a click on the desktop could hide every widget.
- Busiest apps always names the app using the most memory, even in the small widget.

*Corrigé : un clavier ou une souris Logitech au repos peut mettre plus d'une seconde à répondre ; Design n'attendait pas assez et gardait
une ancienne charge à l'écran. La lecture des appareils sans fil prend moins d'une seconde au lieu de cinq. Une application que Windows
ne connaît pas, portable par exemple, a maintenant son icône et son nom dans le dock au lieu d'une case vide. La place de la barre du
haut est toujours réservée au lancement : il arrivait que les fenêtres agrandies passent dessous jusqu'à la relance. Applications
gourmandes nomme toujours l'application qui prend le plus de mémoire, même dans le petit widget.
Win+D, après un clic sur le bureau, ne cache plus les widgets.*

## 1.3.0 (2026-12-22)

- Widgets, menus, tooltips and the dock now leave their backgrounds, shadows and gauges to Windows composition. The dock resizes
  twice as fast, menus open sooner, and Design uses less memory when idle.
- Widgets light up under the pointer, gauges glide to their new value, and widgets hidden behind a window stop updating.
- Weather says when the rain should start or stop, with the amount drawn under the temperature curve.
- Devices shows larger batteries and says which one to charge. A reading taken before a device fell asleep is dimmed and dated.
  Fixed: Logitech batteries could show the level of another device, or an outdated one.
- Desktops shows full-size thumbnails and a "New" tile. Reminders can be added from the card. The small calendar shows the week.
- Files, Shortcuts, Countdowns and Devices use the whole card, however many items they have.
- The live island takes on the colour of the album cover, and its content rises as it opens.
- Busiest apps and Screen time show the names people know instead of file names.

*Fonds, ombres et jauges sont confiés à la composition de Windows : le dock change de taille deux fois plus vite, les menus s'ouvrent plus
tôt et Design prend moins de mémoire au repos. Les widgets s'éclairent sous la souris et ceux que cache une fenêtre cessent de se mettre à
jour. La météo dit quand la pluie doit commencer ou s'arrêter. Appareils montre de plus grandes piles, dit laquelle recharger et date un
relevé ancien ; la charge des appareils Logitech est corrigée. Bureaux montre des miniatures en pleine taille et une case « Nouveau », un
rappel s'ajoute depuis sa carte, le petit calendrier montre la semaine. L'île active prend la couleur de la pochette. Applications
gourmandes et Temps d'écran donnent le nom courant des applications.*

## 1.2.0 (2026-12-22)

- Win+T goes to the dock and Win+B to the bar; both can be used entirely from the keyboard.
- Dock magnification follows the pointer on every frame, and moving across the dock is smoother.
- Double-click the dock to return to its original size, and again to get yours back. The dock, system and widget menus can reset
  their settings, then restore yours.
- Menus slide, open submenus more forgivingly and scroll when they are taller than the screen. They show the current state: Wi-Fi
  signal, sound output, size of a widget, number of items in the Recycle Bin.
- Labels in the bar give the state and shortcut of each icon. A short bar in the dock marks the app in front.
- A window you pick in the dock comes to the front even when Windows refuses the first request.
- Every choice is remembered, including "Reopen apps" in the shutdown box, the tab of the Files widget and the dock magnification.
- The dock shrinks to fit the screen when many apps are open.
- Slow answers from File Explorer or an app no longer hold up the dock, the menus or the widgets. An icon Windows fails to give is
  asked for again.
- `mutants.ps1` writes far less to disk and takes `-Fichiers` to try only some files.

*Win+T mène au dock et Win+B à la barre, qui s'utilisent entièrement au clavier. L'agrandissement du dock suit la souris à chaque
image. Un double-clic sur le dock rend sa taille d'origine, un second vous rend la vôtre ; les menus du dock, du système et des
widgets remettent leurs réglages à l'origine, puis vous rendent les vôtres. Les menus glissent, défilent quand ils dépassent l'écran
et montrent l'état en cours : signal Wi-Fi, sortie audio, taille d'un widget, contenu de la Corbeille. Les étiquettes de la barre
donnent l'état et le raccourci de chaque icône, et une barrette marque dans le dock l'application de devant. Une fenêtre choisie dans
le dock passe devant même quand Windows refuse la première demande. Tous les choix sont retenus. Le dock rétrécit pour tenir dans
l'écran. Une réponse lente de l'Explorateur ou d'une application ne retient plus le dock, les menus ni les widgets. Le banc de mutants
écrit beaucoup moins sur le disque.*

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
