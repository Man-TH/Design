# Contributing

English · [Français](CONTRIBUTING.fr.md)

Issues and pull requests are welcome in English or French.

## Reporting a bug

Open an [issue](../../issues/new/choose) with your Windows version (`winver`), the steps, and the relevant lines of
`donnees\journal.txt`, the log next to `Design.exe`. Read those lines before you post them: the log is in French and names your
apps, your devices, the tracks you play and some file paths, which usually contain your Windows user name.

If you are planning a large change, open an issue first so we can agree on the approach.

## Building

Clone the repository. There is nothing else to install.

```powershell
powershell -ExecutionPolicy Bypass -File outils\compiler.ps1
powershell -ExecutionPolicy Bypass -File outils\essayer.ps1 -SansIntegration
```

The second command builds and runs the unit tests in under a minute. Quit Design first, because Windows locks a running
executable. [docs/testing.md](docs/testing.md) covers the on-screen tests and the mutation tests.

## Where things are

| Folder | Contents |
|---|---|
| `src/Natif/` | Windows calls: taskbar, notification area, windows, sound, network, notifications, DirectWrite |
| `src/Interface/` | Theme, drawing, base window class, menus |
| `src/Barre/` | Top bar and its menus |
| `src/Dock/` | Dock |
| `src/Capsule/` | Live island |
| `src/Lanceur/` | Launcher and its search |
| `src/Widgets/` | Widgets, their layout and the gallery |
| `src/Langue.cs` | French and English text |
| `essais/` | Unit tests (`Essais*.cs`), on-screen tests (`*.ps1`), mutants (`mutants.txt`) |
| `outils/` | Build, test, capture and restart scripts |
| `sortie/` | Build output and local data, ignored by Git |

Colors and dimensions all come from `src/Interface/Theme.cs`.

## Constraints

- **No dependencies.** .NET Framework 4.8 and Windows APIs only: no NuGet packages, no third-party code.
- **C# 5**, because that is what the compiler in Windows supports. No `$"…"`, `?.`, `=>` members or `nameof`.
- **Both languages.** Write visible text as `Langue.T("français", "English")`; a test rejects strings that have only one. If
  you only speak one of them, say so in the pull request and we will add the other. The log stays in French.
- **No polling.** React to Windows events, so that the program does nothing when nothing changes.
- **Restore everything.** Save a Windows setting before changing it, and put it back on exit.
- **Private by default.** No new network connection, no personal content in the log.
- **Names in French**, without accents. Comment the reason when the code does not show it. Save PowerShell scripts as UTF-8
  with a BOM, otherwise PowerShell 5 garbles the accents.

## Pull requests

One topic per pull request, branched from `main`. Add a test that fails without your change, and a line in
`essais/mutants.txt` if you add a rule. If the rendering changes, attach a screenshot.

Contributions are published under the [MIT license](LICENSE).
