# Windows 7 compatibility

Windows 7 SP1 is the **first** compatibility target of BIRD GAME (0.1 BETA GRAPHICS and 0.2 BETA FULL). This document lists every
decision taken for it, what has been verified, and — honestly — what has **not** been verified yet.

## Verification status (Version 0.2 Beta)

| Platform | Status |
|---|---|
| Windows 7 SP1 (x86 / x64) | **NOT TESTED YET.** No Windows 7 machine or VM was available to the development team. Compatibility is designed for (see below) but unverified. |
| Windows 8 / 8.1 | **NOT TESTED YET.** |
| Windows 10 | **NOT TESTED on a real PC.** |
| Windows Server 2022 (GitHub Actions `windows-2022`, Windows 10/11 code base) | **Verified in CI:** build (net48 x64/x86 + launcher), the unit tests (80 in 0.2), packaging, and a runtime smoke test with Mesa software OpenGL (GL probe, main menu, bird selection and gameplay start and exit cleanly; launcher screens render). Screenshots are in the run's `ci-test-results-and-screenshots` artifact. No sound card and no real GPU in CI. |
| Linux (Ubuntu 24.04, Mesa llvmpipe, net8.0 developer build) | Game runs; all development screenshots were taken here. |

A successful build on modern Windows does **not** prove Windows 7 runtime compatibility. Before calling the game
Windows 7 compatible, run the checklist at the end of this document on a real Windows 7 SP1 PC or VM.

## 0.2 notes for Windows 7

* **Multiplayer** uses only `System.Net.Sockets` (TCP + UDP broadcast), available in .NET Framework 4.8 on Windows 7 SP1. When a
  player creates a server, Windows Firewall may ask whether BirdGame.exe may accept connections: allow it for **private networks**,
  otherwise other PCs cannot see or join the server. Two game processes talking over loopback were tested on Linux; the Windows CI
  smoke test also starts a host and a client `BirdGame.exe` (see the run's `smoke_log.txt`, line `MULTIPLAYER SMOKE`).
* **Super** graphics (4 shadow cascades at 3072 px, SSAO, light shafts, SSR water) is meant for strong desktop GPUs. On typical
  Windows 7-era hardware use Low or Medium; the launcher's system check still recommends a preset.
* Package size grew to about 110 MB unpacked (new textures and music).

## Design decisions for Windows 7

| Component | Choice | Windows 7 status of the component |
|---|---|---|
| Runtime | **.NET Framework 4.8** (not .NET 5+). Modern .NET (7, 8, 9) does not support Windows 7. | .NET Framework 4.8 officially supports Windows 7 SP1 (x86/x64). Windows 7 ships with 3.5.1, so 4.8 must be installed (offline installer `ndp48-x86-x64-allos-enu.exe` from Microsoft). The launcher's system check reports the installed version. |
| Language level | C# 10 compiled to .NET Framework 4.8 IL | — |
| Windowing / input | **GLFW 3.4** via Silk.NET 2.22 (`glfw3.dll`, x86 + x64 builds) | GLFW 3.4 supports Windows 7 and later (it no longer supports XP/Vista). |
| Graphics API | **OpenGL 3.3 core profile** only, GLSL 330. No compute shaders, SSBOs, DSA or other GL 4.x features. | Supported by Windows 7 drivers for NVIDIA GeForce 8xxx+, AMD Radeon HD 2xxx+, Intel HD 2000/3000+ (Sandy Bridge+). Intel GMA (pre-2011) does **not** support GL 3.3 → the game shows an error dialog with a driver hint instead of crashing. |
| Graphics fallbacks | Low preset: no shadows, no post-processing chain, reduced textures/vegetation. Features fail over to simpler paths instead of crashing (see `docs/GRAPHICS.md`). | — |
| Audio output | **NAudio WinMM** (`WaveOutEvent`) | waveOut API exists on every Windows version incl. 7. WASAPI/XAudio2 were deliberately not used. If no device exists, the game keeps running silently. |
| Microphone | NAudio WinMM `WaveInEvent` | Works on Windows 7. Windows 10/11 privacy settings may block it; the game reports the error in Settings. |
| Launcher | **WinForms on .NET Framework 4.8** | WinForms is part of .NET Framework on all Windows versions. Uses only Win7-era APIs: registry, WMI `Win32_VideoController`, `GlobalMemoryStatusEx`, `EnumDisplaySettings`, `waveInGetDevCaps`. |
| JSON | System.Text.Json 8 (netstandard2.0 build) | Pure managed, works on .NET Framework 4.6.1+. |
| TLS / network | **None.** The game and launcher never use the network. | Avoids Windows 7's outdated TLS stack entirely. |
| App manifest | `supportedOS` GUIDs for Windows 7, 8, 8.1, 10/11; `asInvoker`; DPI aware | — |
| 32-bit Windows 7 | A separate **win-x86** package is built by CI | — |
| File paths | User data in `%APPDATA%\BirdGame` (settings, saves, logs) — no writes into the install folder, so it works from read-only or `Program Files` locations without admin rights. | — |

### Libraries and their Windows 7 notes
- Silk.NET 2.22 (netstandard2.0) — managed bindings, loads `glfw3.dll` from the game folder.
- StbImageSharp / StbImageWriteSharp / StbTrueTypeSharp — pure managed.
- NVorbis 0.10.5 — pure managed Ogg Vorbis decoder.
- NAudio.Core / NAudio.WinMM 2.2.1 — targets .NET Framework 4.7.2+ / netstandard2.0.

## Manual Windows 7 test checklist (to be completed)
1. Clean Windows 7 SP1 VM (x64 and x86) with all updates up to KB4474419 (SHA-2) and **.NET Framework 4.8** installed.
2. Install a GPU driver with OpenGL 3.3 (VMware Workstation: VMware SVGA 3D driver supports GL 3.3; VirtualBox's driver does not reliably — prefer real hardware or VMware).
3. Extract `BirdGame-0.1-beta-win-x64.zip` (or x86) → start `BIRD GAME LAUNCHER.exe`.
4. First-run wizard: language switch EN/RU/UK, system check (OpenGL line must show 3.3+), graphics, audio, file verification "all files intact".
5. PLAY → main menu renders, music plays, buttons work, MULTIPLAYER shows the "not open yet" message.
6. LOCAL MODE → choose each of the six birds → fly/run, Q ability, Tab inventory, T chat, V microphone, Esc → save and quit.
7. Restart the launcher: no wizard, language remembered; Continue loads the save.
8. Verify/Repair: delete `assets\shaders\lit.frag` → Verify reports it → Repair from ZIP restores it.
9. Record FPS on Low/Medium per GPU in this table.

| Date | Windows version | CPU / GPU / RAM | Package | Result | Notes |
|---|---|---|---|---|---|
| — | — | — | — | not yet tested | — |
