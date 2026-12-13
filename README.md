# BIRD GAME — BETA GRAPHICS (Version 0.1 Beta)

A third-person 3D bird survival game for Windows, written in C# on a small custom engine
(**BIRD ENGINE**: OpenGL 3.3 via Silk.NET/GLFW, no Unity/Unreal). It ships with a separate
**BIRD GAME LAUNCHER** (WinForms).

> **Status: beta / prototype.** This is a playable 0.1 beta, not a finished game.
> See "Known limitations" below and `WINDOWS_7_COMPATIBILITY.md` for what has and has not been tested.

## Download

Every push builds Windows packages on GitHub Actions:
**Actions → "Build BIRD GAME (Windows)" → latest run → Artifacts**

- `BirdGame-0.1-beta-win-x64` — 64-bit Windows 7 SP1 / 8 / 8.1 / 10 / 11
- `BirdGame-0.1-beta-win-x86` — 32-bit Windows

Unzip anywhere and start **`BIRD GAME LAUNCHER.exe`**. The first start runs a short setup
(language, graphics, audio, system check). Everything runs offline; there is no account.

Requirements: .NET Framework 4.8 (included in Windows 10 1903+ and 11; a free download for
Windows 7 SP1 / 8.1), a GPU with **OpenGL 3.3** drivers.

## What is in the game

- **Six free birds**, each with a passive and a Q ability: Parrot (Mimicry / Echo Call),
  Hummingbird (Lightweight Wings / Quick Dash), Eagle (Sharp Sight / Sky Dive),
  Raven (Cunning / Shadow Flight), Ostrich (Powerful Legs / Power Sprint, cannot fly),
  Pigeon (Urban Habit / Air Brake).
- **Forest Valley** map: forest in the west, winter in the centre (frozen lake, snow),
  plains in the east.
- **Survival**: HP, Hunger, Thirst, Stamina, Temperature. Items: berries, water, seeds,
  acorns, ice crystals, feathers. No sleeping system.
- **NPC birds**: Blue Jay, Woodpecker, Owl (nocturnal), Robin, Wild Goose, Magpie — they fly,
  walk, perch, forage, rest, use nests and react to the player and to sounds/voice.
- **Local chat (T)** and **local voice (V)**: microphone loudness is measured locally so
  NPC birds react; nothing is sent anywhere.
- **Shop** with 💎 Diamonds (local, cosmetic only, no real-money purchases).
- Day/night cycle, region particles (falling leaves, snowfall, pollen, fireflies at night), region ambience, music and sound effects. No dynamic weather system yet.
- Save/load of local progress, graphics presets Low/Medium/High/Ultra.
- Multiplayer is **not** available: the button shows "MULTIPLAYER SERVERS ARE NOT OPEN YET."

Details: [`docs/GAMEPLAY.md`](docs/GAMEPLAY.md) · Controls: [`CONTROLS.md`](CONTROLS.md)

## Documentation

| File | Content |
|---|---|
| [`BUILD.md`](BUILD.md) | Building, testing, packaging, running headless |
| [`CONTROLS.md`](CONTROLS.md) | Keyboard/mouse controls and rebinding |
| [`ARCHITECTURE.md`](ARCHITECTURE.md) | Engine, game and launcher structure |
| [`WINDOWS_7_COMPATIBILITY.md`](WINDOWS_7_COMPATIBILITY.md) | Windows 7 target, test status, checklist |
| [`ASSET_CREDITS.md`](ASSET_CREDITS.md) | Origin and license of every asset and library |
| [`docs/GAMEPLAY.md`](docs/GAMEPLAY.md) | Birds, abilities, survival numbers, NPCs, shop |
| [`docs/GRAPHICS.md`](docs/GRAPHICS.md) | Renderer, presets, shaders |
| [`docs/MUSIC.md`](docs/MUSIC.md) | Music and sound design |
| [`docs/TEAM.md`](docs/TEAM.md) | How the work was split between the five agents |

## Quick build

```bash
dotnet build BirdGame.sln -c Release
```

```bash
dotnet test tests/BirdGame.Tests -c Release
```

See `BUILD.md` for the Windows package and Linux development runs.

## Screenshots

Taken from the running game (Linux developer build, Mesa software OpenGL, 1280×720, Medium preset).
All screenshots: [`screenshots/final/`](screenshots/final).

| | |
|---|---|
| ![Main menu](screenshots/final/01_main_menu.jpg) | ![Bird selection](screenshots/final/04_bird_select.jpg) |
| ![Forest](screenshots/final/05_gameplay_forest.jpg) | ![Winter](screenshots/final/06_gameplay_winter_eagle.jpg) |
| ![Plains](screenshots/final/07_gameplay_plains_ostrich.jpg) | ![Shop](screenshots/final/11_shop.jpg) |

## Known limitations (0.1 Beta)

- **Windows 7 / 8 / 10 / 11 on real hardware is not tested yet.** CI builds and smoke-tests on Windows Server 2022 with a
  software OpenGL driver only. See `WINDOWS_7_COMPATIBILITY.md`.
- **Audio output and microphone** (NAudio WinMM) have not been tested on real Windows hardware.
- **Music** is original but fully synthesised by code; it is demo quality and has not been mixed by ear (`docs/MUSIC.md`).
- **Performance on real GPUs is unmeasured**; all frame times so far come from a CPU software renderer.
- Visual rough edges: snowy pines look layered up close, folded wings are messy at close range, birds can fly through foliage
  (collision is trunks/rocks only), no dropdown widget in settings.
- Multiplayer and transmitted voice chat do not exist (by design for this beta).
