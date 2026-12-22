# Guide

English · [Français](guide.fr.md)

Installing, quitting and changing the language are covered in the [README](../README.md).

- [Top bar](#top-bar)
- [Dock](#dock)
- [Keyboard](#keyboard)
- [Launcher](#launcher)
- [Live island](#live-island)
- [Widgets](#widgets)
- [Settings files](#settings-files)
- [What Design changes in Windows](#what-design-changes-in-windows)

## Top bar

The left side holds the system menu (the logo), then the name of the active app and its menus. Once a menu is open, move to
another title to open that one instead. The system menu gives access to About this PC, Settings, Task Manager, recent documents,
sleep, shutdown and lock. Its Design submenu shows or hides the island and the widgets, and quits the program.

On the right, from left to right:

| Icon | Click | Other |
|---|---|---|
| Chevron | Notification icons | Right-click an icon for its app's menu |
| Network | Available networks | Right-click for airplane mode and network settings |
| Volume | Sound output | Scroll to adjust, middle-click to mute, right-click for the mixer |
| Sliders | Quick settings | |
| Magnifier | [Launcher](#launcher) | Right-click for Windows search |
| Clock | Notifications and calendar | Right-click for notification settings |

Hover over an icon to see its name, its current state and its Windows shortcut.

In any menu, the arrow keys move the selection, → opens a submenu, ← closes it, Home and End jump to the first and last
command, and Enter or Space confirms. Typing a letter goes to the next command that starts with it. A menu taller than the screen
scrolls with the wheel, the arrow keys, or by resting the pointer on the arrow at either end.

## Dock

The dock has two sections separated by a divider. The Recycle Bin and your left-hand pins come first; the main pins are on the
right, followed by open apps that are not pinned. A dot marks apps that have a window, and a short bar the
one in front.

**Mouse**

| Gesture | Effect |
|---|---|
| Click | Show the app's windows, minimize them if the app is already in front, or launch it |
| Middle-click | New window |
| Right-click | List of windows, new window, pin or unpin, show in File Explorer, close |
| Hover | App name, then live previews. Click a preview to go to that window, or its cross to close it |

**Dragging**

- Drag an icon to move it. Dragging an open app among the pins pins it; dragging a pin off the dock or onto the Recycle Bin
  removes it.
- Drag an app, file or folder from File Explorer, the desktop or the Start menu to pin it.
- Drop documents on an app to open them with it. Hold them over an open app to bring its window forward. Microsoft Store apps
  light up only when they can open that type of file.
- Drop files on the Recycle Bin to delete them. They can be restored as usual.

**Progress and badges.** Apps that show progress or a badge on the Windows taskbar show it on their dock icon as well. The
progress bar turns yellow when paused and red on error. An app that wants your attention bounces three times.

**Size and visibility.** Drag an end of the dock, or drag the divider up and down, to resize it. Right-click the background to
turn magnification and auto-hide on or off. With auto-hide, maximized windows use the full height, and the dock comes back when
the pointer touches the bottom of the screen.

**Back to defaults.** Double-click the background, an end or the divider to return to the original size; double-click again to get
yours back. Double-clicking a slider in a menu resets it too. Default settings, in the dock's right-click menu and in the system
menu under Design, resets everything in that menu, then offers to restore your settings. Pins and notes are never touched.

On first launch, the pins are copied from the Windows taskbar.

## Keyboard

Win+T goes to the dock and Win+B to the bar.

| Key | Effect |
|---|---|
| ← and →, Home, End | Move from one item to the next, or to either end |
| A letter | Next item whose name starts with it |
| Enter or Space | Same as a click |
| ↓ in the bar | Open the menu |
| ↑ in the dock, or the Menu key | Right-click menu |
| Tab | Switch between the bar and the dock |
| Esc | Return to the app you were in |

## Launcher

Alt+Space or the magnifier in the bar opens it. It lists all your apps from A to Z and leaves out the web links and readme files
that installers put in the Start menu.

Start typing to search:

- apps; between two that match equally well, the one you launch most comes first
- open windows, by title or app name; Enter brings the window forward
- commands: lock, restart or shut down, mute, show the desktop, take a screenshot, empty the Recycle Bin, show or hide the island
  and the widgets
- Windows Settings pages, by name or related word: "brightness" leads to Display
- files in your home folder that Windows has indexed

Accents, case and hyphens do not matter: "wifi" finds "Wi-Fi". The last result continues the search in File Explorer.

Sums and conversions work too: `1250 * 1.2`, `15% of 240`, `12 km to mi`. Enter copies the result without thousands separators,
ready to paste into a spreadsheet.

While Design runs, Alt+Space no longer opens the menu of the active window. To get it back, untick Design > Open the launcher with
Alt+Space in the system menu. Another shortcut can be set in the [settings files](#settings-files). If another app already uses
the shortcut, Windows gives it to that app and the box stays unticked.

Enter opens the selected result, and the arrow keys, Home and End change the selection. Esc clears the search, then leaves the
folder, then closes the launcher.

## Live island

The island sits in the middle of the bar. It is empty when nothing is happening and disappears in full screen.

**What it shows**

- Music or video that is playing, with artwork
- Notifications, with the app's icon and title
- App progress, finished downloads, app installations and updates
- Screenshots and copied text, except content that a password manager marks as protected
- Volume, sound output, keyboard layout, display and dark mode changes
- Devices connecting and disconnecting, with their battery level when they report it
- Power: running on battery or UPS, charging, low battery
- Network lost or back, Wi-Fi and Bluetooth on or off
- Warnings: a restart that Windows Update needs, antivirus or firewall turned off

A green dot means the camera is in use, and an orange dot the microphone. Open the island to see which app is listening; click
that line to mute or unmute the microphone.

**Playback.** Click the island to open the player. Click the track to seek, if the app allows it. If several apps are playing,
use the chips under the island to switch between them. On the keyboard, Space plays and pauses, ← and → change track.

**Recent activity.** When nothing is playing, the island opens on current and recent activity. Click a line to go back to what it
announced, scroll for more, or middle-click to forget it. The list holds twenty items, stays in memory only and never includes
copied text.

**Notifications.** While the island shows notifications, Design turns off the Windows banners so you do not see them twice. They
still reach the notification center. Apps you have silenced in Windows stay silent, and so does the island in Do not disturb.

To leave notifications to Windows, or to stop announcing copied text, untick them in the system menu, under Design.

To hide the island, right-click it. To bring it back, use the system menu, then Design > Live island.

If animation effects are turned off in Windows, the island and the dock change without animating.

## Widgets

Widgets sit on the desktop, behind your windows, and move out of the way of desktop icons.

**Gallery.** Right-click a widget and choose Add widgets…, or use the system menu, then Design > Edit widgets…. The gallery shows
every widget at its real size with your own data. Drag one to the desktop, or click it to add it. Point at a widget and click −
to remove it. Type to search by name or family.

With the keyboard, the arrow keys, Home and End change the selection, Enter adds the widget and Del removes it. Removing a widget
keeps its data.

**On the desktop.** Drag a widget to move it; Esc cancels. Click it to open the matching Windows tool. Right-click it to change its
size, remove it or go back to the original layout. The same command then brings your own layout back.

| Family | Widgets |
|---|---|
| Day | Calendar, Weather, Sun and Moon, Schedule, Reminders, Notes, Clock, Year progress, Countdowns |
| Media and notifications | Now playing, Photo of the day, Today's notifications, Screen time |
| Tools | Shortcuts, Wallpaper palette, Calculator, Desktops, Files, Email, Recycle Bin |
| Machine | System, Activity, Network, Busiest apps, Devices |

A few details:

- **Calculator** does arithmetic and conversions: `12 km to mi`, `15% of 240`, `4 GB to MB`, `30 °C to °F`. The comma separates
  thousands and the point marks decimals.
- **Calendar** shows French public holidays when Windows is set to France, or when `calendrier.pays=FR` is in the settings. To add
  your own, write one per line in `donnees\feries.txt`, then restart Design: `06-24 Village fair` for a fixed date,
  `paques-2 Good Friday` for a date counted from Easter.
- **Weather** announces the next change: when the rain should start, or when it should stop.
- **Devices** flags a battery under 20 %. If a device is asleep, its last reading is dimmed and shows the time it was taken.
- **Desktops** shows each virtual desktop; click one to go there.
- **Reminders** adds a line from the card itself: click "New reminder" and type.
- **Schedule** and **Email** need classic Outlook to be open.
- **Network** shows rates in bits per second, as internet providers do.

Widgets update only while the desktop is visible.

## Settings files

They are in the `donnees` folder, next to `Design.exe`. Quit Design before you edit them.

`reglages.txt` holds one `name=value` per line:

| Setting | Values |
|---|---|
| `langue` | `fr` or `en` |
| `dock.agrandissement` | Size of the icon under the pointer, 100 to 300% |
| `ile.affichee` | `1` shows the island, `0` hides it |
| `ile.copie` | `1` announces copied text |
| `ile.notifications` | `1` shows notifications in the island |
| `ile.redemarrage` | `1` shows in the island that Windows Update is waiting for a restart |
| `lanceur.raccourci` | Launcher shortcut, such as `Alt+Space` or `Ctrl+Shift+Space`; empty for none |
| `widgets.affiches` | `1` shows the widgets |
| `calendrier.pays` | `FR` for French public holidays |

`dock.txt` lists the pins, one app identifier or path per line. `habitudes.txt` remembers which apps you open from the launcher;
delete it to start afresh.

The clock and the first day of the week follow the regional settings of Windows.

## What Design changes in Windows

- **The taskbar** is set to auto-hide and hidden. The original setting is saved in `donnees\barre_windows.txt` first and restored
  when you quit. After a crash, `Design.exe /restaurer` does the same.
- **Screen space** is reserved at the top for the bar (30 pixels) and at the bottom for the dock, so maximized windows fit between
  them. With auto-hide, the dock reserves nothing.
- **Notification icons** are sent by apps to the taskbar window. Design opens a hidden window that receives them and passes every
  message on to File Explorer, which stays up to date.
- **Notification banners** are turned off app by app while the island replaces them. Their state is saved first; if it cannot be
  saved, they are left alone.

If File Explorer restarts, Design hides the new taskbar and asks apps to send their icons again.
