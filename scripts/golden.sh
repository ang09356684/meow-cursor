#!/bin/bash
# 產生 Windows 版比對用的標準答案：windows/golden/。只能在 Mac 上跑；改了動作、骨架、毛色或畫法之後要重跑一次。
set -euo pipefail
cd "$(dirname "$0")/.."
S=Sources/CatCursor; out=windows/golden; tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
swiftc -O $S/{Animations,Brain,Coat,CoatPaint,CoatSkin,CoatTemplates,CatLibrary,CatFile,L10n,Contracts,Pose,Renderer,Rig,Shader,Physique,Sim,Preview,Marker,Effects}.swift scripts/golden/main.swift -o "$tmp/golden"
"$tmp/golden" "$tmp/out"
gzip -n -9 "$tmp"/out/brain-*.json "$tmp/out/rig.json"
mkdir -p "$out"; rm -rf "$out"/{coats,textures,templates} "$out"/*.gz
cp -R "$tmp/out/." "$out/"
du -sh "$out"
