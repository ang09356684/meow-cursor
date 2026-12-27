#!/bin/bash
# 量耗用。用法：scripts/check/perf.sh live [前幾項]｜launch｜shots <檔> [大小] [collar]｜diff <甲> <乙>｜same [desk｜border｜state]
# live 會在桌面上多跑一隻自己走動的貓，約 45 秒，不會動到真的滑鼠；螢幕要亮著、沒鎖定，也不要同時跑別的重的工作。
# same 檢查省電的做法沒有改變看到的東西，加 desk 才會在桌面上跑（約 45 秒）；加 border 測兩個螢幕的交界（約 30 秒，要接兩個螢幕）；
# 加 state 測看影片、遠端控制、截圖時該收起或還原的有沒有做到（約 8 秒，畫面上看不到東西，要先打開 Meow Cursor）。
# 改畫法之前先 shots a，改完再 shots b，用 diff 看畫面有沒有變。
set -e
cd "$(dirname "$0")/../.."
out=.build/check; mkdir -p "$out"
src=(); for f in Sources/CatCursor/*.swift; do [ "$(basename "$f")" = main.swift ] || src+=("$f"); done
swiftc -O -j 6 "${src[@]}" scripts/check/perf/*.swift -o "$out/perf"
exec "$out/perf" "$@"
