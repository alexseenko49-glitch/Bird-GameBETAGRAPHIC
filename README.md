# BIRD GAME — BETA FULL (Version 0.2 Beta)

A third-person 3D bird survival game for Windows, written in C# on a small custom engine
(**BIRD ENGINE**: OpenGL 3.3 via Silk.NET/GLFW, no Unity/Unreal). It ships with a separate
**BIRD GAME LAUNCHER** (WinForms).

BETA FULL (0.2) is built on BIRD GAME BETA GRAPHICS (0.1). It adds three maps, combat, LAN multiplayer,
four new playable birds, the Super and Extreme graphics presets and a minimap.

> **Status: beta.** This is a playable 0.2 beta, not a finished game.
> See "Known limitations" below and `WINDOWS_7_COMPATIBILITY.md` for what has and has not been tested.

## Download

Every push builds Windows packages on GitHub Actions:
**Actions → "Build BIRD GAME (Windows)" → latest run → Artifacts**

- `BirdGame-0.2-beta-full-win-x64` — 64-bit Windows 7 SP1 / 8 / 8.1 / 10 / 11
- `BirdGame-0.2-beta-full-win-x86` — 32-bit Windows

Unzip the whole folder anywhere and start **`BIRD GAME LAUNCHER.exe`**. The first start runs a short setup
(language, graphics, audio, system check). There is no account, and Local Mode works offline.

Requirements: .NET Framework 4.8 (included in Windows 10 1903+ and 11; a free download for
Windows 7 SP1 / 8.1), a GPU with **OpenGL 3.3** drivers.

## What is in the game

- **Ten maps** with a map selection screen:
  - **Forest Valley**, the 0.1 map, unchanged: forest in the west, winter in the centre, plains in the east.
  - **Snowy Fall**: about 90 % snow-laden forest and 10 % windswept snowy plain, with frozen lakes and streams.
  - **Endless Forest**: deep forest with ancient giant trees, mossy groves, ferns, streams and hidden meadows.
  - **Amber Canyon**: red rock walls, natural arches and cacti. Hot days, cold nights, little water.
  - **Gull Coast**: cliffs, a lighthouse and sea stacks full of seabirds. The sea is salty: drink from lakes and streams.
  - **Ashen Peak**: a volcano with a crater lake and flows of lava above a green forest. Lava burns every bird except the phoenix.
  - **Lavender Hills**: fields in flower, dry stone walls, cypress lanes and a windmill.
  - **Coral Crown**: a tropical atoll with palms, a lagoon and waterfalls.
  - **Ruby Autumn**: red and golden woods around a misty lake.
  - **Sunfire Savanna**: high grass, acacias and rocky hills.
- **Ten playable birds, all free.** Each has a passive and a Q ability:
  - From 0.1: Parrot, Hummingbird, Eagle, Raven, Ostrich, Pigeon.
  - New in 0.2: **Peregrine Falcon** (Stoop Strike), **Snowy Owl** (Silent Swoop), **Penguin** (Belly Slide; swims, cannot fly)
    and **Toucan** (Beak Bash).
- **Bird Attack System**:
  - **LMB** attacks. On the ground it is a peck combo with a finisher; in the air it is a talon strike, or a dive strike when diving.
  - **Holding LMB** charges a heavy attack. **RMB** dodges (a hop on the ground, a barrel roll in the air).
  - Hits can be critical and cause knockback and stun.
  - Some NPC birds (hawk, crow, magpie and others) attack you on their own; others defend themselves or flee.
- **NPC birds**: the 0.1 species plus hawk, crow and snow bunting. NPC density is about 1.45× that of 0.1.
- **Multiplayer (LAN / direct IP)**:
  - The game looks for servers on your network by itself. If none are found, it offers to create your own.
  - Your own server runs inside your game on your PC; the players who join do no server work.
  - The server closes when its creator leaves or turns the PC off.
  - Every server gets a random **server ID** such as `K7QF-M2XA`. It is shown in the server list, the player list and the
    chat; friends can type the ID into Direct connect instead of an IP address.
  - Text chat, a player list (P) and an optional PvP setting are included. Details: [`docs/MULTIPLAYER.md`](docs/MULTIPLAYER.md).
- **Minimap** in the top-right or top-left corner (or off), with zoom and rotation options; **M** opens the big map.
- **Graphics presets** Low / Medium / High / Ultra and the new **Super** preset: 4 shadow cascades, SSAO, light shafts,
  reflective water and richer clouds. Higher-detail bird models are used on High and above; on Super and Ultra the birds
  also get detailed faces (shaped beaks with nostrils, eyes with lids and brows).
- **Extreme** preset for powerful PCs, above Super: 4096 px PCSS soft shadows, full-resolution SSAO, 64-step light shafts,
  per-map colour grading, aerial haze, longer water reflections, 2400 m view, 2.2× grass and fern density, 9000 particles
  and a 2× resolution texture set (41 extra textures, 4096 px feathers). In our software-renderer measurements it costs
  about 2× Super. See [`docs/GRAPHICS.md`](docs/GRAPHICS.md).
- **Survival**: HP, Hunger, Thirst, Stamina and Temperature.
- **Shop** with 💎 Diamonds and a redesigned layout. Diamonds are local and cosmetic only; there are no real-money purchases.
- Day/night cycle, region particles, ambience, map and combat music.

Details: [`docs/GAMEPLAY.md`](docs/GAMEPLAY.md) · Controls: [`CONTROLS.md`](CONTROLS.md)

## Documentation

| File | Content |
|---|---|
| [`BUILD.md`](BUILD.md) | Building, testing, packaging, running headless |
| [`CONTROLS.md`](CONTROLS.md) | Keyboard/mouse controls and rebinding |
| [`ARCHITECTURE.md`](ARCHITECTURE.md) | Engine, game, maps, multiplayer and launcher structure |
| [`WINDOWS_7_COMPATIBILITY.md`](WINDOWS_7_COMPATIBILITY.md) | Windows 7 target, test status, checklist |
| [`ASSET_CREDITS.md`](ASSET_CREDITS.md) | Origin and license of every asset and library |
| [`docs/GAMEPLAY.md`](docs/GAMEPLAY.md) | Birds, abilities, combat, survival numbers, NPCs, shop |
| [`docs/MULTIPLAYER.md`](docs/MULTIPLAYER.md) | How hosting, joining and discovery work; ports; limitations |
| [`docs/GRAPHICS.md`](docs/GRAPHICS.md) | Renderer, presets (incl. Super), shaders |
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

These are taken from the running game: a Linux developer build with Mesa software OpenGL, mostly the High preset.
All 0.2 screenshots are in [`screenshots/final_0.2/`](screenshots/final_0.2), and the multiplayer test screenshots are in
[`screenshots/multiplayer/`](screenshots/multiplayer). The 0.1 set is in [`screenshots/final/`](screenshots/final).

| | |
|---|---|
| ![Main menu](screenshots/final_0.2/01_main_menu.jpg) | ![Map selection](screenshots/final_0.2/02_map_select.jpg) |
| ![Snowy Fall](screenshots/final_0.2/04_snowy_fall_snowy_owl.jpg) | ![Endless Forest](screenshots/final_0.2/05_endless_forest_toucan.jpg) |
| ![Combat](screenshots/final_0.2/07_combat_npc_attack.jpg) | ![Big map](screenshots/final_0.2/08_big_map.jpg) |
| ![Server browser](screenshots/final_0.2/12_server_browser_lan.jpg) | ![Shop](screenshots/final_0.2/09_shop.jpg) |

## Multiplayer test (what was actually checked)

Two real game processes were run on one Linux machine (software OpenGL), with these results:

- The host started a server and the client joined. Both saw each other at the correct positions; positions were logged with `--set netlog=1`.
- Chat went both ways, and the player list showed 2 players without duplicates.
- PvP hits landed in both directions with damage and knockback.
- When the host quit normally, the client showed "The host left the game — the server was closed".
- When the host process was killed abruptly, the client showed "The connection was lost".
- The Server Browser found the host by LAN discovery. Joining was done with **real mouse clicks**: server row, JOIN, pick a bird, START.
- After the host disappeared, the browser showed "No servers found" with **Create your own server**. Creating a server by clicks worked too.

On **Windows** (GitHub Actions, Windows Server 2022, software OpenGL) the CI starts a real host and a real client `BirdGame.exe`.
The client joined, both saw each other, chat and a PvP hit arrived, and the client showed "the host left" when the host quit
(screenshots `win_mp_*.png` and `smoke_log.txt` in the CI artifact). Two separate PCs on a real network and Windows Firewall
prompts have **not** been tested yet.

## Known limitations (0.2 Beta)

- **Windows 7 / 8 / 10 / 11 on real hardware is not tested yet.** CI builds and smoke-tests on Windows Server 2022 with a
  software OpenGL driver only. See `WINDOWS_7_COMPATIBILITY.md`.
- **Multiplayer**:
  - It works on a local network or by direct IP only. There is no internet server list, NAT traversal or relay; internet play
    needs the host to forward TCP port 47777.
  - There is no encryption or account system, and no host migration.
  - Windows Firewall will ask the host to allow the game.
- **Performance on real GPUs is unmeasured.** All frame times come from a CPU software renderer. Super and Extreme are meant for strong GPUs.
- **Music and sound** are original, fully synthesised by code, and have not been listened to or mixed by ear (`docs/MUSIC.md`).
- **Audio output and microphone** (NAudio WinMM) have not been tested on real Windows hardware.
- **Visual rough edges**:
  - Birds can fly through foliage (collision is trunks and rocks only).
  - Snowy Fall's frozen streams have straight edges.
- Voice is never transmitted; the microphone only makes NPC birds react locally.
