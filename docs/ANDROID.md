# Android version

Same game and same sources as the PC version (`src/BirdGame.Android` compiles them directly), Android 7.0 or newer, 64-bit ARM, OpenGL ES 3.0.

## Install
Copy the `.apk` to the phone, open it, allow installing from this source. The first start unpacks about 160 MB (once per version).
Builds from different computers are signed with different debug keys: if Android refuses an update, uninstall the old version first
(this deletes the progress on the phone).

## Build
```
dotnet workload install android          # .NET 8 SDK, JDK 17, Android SDK with platform 34 and build-tools 34
pip install pillow numpy etcpak
python tools/mobile/pack.py              # -> src/BirdGame.Android/Assets/pack.zip
dotnet build src/BirdGame.Android -c Release -p:AndroidSdkDirectory=... -p:JavaSdkDirectory=...
```
The project is deliberately not in `BirdGame.sln`, so the PC build needs none of this. GitHub builds the APK in `.github/workflows/android.yml`.
Never commit a keystore.

## What differs from the PC
| | |
|---|---|
| Presets | Low / Medium / High for phones, chosen by memory at the first start; no Ultra, Super, Extreme |
| Resolution | screen at most 1080 lines; the 3D picture gets less sharp by itself when the phone is too slow or hot, the interface stays sharp |
| Frame rate | 60 or 30 per second |
| Shading | Low and Medium use `mobile.vert` / `mobile.frag` (light per vertex); High uses the shaders of the PC |
| Menus | below 20 pictures per second the 3D background stands still |
| Speed report | Settings, Graphics: copies where the time of a frame goes (also in `data/birdgame.log`, lines "Speed") |
| Vegetation | density x0.75, distance x0.7 |
| Textures | ETC2, half size; files only Super / Extreme use are left out |
| Shaders | compiled programs are kept in `data/shadercache`, so later starts are faster |
| Microphone | "scare birds with your voice" is not available on Android |
| Not touched | world generation, rules, bots and the network protocol: phone and PC share servers |

Leaving the app saves Local Mode and pauses it. If Android threw away the graphics context meanwhile, the game starts again from the menu.

## Try it on a PC
`BIRD_GLES=1 BIRD_MOBILE=1` runs the desktop build with OpenGL ES and the phone interface (mouse = one finger);
`BIRDGAME_ASSETS_DIR` can point to an unpacked `pack.zip`.
Tests on a device: `adb shell am start -n <activity> --es args "--scene game"` passes command line arguments, `--es worldhash 1` writes
`data/world.txt`, to compare with `BirdGame --world-hash` of a PC.
