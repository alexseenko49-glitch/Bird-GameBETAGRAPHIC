#!/bin/bash
# Bird rendering cost: draw calls, triangles and relative frame time of three views x three presets (docs/BIRD_PERF.md).
#   tools/perf/bird_perf.sh [BirdGame.dll]        default: the net8.0 Debug build of this checkout
# PRESETS="medium high extreme" VIEWS="spawn flock match" WIDTH=640 HEIGHT=360 FRAMES=3 JOBS=2 can be overridden.
# "birds" columns = the frame with birds minus the same view without them (all passes, player's bird included).
set -u
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
DLL=$(realpath "${1:-$ROOT/src/BirdGame/bin/Debug/net8.0/linux-x64/BirdGame.dll}")
export PATH=/opt/dotnet:$PATH XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/tmp}
export WIDTH=${WIDTH:-640} HEIGHT=${HEIGHT:-360} FRAMES=${FRAMES:-3} DLL
export WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT

preset() { # Preset ShadowQuality TextureQuality ViewDistance AntiAliasing EffectsQuality - as in GraphicsSettings.ApplyPreset
  case $1 in
    low) echo 0 0 0 250 0 0;; medium) echo 1 1 1 400 1 1;; high) echo 2 2 2 600 1 2;; ultra) echo 3 3 2 900 4 2;;
    super) echo 4 4 2 1400 4 3;; extreme) echo 5 5 3 2400 8 4;; *) echo "unknown preset $1" >&2; return 1;;
  esac
}
one() {
  local p=$1 v=$2 d="$WORK/$1-$2" view s t vd aa fx id
  mkdir -p "$d"
  read -r id s t vd aa fx <<< "$(preset "$p")"
  echo "{\"SchemaVersion\":1,\"Language\":\"en\",\"FirstRunCompleted\":true,\"Graphics\":{\"Preset\":$id,\"ResolutionWidth\":$WIDTH,\"ResolutionHeight\":$HEIGHT,\"Fullscreen\":false,\"VSync\":false,\"ShadowQuality\":$s,\"TextureQuality\":$t,\"ViewDistance\":$vd,\"AntiAliasing\":$aa,\"EffectsQuality\":$fx,\"FieldOfView\":70}}" > "$d/settings.json"
  local frames=$FRAMES; [ "$p" = extreme ] && frames=1 # seconds per frame in software; the counts are exact anyway
  # perfat: after the 3 s of blinking (no shadow) at spawn, and once the match birds have met
  case $v in
    spawn) view="--set perfat=4";; flock) view="--set npcdemo=flock --set perfat=4";; match) view="--set mode=ranked5v5 --set matchseed=1 --set perfat=6";;
  esac
  timeout 300 xvfb-run -a -s "-screen 0 ${WIDTH}x${HEIGHT}x24" dotnet "$DLL" --data-dir "$d" --width "$WIDTH" --height "$HEIGHT" \
    --fixed-dt 0.033 --scene game --bird eagle --set map=forest_valley --set perf=1 --set perfframes="$frames" $view > "$d/out" 2>&1
  local line; line=$(grep -h -o 'PERF game.*' "$d/out" "$d"/*.log 2>/dev/null | head -1)
  if [ -z "$line" ]; then echo "$p $v FAILED: $(tail -1 "$d/out")" > "$WORK/r-$p-$v"; return; fi
  eval "$(echo "$line" | grep -o '[a-z_]*=[0-9.]*')"
  printf '%-8s %-6s %6d %7d %9d | %6d %7d %9d | %5d %4d %8.0f %8.0f\n' "$p" "$v" "$draws" "$shadow" "$tris" \
    $((draws-nobirds_draws)) $((shadow-nobirds_shadow)) $((tris-nobirds_tris)) "$npc_drawn" "$npc_far" "$ms" "$nobirds_ms" > "$WORK/r-$p-$v"
}
export -f one preset
P=${PRESETS:-medium high extreme}; V=${VIEWS:-spawn flock match}
for p in $P; do for v in $V; do echo "$p $v"; done; done | xargs -P "${JOBS:-2}" -L 1 bash -c 'one "$0" "$1"'
echo "                           whole frame         |      birds only (+)       |"
printf '%-8s %-6s %6s %7s %9s | %6s %7s %9s | %5s %4s %8s %8s\n' preset view draws shadow tris draws shadow tris npcs far ms ms-bare
for p in $P; do for v in $V; do cat "$WORK/r-$p-$v"; done; done
