# Testing

English · [Français](testing.fr.md)

## Unit tests

```powershell
powershell -ExecutionPolicy Bypass -File outils\essayer.ps1 -SansIntegration
```

This builds the program and runs about 2,200 assertions in about ten seconds, without touching the desktop. GitHub runs the same
command on every pull request. If Design is running, only the tests are rebuilt, since Windows locks a running executable.

The tests run in several processes at once. `sortie\Essais.exe /serie` keeps them in one.

To run a single group: `sortie\Essais.exe /groupes:Menus /chrono`.

To check every widget at a glance, render them all with sample data:
`sortie\Essais.exe /langue:en /planche-remplie widgets.bmp`.

## On-screen tests

These tests move the real mouse and type on the real keyboard, so leave the machine alone while they run. They expect a
1920 × 1080 display at 100% and a French Windows.

| Script | What it checks |
|---|---|
| `outils\essayer.ps1` | Unit tests, then `essais\integration.ps1` |
| `essais\integration.ps1` | Starts Design, uses the bar, dock, island, launcher and widgets, then checks that Windows is back to normal |
| `essais\verrou.ps1` | A window that Windows refuses to bring forward does not hide the bar. Run it from a terminal |
| `essais\premier_plan.ps1` | The window you pick comes to the front, even when Windows refuses the first request |
| `essais\tailles.ps1` | Every way to resize a window: double-click, buttons, Win+arrows, snapping, full screen |
| `essais\corbeille.ps1` | Files, folders and pins dropped on the Recycle Bin in the dock |
| `essais\cartes.ps1` | Widgets dragged, cancelled and dropped |
| `essais\galerie.ps1` | Widgets added and removed from the gallery |
| `essais\lecteur_ecran.ps1` | What a screen reader gets from the bar, the dock and the launcher, asked from another process |

The last five need Design to be running. All of them put back your settings, pins, volume and pointer, even after an error. If one is killed
halfway, the next run or `outils\relancer.ps1` puts the settings and pins back.

Exit codes: 0 passed, 1 failed, 3 inconclusive (another window was in the way, someone else moved the mouse, or
Windows did not produce the case).

`integration.ps1 -RelancerExplorateur` also restarts File Explorer, which closes your open folders.

## Mutation tests

```powershell
powershell -ExecutionPolicy Bypass -File outils\mutants.ps1 -Niveau regles
```

Add `-Modifies` to try only the bugs in files you have changed since the last commit, or `-Fichiers "Menu.cs,Volet.cs"` to pick the
files yourself.

Each line of `essais\mutants.txt` describes a bug. The script adds them one at a time to a copy of the sources, and the tests
have to fail every time. If they still pass, a test is missing.

The `maquette` mutants need the HTML prototype the first version was drawn from, which is not in the repository. Without it
they are reported as inconclusive and the script exits with code 3.
