#!/bin/bash
# 控制面板的點擊與輸入檢查。用法：scripts/check/panel.sh [項目 …]，不寫就全部跑
# 視窗是透明的，選單列圖示和垃圾桶是假的，家目錄換成暫存資料夾：不搶焦點，也不碰使用者的貓、設定和垃圾桶。
# 完整紀錄在 .build/check/panel-<項目>.txt。有沒過的項目時，結束碼是 1。
set -e
cd "$(dirname "$0")/../.."
out=.build/check; mkdir -p "$out"
all=(actions keys shape coat strip window colors fit play language welcome share paint brush eyes collar zoom startup)
title() { case $1 in
  actions) echo 動作頁;; keys) echo 鍵盤;; shape) echo 體型頁;; coat) echo 新增與毛色;; strip) echo 很多貓;;
  window) echo 選單與視窗;; colors) echo 顏色;; fit) echo 取景;; play) echo 播放;; language) echo 語言;; welcome) echo 第一隻貓;; share) echo 匯出匯入;; paint) echo 畫花紋;; brush) echo 筆畫的位置;; eyes) echo 左右眼;; collar) echo 項圈;; zoom) echo 放大;; startup) echo 開機自動啟動;; *) echo "$1";; esac; }

src=(); for f in Sources/CatCursor/*.swift; do
  case $(basename "$f") in main.swift|App.swift|Sim.swift|ReadmeArt.swift|ReadmePaint.swift|Desktop*|PhotoCoat*) ;; *) src+=("$f");; esac
done
nice -n 10 swiftc -O -j 6 "${src[@]}" scripts/check/panel/*.swift -o "$out/panel"

tmp="$(cd "$(mktemp -d)" && pwd -P)"; trap 'chmod -R u+w "$tmp"; rm -rf "$tmp"' EXIT
items=("$@"); [ $# -eq 0 ] && items=("${all[@]}")
for i in "${items[@]}"; do
  mkdir -p "$tmp/$i"
  { CFFIXED_USER_HOME="$tmp/$i" nice -n 10 "$out/panel" --cats cats "$i" "$tmp/$i" > "$out/panel-$i.txt" 2> "$out/panel-$i.err" || true
    [ "$(tail -1 "$out/panel-$i.txt")" = 完成 ] || echo "NG 檢查中途停掉，原因看 $out/panel-$i.err" >> "$out/panel-$i.txt"; } &
done
wait

good=0; bad=0
for i in "${items[@]}"; do
  f="$out/panel-$i.txt"; o=$(grep -c '^OK' "$f" || true); n=$(grep -c '^NG' "$f" || true); good=$((good + o)); bad=$((bad + n))
  echo "[$(title "$i")] $o 項通過"; grep -E '^(NG|略過)' "$f" || true
done
echo "面板：共 $good 項通過，$bad 項沒過"
[ "$bad" -eq 0 ]
