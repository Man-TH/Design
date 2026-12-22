<div align="center">

# Design

A top bar, a dock, a live island, a launcher and desktop widgets for Windows, in one 750 KB executable.

[![Checks](https://github.com/Man-TH/design/actions/workflows/verifier.yml/badge.svg)](https://github.com/Man-TH/design/actions/workflows/verifier.yml)
[![MIT license](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

English · [Français](README.fr.md)

<img src="docs/images/en/cover.jpg" alt="Design: the live island, five widgets and the dock, lit from behind" width="100%">

</div>

Design hides the Windows taskbar while it runs and puts it back when you quit. There is nothing else to install, it needs no
administrator rights, and it uses around 70 MB of memory when idle.

## What you get

<img src="docs/images/en/desktop.jpg" alt="The Windows desktop with the top bar, a column of widgets and the dock" width="100%">

**Top bar.** The active app and its menus on the left; notification icons, network, volume and clock on the right. Scroll on
the volume to change it, middle-click to mute.

**Dock.** Icons grow under the pointer and show live previews of their windows, download progress and badges. Drop a document
on an app to open it there, or hold it over the icon to bring the window forward first.

**Keyboard.** Win+T goes to the dock, Win+B to the bar, and the arrow keys do the rest.

**Live island.** Whatever is going on shows up in the middle of the bar: the current track, a notification, a finished
download, a screenshot you just took. When an app is listening to your microphone, the island names it, and one click mutes it.

**Launcher.** Alt+Space opens one field for apps, open windows, Windows Settings pages, your files, quick commands and sums. Type
"brightness" and you land on Display; type `15% of 240` and Enter copies the result.

<img src="docs/images/en/demo.webp" alt="The dock magnifies under the pointer, then the launcher opens and finds an app" width="100%">

**Widgets.** 25 of them, in up to three sizes: calendar, weather, reminders, notes, screen time, system load, network and more. Weather says when
the rain starts and when it stops; Devices says which battery to charge first.

<img src="docs/images/en/widgets.jpg" alt="Eleven widgets filled with sample data" width="100%">

<table>
<tr>
<td width="50%"><img src="docs/images/en/menu.jpg" alt="The system menu, open"></td>
<td width="50%"><img src="docs/images/en/dock.jpg" alt="The dock, one icon magnified under the pointer"></td>
</tr>
</table>

The [guide](docs/guide.md) covers every gesture and setting.

## Install

Windows 11, or Windows 10 version 1809 and later, 64-bit, with .NET Framework 4.8 (already there on Windows 11, and on
Windows 10 since version 1903).

Download `Design.zip` from the [latest release](../../releases/latest), extract it to a folder you will keep, and run
`Design.exe`. The executable is not signed, so Windows may warn you or refuse to run it. If you would rather not trust a
binary, build it yourself; it takes a few seconds and uses the C# compiler that ships with Windows:

```powershell
git clone https://github.com/Man-TH/design.git
cd design
powershell -ExecutionPolicy Bypass -File outils\compiler.ps1 -Cible programme
sortie\Design.exe
```

`Bypass` applies to that one command and does not change your PowerShell settings.

To quit, open the system menu (the logo at the left of the bar), then Design > Quit Design. If the program ever crashes and
leaves you without a taskbar, run `Design.exe /restaurer`.

<details>
<summary>Start Design when you sign in</summary>

Design never adds itself to startup. To do it, tick Design > Start when I sign in, in the system menu. Untick it to undo.

</details>

<details>
<summary>Change the language</summary>

Design is in French on a French Windows and in English everywhere else. To override that, quit Design, add `langue=en` or
`langue=fr` to `donnees\reglages.txt` next to `Design.exe`, and start it again.

</details>

<details>
<summary>Uninstall</summary>

Quit Design, remove it from startup if you added it, and delete its folder. Settings, pins and logs are in the `donnees`
subfolder and go with it.

</details>

## Known limits

- The bar, the dock and the widgets appear on the main display only.
- Windows 10 support comes from checking every API the program calls. Nobody has reported running it there yet; if you do,
  [tell us how it went](../../issues).
- The Schedule and Email widgets read classic Outlook, not the new one.

## What it touches

Design does not inject code into other programs, hook the keyboard or install a service. Before changing a Windows setting it
writes the original value to disk, so the setting can be restored even after a crash.
[Here is the full list of changes](docs/guide.md#what-design-changes-in-windows).

It has no telemetry and no account. The only thing it contacts is [Open-Meteo](https://open-meteo.com), for the Weather
widget, with your position rounded to a hundredth of a degree. Everything else stays in the `donnees` folder.

To report a vulnerability, see [SECURITY.md](SECURITY.md).

## Contributing

Bug reports, ideas and patches are welcome, in English or French. The code is C# 5 with no packages, and its identifiers are
in French; [CONTRIBUTING.md](CONTRIBUTING.md) shows where things are.

## License

[MIT](LICENSE). Weather data comes from [Open-Meteo](https://open-meteo.com) under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); its free service is for non-commercial use.

Design is not affiliated with Microsoft. Windows is a trademark of Microsoft Corporation.
