#!/usr/bin/env python3
"""
BIRD GAME packaging script (used by GitHub Actions and for local packaging).

Assembles   build/dist/BirdGame-<version>-win-<arch>/   from already-compiled outputs:
  --game     folder with the compiled net48 game (BirdGame.exe + dlls) for that architecture
  --launcher folder with the compiled launcher (BIRD GAME LAUNCHER.exe)
then copies assets/ and documentation, makes sure the right native glfw3.dll is present,
writes files.manifest (sha256  size  path) for the launcher's Verify/Repair and zips everything.
"""
import argparse, hashlib, os, shutil, sys, zipfile, glob

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VERSION = "0.2-beta-full"
DOCS = ["README.md", "BUILD.md", "WINDOWS_7_COMPATIBILITY.md", "CONTROLS.md", "ARCHITECTURE.md", "ASSET_CREDITS.md"]
EXCLUDE_EXT = {".pdb", ".so", ".dylib", ".xml"}


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def copy_tree(src, dst):
    for base, dirs, files in os.walk(src):
        rel = os.path.relpath(base, src)
        if any(part in ("runtimes", "ref") for part in rel.split(os.sep)):
            continue
        for fn in files:
            if os.path.splitext(fn)[1].lower() in EXCLUDE_EXT:
                continue
            target_dir = os.path.join(dst, rel) if rel != "." else dst
            os.makedirs(target_dir, exist_ok=True)
            shutil.copy2(os.path.join(base, fn), os.path.join(target_dir, fn))


def find_glfw(arch):
    home = os.environ.get("NUGET_PACKAGES") or os.path.join(os.path.expanduser("~"), ".nuget", "packages")
    hits = sorted(glob.glob(os.path.join(home, "ultz.native.glfw", "*", "runtimes", "win-" + arch, "native", "glfw3.dll")))
    return hits[-1] if hits else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", choices=["x64", "x86"], required=True)
    ap.add_argument("--game", required=True)
    ap.add_argument("--launcher", required=True)
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "dist"))
    ap.add_argument("--no-zip", action="store_true")
    a = ap.parse_args()

    name = "BirdGame-%s-win-%s" % (VERSION, a.arch)
    stage = os.path.join(a.out, name)
    if os.path.exists(stage):
        shutil.rmtree(stage)
    os.makedirs(stage)

    copy_tree(a.launcher, stage)
    copy_tree(a.game, stage)  # game files win on identical names (same shared assemblies)

    glfw = os.path.join(stage, "glfw3.dll")
    src = find_glfw(a.arch)
    if src:
        shutil.copy2(src, glfw)  # guarantee the native library matches the architecture
    if not os.path.exists(glfw):
        sys.exit("ERROR: glfw3.dll for %s not found" % a.arch)

    for required in ["BirdGame.exe", "BIRD GAME LAUNCHER.exe", "Silk.NET.OpenGL.dll", "NAudio.WinMM.dll", "BirdGame.Common.dll"]:
        if not os.path.exists(os.path.join(stage, required)):
            sys.exit("ERROR: missing %s in package" % required)

    shutil.copytree(os.path.join(ROOT, "assets"), os.path.join(stage, "assets"),
                    ignore=shutil.ignore_patterns("*.blend", "*.psd", "*.xcf", "src_*", "__pycache__"))
    os.makedirs(os.path.join(stage, "docs"), exist_ok=True)
    for d in DOCS:
        p = os.path.join(ROOT, d)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(stage, "docs", d))
    with open(os.path.join(stage, "README_FIRST.txt"), "w", encoding="utf-8") as f:
        f.write("BIRD GAME BETA FULL - Version 0.2 Beta (%s)\r\n\r\n"
                "1. Extract this whole folder anywhere (e.g. Desktop or C:\\Games).\r\n"
                "2. Start \"BIRD GAME LAUNCHER.exe\".\r\n"
                "3. Follow the first-time setup, then press PLAY.\r\n\r\n"
                "Requirements: Windows 7 SP1 / 8 / 8.1 / 10 / 11, .NET Framework 4.8, a GPU driver with OpenGL 3.3.\r\n"
                "Settings, saves and logs: %%APPDATA%%\\BirdGame\r\n"
                "More information: docs\\README.md and docs\\WINDOWS_7_COMPATIBILITY.md\r\n" % a.arch)

    entries = []
    for base, dirs, files in os.walk(stage):
        for fn in files:
            full = os.path.join(base, fn)
            rel = os.path.relpath(full, stage).replace(os.sep, "/")
            if rel == "files.manifest":
                continue
            entries.append((rel, os.path.getsize(full), sha256(full)))
    entries.sort()
    with open(os.path.join(stage, "files.manifest"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# BIRD GAME %s win-%s file manifest: sha256  size  path\n" % (VERSION, a.arch))
        for rel, size, h in entries:
            f.write("%s  %d  %s\n" % (h, size, rel))
    total = sum(e[1] for e in entries)
    print("Staged %s: %d files, %.1f MB" % (stage, len(entries), total / 1e6))

    if not a.no_zip:
        zpath = os.path.join(a.out, name + ".zip")
        with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
            for base, dirs, files in os.walk(stage):
                for fn in files:
                    full = os.path.join(base, fn)
                    z.write(full, os.path.join(name, os.path.relpath(full, stage)))
        print("Wrote %s (%.1f MB)" % (zpath, os.path.getsize(zpath) / 1e6))


if __name__ == "__main__":
    main()
