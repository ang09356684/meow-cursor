import AppKit

private func pixels(_ c: Coat, _ f: PanelFacing, px: Int = 300) -> [UInt8] {
    let im = PanelArt.shot(renderer, c, PanelStage(coat: c).pose, yaw: f.yaw, center: Framing.home.center, span: Framing.home.span, px: px, ink: 0.011, border: 0.026)!
    var d = [UInt8](repeating: 0, count: px * px * 4)
    let x = CGContext(data: &d, width: px, height: px, bitsPerComponent: 8, bytesPerRow: px * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    x.draw(im, in: CGRect(x: 0, y: 0, width: px, height: px)); return d
}
/// 顏色明顯不同的像素有幾個
private func differ(_ a: [UInt8], _ b: [UInt8]) -> Int {
    stride(from: 0, to: a.count, by: 4).reduce(0) { n, i in n + ((0..<3).reduce(0) { $0 + abs(Int(a[i + $1]) - Int(b[i + $1])) } > 24 ? 1 : 0) }
}

/// 改色能完整還原、花色看得到、什麼毛色字都清楚、縮圖快取
@MainActor func colours() {
    let sides = PanelFacing.allCases
    for c in cats {
        let s = Settings(store: nil), a = sides.map { pixels(s.dressed(c), $0, px: 784) }
        for w in c.swatches { s.paint(c, w.id, "#4F9B78") }; let changed = zip(a, sides).map { differ($0, pixels(s.dressed(c), $1, px: 784)) }
        for (i, w) in c.swatches.enumerated() { s.paint(c, w.id, i % 2 == 0 ? nil : c.color(w.id).lowercased()) }; s.wear(c, c.wear)
        ok(changed.allSatisfy { $0 > 2000 } && s.coatEdits.isEmpty && zip(a, sides).allSatisfy { $0 == pixels(s.dressed(c), $1, px: 784) }, "\(c.name)全部改色再還原，一個像素都不差")
    }
    // 點花色時，大貓轉到的那一面要看得到那一塊
    var weak: [String] = [], count = 0
    for t in CoatTemplates.all {
        let base = sides.map { pixels(t, $0) }; count += t.groups.count
        for g in t.groups {
            var o = t; o.hidden = (t.hidden ?? []).contains(g) ? t.hidden!.filter { $0 != g } : (t.hidden ?? []) + [g]
            let d = zip(base, sides).map { differ($0, pixels(o, $1)) }, mine = d[sides.firstIndex(of: t.facing(g))!]
            if mine < 60 || Double(mine) < Double(d.max()!) * 0.4 { weak.append("\(t.name)的\(g)") }
        }
    }
    ok(weak.isEmpty, "\(CoatTemplates.all.count) 種毛色共 \(count) 塊花色，大貓都轉到看得到的那一面 \(weak)")

    // 對比。後面的數字是最低標準
    let k = PanelTheme.contrast; var low: [String: (Float, String)] = [:], flipped = 0
    func hex() -> String { func r() -> Double { .random(in: 0...1) }; return HSB(r(), [0, 1, r()].randomElement()!, [0, 1, r(), r()].randomElement()!).hex }
    func measure(_ c: Coat) {
        for dark in [false, true] {
            let t = PanelTheme(c, dark: dark); if (PanelTheme.lum(t.page) > 0.18) == dark { flipped += 1 }
            for (n, v, goal) in [("字", k(t.ink, t.page), 7), ("次要的字", k(t.soft, t.page), 4.5), ("針織上的字", k(t.onKnit, t.knit), 4.5), ("帶子上的字", k(t.onBand, t.band), 4.5), ("按鈕上的字", k(t.onSolid, t.solid), 4.5),
                                 ("按鈕", k(t.solid, t.page), dark ? 3 : 1.8), ("毛線", max(k(t.yarnEdge, t.page), k(t.yarn, t.page)), 2.9)] as [(String, Float, Float)] where v / goal < low[n]?.0 ?? 99 {
                low[n] = (v / goal, String(format: "%.1f（標準 %.1f）", v, goal) + " \(c.colors["base"] ?? "") \(c.colors["main"] ?? "") \(c.yarn)")
            }
        }
    }
    for i in 0..<4000 { var c = cats[0]; c.colors["base"] = hex(); c.colors["main"] = i % 5 == 0 ? c.colors["base"]! : hex(); c.yarn = i % 7 == 0 ? c.colors["main"]! : hex(); measure(c) }
    (cats + CoatTemplates.all).forEach(measure)
    for (n, v) in low.sorted(by: { $0.key < $1.key }) { ok(v.0 >= 0.98, "4000 種隨機毛色，\(n)的對比最低 \(v.1)") }
    ok(flipped == 0, "淺色和深色模式的紙沒有相反")

    // 縮圖快取
    let art = PanelArt(renderer: renderer), fit = CGSize(width: 86, height: 74); var c = calico
    func page() { _ = art.face(c); for a in actions { _ = art.sticker(c, a, unit: 68, fit: fit) }; for p in PanelPreset.all { var q = c; q.physique = p.physique(on: Physique()); _ = art.preset(q, p.id) } }
    page(); let n = art.cached, face = art.face(c)!
    for h in ["#111111", "#22AA22"] { c.eye = h; page(); c.colors["orange"] = h; page(); c.hidden = [c.groups[0]]; page() }
    ok(art.cached == n && art.face(c)! !== face, "換 6 種毛色，縮圖有重畫，數量不變 \(n) → \(art.cached)")
    let old = art.face(c)!; c.nose = "#0000FF"; ok(art.face(c, fresh: false)! === old && art.face(c)! !== old, "拖的時候先用舊頭像，放手才重畫")
    art.keep([]); ok(art.cached == 0, "刪掉的貓不留縮圖")
}
