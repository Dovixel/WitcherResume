# Witcher Resume

Console-style **suspend and resume** for PC games. Made for The Witcher 3, works with almost any offline game.

- **Download:** [Latest release](https://github.com/Dovixel/WitcherResume/releases/latest)
- **Author:** Dovixel

![Witcher Resume](images/en/01-Witcher-Resume.png)

## What is in this repository

| Folder | What it is |
| --- | --- |
| `app/` | **Witcher Resume App**: a Windows tray app (C#, .NET Framework 4.x, one `.exe`, no installer). It freezes the game in RAM, mutes it and hides its taskbar button. When you resume it, the game comes back at the exact second you left it, with no loading screen. |
| `src/` | **Witcher Resume mod** (optional, alpha): a script mod for The Witcher 3 Remastered (patch 5.x). It saves a resume point when you pause, exit or every few minutes, and loads your latest save at launch. |
| `art/` | Procedural art: the ink raven icon and the background are drawn by code (Python + Pillow + NumPy). |
| `qa/` | Offline checks for the script mod. |
| `images/` | Presentation images (English and Spanish). |

## How the app works

- **Ctrl+Alt+F7**: suspend or resume the game in front of you.
- **Ctrl+Alt+F8**: switch between suspended games.
- **Ctrl+Alt+F9**, or click the raven in the tray: open the panel.

If the program has several windows, **all of them are suspended together**, even when they belong to different processes. They leave the screen and the taskbar, show up as a single item in the panel, and come back exactly as they were.

Suspending calls `NtSuspendProcess` on every process of the program. The app also mutes its audio sessions (Windows Core Audio) and removes its taskbar buttons (`ITaskbarList`). Resuming waits about 1.5 s, and until you release every key (`GetAsyncKeyState`), so the keys you pressed do not leak into the game. The app makes **no network connections**, and it never reads or stores what you type.

Do not use it with online games or games with anti-cheat.

Full guide (Spanish): [`app/COMO-FUNCIONA.txt`](app/COMO-FUNCIONA.txt).

## Building

Requirements: Windows 10/11 and Python 3. The C# compiler that ships with Windows (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) is used, so no Visual Studio is needed. Pillow and NumPy are only needed to regenerate the art (`pip install pillow numpy`).

```
python app/src/build.py   # art, icon, WitcherResume.exe, self-test, app zip
python src/build.py       # script mod zip for W3MM
```

Optional: set `W3_GAME_DIR` to your The Witcher 3 folder to render the QA preview and run `qa/validate.py`.

## Permissions

**All rights reserved.** See [LICENSE.txt](LICENSE.txt). You can read the code and build it for personal use. Re-uploading, modifying, forking releases or reusing the code or art needs my written permission. Ask me first by opening an issue here. This repository is the only official copy.

The Witcher is a trademark of CD PROJEKT S.A. This project is not affiliated with CD PROJEKT RED or Microsoft.

---

### Español

Suspende y reanuda juegos de PC al estilo consola. La app (`app/`) congela el juego en la RAM, con todas sus ventanas, y lo devuelve al segundo exacto. El mod opcional (`src/`) deja puntos de reanudación en The Witcher 3 Remastered. Descarga: [última versión](https://github.com/Dovixel/WitcherResume/releases/latest). Todos los derechos reservados: pide permiso antes de modificarlo o volver a subirlo. Guía completa: [`app/COMO-FUNCIONA.txt`](app/COMO-FUNCIONA.txt).
