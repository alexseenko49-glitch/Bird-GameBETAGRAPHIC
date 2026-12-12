# Building BIRD GAME BETA GRAPHICS

## Requirements
- **.NET SDK 8.0** (any OS). It compiles both targets:
  - `net48` — the shipped Windows build (.NET Framework 4.8 → runs on Windows 7 SP1, 8, 8.1, 10, 11)
  - `net8.0` — developer build for Linux/macOS (tests, headless screenshots)
- No Windows SDK or Visual Studio needed: `Microsoft.NETFramework.ReferenceAssemblies` provides the .NET Framework reference assemblies.
- Optional: Python 3 (packaging, texture/audio generators: `numpy`, `Pillow`), `ffmpeg` with libvorbis (audio encoding).

## Build and test
```bash
dotnet restore BirdGame.sln
dotnet build BirdGame.sln -c Release
dotnet test tests/BirdGame.Tests -c Release
```

## Produce the Windows package (what GitHub Actions does)
```bash
dotnet build src/BirdGame/BirdGame.csproj -c Release -f net48 -p:PlatformTarget=x64 -o build/out/game-x64
dotnet build src/BirdGame/BirdGame.csproj -c Release -f net48 -p:PlatformTarget=x86 -o build/out/game-x86
dotnet build src/BirdGame.Launcher/BirdGame.Launcher.csproj -c Release -o build/out/launcher
python build/package.py --arch x64 --game build/out/game-x64 --launcher build/out/launcher
python build/package.py --arch x86 --game build/out/game-x86 --launcher build/out/launcher
```
Result: `build/dist/BirdGame-0.1-beta-win-x64.zip` and `...-win-x86.zip`, each containing
`BIRD GAME LAUNCHER.exe`, `BirdGame.exe`, libraries, `glfw3.dll`, `assets/`, `docs/` and `files.manifest`
(SHA-256 list used by the launcher's Verify/Repair).

## Run on Linux (development)
```bash
dotnet build src/BirdGame -f net8.0
dotnet src/BirdGame/bin/Debug/net8.0/linux-x64/BirdGame.dll
# headless with screenshots (software OpenGL via Mesa):
xvfb-run -a -s "-screen 0 1280x720x24" dotnet src/BirdGame/bin/Debug/net8.0/linux-x64/BirdGame.dll \
  --scene menu --shots "3:menu.png" --quit-after-shots
```
Command-line options are documented in `src/BirdGame/Core/GameArgs.cs` and `docs/GAMEPLAY.md`.

## Regenerating assets
- Textures: `python3 tools/textures/generate_textures.py` (see `tools/textures/README.md`)
- Audio: see `tools/audio/README.md`
- Models and the Forest Valley map are generated procedurally at runtime by C# code (`src/BirdGame/Content`, `src/BirdGame/World`).

## Continuous integration
`.github/workflows/build.yml` runs on every push: restore → build → tests → compile x64/x86 + launcher → package →
Windows smoke test (software OpenGL, screenshots) → upload artifacts (`BirdGame-0.1-beta-win-x64`, `BirdGame-0.1-beta-win-x86`,
`ci-test-results-and-screenshots`). Download them from the run page under **Actions → Build BIRD GAME (Windows) → Artifacts**.
