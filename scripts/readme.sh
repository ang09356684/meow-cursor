#!/bin/bash
# 重做 README 的圖：docs/images/readme/。改了貓、動作或面板之後跑一次。需要 ffmpeg（brew install ffmpeg）。
set -euo pipefail
cd "$(dirname "$0")/.."
command -v ffmpeg >/dev/null || { echo "需要 ffmpeg：brew install ffmpeg" >&2; exit 1; }
out=docs/images/readme; tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
swift build -c release
.build/release/CatCursor --readme "$tmp"
mkdir -p "$out/coats" "$out/panel" "$out/actions"
cp "$tmp"/coats/*.png "$out/coats/"
gif() { ffmpeg -y -loglevel error -framerate "$1" -i "$2/%03d.png" -vf "scale=$4:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=$5:stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" "$3"; }
for f in "$tmp"/panel/*.png; do sips -s format jpeg -s formatOptions 82 -Z 1440 "$f" --out "$out/panel/$(basename "${f%.png}").jpg" >/dev/null & done
for d in "$tmp"/frames/*/; do
  n=$(basename "$d"); if [ "$n" = hero ]; then gif 15 "$d" "$out/hero.gif" 760 96 & else gif 16 "$d" "$out/actions/$n.gif" 220 48 & fi
done
wait
du -sh "$out"
