#!/bin/bash
# 行為檢查（不會啟動 app、不會動到滑鼠）。用法：scripts/check.sh [體型 …]，預設 std max min
# 標準體型的 cover 固定有 1 項沒過（垂直往上移動後忙碌，load 90°），是已知的一瞬間遮擋。
set -e
cd "$(dirname "$0")/.."
out=.build/check; mkdir -p "$out"
S=Sources/CatCursor
swiftc -O $S/{Animations,Brain,Coat,Contracts,Pose,Renderer,Rig,Shader,Physique,Sim,Preview,Marker,Effects}.swift scripts/check/main.swift -o "$out/check"
shapes=("$@"); [ $# -eq 0 ] && shapes=(std max min)
run() { nice -n 10 "$out/check" "$1" "$2" --cats cats > "$out/$1-$2.txt" 2>&1 || true; }
for s in "${shapes[@]}"; do
    # cover 點擊點有沒有被貓擋住、touch 手碰不碰得到、edge 有沒有超出畫布、slip 滑步、drag 毛線球、wild 極端輸入
    for k in cover touch edge slip drag wild; do run "$k" "$s" & done; wait
    for k in cover touch edge slip drag wild; do echo "[${s}] ${k}：$(tail -1 "$out/$k-$s.txt")"; grep NG "$out/$k-$s.txt" || true; done
done
