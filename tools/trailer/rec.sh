#!/bin/bash
# rec.sh SHOT SECONDS OUT.mp4 [WIDTH HEIGHT FPS DATADIR] [-- game args]: records one trailer shot (or, with extra args, any scene) without a window
shot=$1 dur=$2 out=$3 w=${4:-1920} h=${5:-1080} fps=${6:-30} data=$7; shift 7; [ "$1" = -- ] && shift
here=$(cd "$(dirname "$0")/../.." && pwd); tmp=$(mktemp -d); mkfifo $tmp/v; cp -r "$data" $tmp/data
ffmpeg -v error -y -f rawvideo -pix_fmt rgba -s ${w}x$h -r $fps -i $tmp/v -vf vflip -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p "$out" & enc=$!
args=("$@"); [ ${#args[@]} = 0 ] && args=(--scene trailer --set script=$here/tools/trailer/shots.txt --set shot=$shot --set recfrom=0.3 --set recto=$(python3 -c "print(0.3+$dur)"))
XDG_RUNTIME_DIR=$tmp xvfb-run -a -s "-screen 0 ${w}x${h}x24" dotnet $here/src/BirdGame/bin/Debug/net8.0/linux-x64/BirdGame.dll --data-dir $tmp/data --width $w --height $h --fixed-dt $(python3 -c "print(1/$fps)") --set record=$tmp/v "${args[@]}" > $tmp/log 2>&1 &
game=$!; wait $game; [ -s "$out" ] || { grep -E "ERROR|xception" $tmp/log | head -5; kill $enc 2>/dev/null; }
wait $enc 2>/dev/null; rm -rf $tmp
