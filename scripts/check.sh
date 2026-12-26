#!/bin/bash
# 行為檢查（不會啟動 app、不會動到滑鼠）。用法：scripts/check.sh [體型 …]，預設 std max min
# 標準體型的 cover 固定有 1 項沒過（垂直往上移動後忙碌，load 90°），是已知的一瞬間遮擋。
set -e
cd "$(dirname "$0")/.."
out=.build/check; mkdir -p "$out"
S=Sources/CatCursor
src=($S/{Animations,Brain,Coat,CoatTemplates,CatLibrary,Contracts,Pose,Renderer,Rig,Shader,Physique,Sim,Preview,Marker,Effects}.swift)
swiftc -O "${src[@]}" scripts/check/main.swift -o "$out/check" & a=$!
swiftc -O "${src[@]}" $S/Settings.swift scripts/check/coat/main.swift -o "$out/coat" & b=$!
swiftc -O $S/DesktopGuard.swift scripts/check/guard/main.swift -o "$out/guard" & g=$!
wait $a; wait $b; wait $g
# 卡死保護：真的卡住要會結束，沒卡住不能誤判。跟下面的檢查同時跑
{ "$out/guard" > "$out/guard.txt" 2>&1 || echo "NG 卡死保護檢查中途停掉" >> "$out/guard.txt"; } &
# 新增貓、改毛色、還原；只寫暫存資料夾，不碰使用者的貓和設定
tmp="$(mktemp -d)"; "$out/coat" --cats cats "$tmp" > "$out/coat.txt" 2>/dev/null || echo "NG 毛色檢查中途停掉" >> "$out/coat.txt"
echo "[毛色] $(grep -c '^OK' "$out/coat.txt") 項通過"; grep NG "$out/coat.txt" || true
shapes=("$@"); [ $# -eq 0 ] && shapes=(std max min)
run() { nice -n 10 "$out/check" "$1" "$2" --cats cats > "$out/$1-$2.txt" 2>&1 || true; }
for s in "${shapes[@]}"; do
    # cover 點擊點有沒有被貓擋住、touch 手碰不碰得到、edge 有沒有超出畫布、slip 滑步、drag 毛線球、wild 極端輸入
    for k in cover touch edge slip drag wild; do run "$k" "$s" & done; wait
    for k in cover touch edge slip drag wild; do echo "[${s}] ${k}：$(tail -1 "$out/$k-$s.txt")"; grep NG "$out/$k-$s.txt" || true; done
done
wait
echo "[卡死保護] $(grep -c '^OK' "$out/guard.txt") 項通過"; grep NG "$out/guard.txt" || true
