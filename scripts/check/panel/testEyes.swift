import AppKit

/// 左右眼不同色：畫在對的那一眼、改和還原都對、存得住、匯得出去
@MainActor func oddEyes() {
    let white = CoatTemplates.all.first { $0.id == "white" }!
    // 正面看：貓的右眼在畫面左邊
    var c = white; c.eye = "#0000FF"; c.eyeR = "#FF0000"
    func eyes(_ c: Coat) -> (red: (n: Int, x: Double), blue: (n: Int, x: Double)) {
        let px = 400, im = PanelArt.shot(renderer, c, PanelStage(coat: c).pose, yaw: -.pi / 2, center: Framing.home.center, span: Framing.home.span, px: px, ink: 0.011, border: 0.026)!
        let g = Preview.context(px, px, .clear); g.draw(im, in: CGRect(x: 0, y: 0, width: px, height: px))
        let d = g.data!.assumingMemoryBound(to: UInt8.self), row = g.bytesPerRow; var r = (n: 0, x: 0.0), b = (n: 0, x: 0.0)
        for y in 0..<px { for x in 0..<px { let p = d + y * row + x * 4; let v = [Int(p[0]), Int(p[1]), Int(p[2])]
            if v[1] < 60, v[0] > 150, v[2] < 60 { r.n += 1; r.x += Double(x) }; if v[1] < 60, v[2] > 150, v[0] < 60 { b.n += 1; b.x += Double(x) } } }
        return ((r.n, r.x / Double(max(1, r.n))), (b.n, b.x / Double(max(1, b.n))))
    }
    let a = eyes(c); ok(a.red.n > 100 && a.blue.n > 100 && a.red.x < a.blue.x - 20, "貓的右眼畫在畫面左邊、左眼在右邊 \(a)")
    c.eyeR = nil; let one = eyes(c); ok(one.red.n == 0 && one.blue.n > a.blue.n * 3 / 2, "沒寫右眼就兩眼同色 \(one)")

    // 隨便改 600 次，跟「兩眼各記一個顏色」的簡單算法比
    var wrong: [String] = [], hexes = ["#111111", "#22AA22", "#6FA6D2", "#C48E3E"], odd = white; odd.id = "odd"; odd.eyeR = "#22AA22"; hexes.append(white.eye)
    for home in [white, odd] {
        let s = Settings(store: nil); var l = home.eye, r = home.color("eyeR")
        for i in 0..<300 {
            let k = EyeSide.allCases.randomElement()!, h = i % 4 == 0 ? nil : hexes.randomElement()!
            s.paint(home, k.rawValue, h)
            if k != .right { l = h ?? home.eye }; if k != .left { r = h ?? home.color("eyeR") }
            let d = s.dressed(home); if d.eye != l || d.color("eyeR") != r || (d.eyeR == nil) != (l == r) { wrong.append("\(k) \(h ?? "還原") → \(d.eye) \(d.eyeR ?? "-")，應該是 \(l) \(r)"); break }
        }
        s.paint(home, "eyeR", nil); s.paint(home, "eyeL", nil); ok(s.coatEdits.isEmpty, "\(home.id)：兩眼都還原後不留紀錄")
        s.paint(home, "eyeR", "#111111"); s.paint(home, "eye", nil); ok(s.coatEdits.isEmpty && s.dressed(home).eyeR == home.eyeR, "\(home.id)：兩眼一起還原")
    }
    ok(wrong.isEmpty, "改 600 次兩眼的顏色都對 \(wrong)")

    // 面板
    let folder = temp.appendingPathComponent("cats"), library = CatLibrary(builtIn: cats, folder: folder), m = try! library.add(white, name: "麻糬"), n = try! library.add(white, name: "豆花")
    let b = Bench(library), s = b.settings; s.catID = m.id; pump(0.1); b.tap(tr("tab.coat"))
    let eye = tr("swatch.named", tr("swatch.eye")), blue = CatPalette.eye.first { $0.name == "sapphire" }!, gold = CatPalette.eye.first { $0.name == "gold" }!
    ok(!b.has(EyeSide.both.spoken), "選別的顏色時沒有左右眼的按鈕"); b.tap(eye); ok(EyeSide.allCases.allSatisfy { b.has($0.spoken) }, "選眼睛後可以選兩眼、左眼、右眼")
    b.tap(tr("color.gold")); pump(0.1); ok(s.dressed(m).eye == gold.hex && s.dressed(m).eyeR == nil, "一開始是兩眼一起改")
    b.tap(EyeSide.right.spoken); b.tap(tr("color.sapphire")); pump(0.1); ok(s.dressed(m).eye == gold.hex && s.dressed(m).eyeR == blue.hex, "只改右眼，左眼不變")
    b.tap(EyeSide.left.spoken); b.tap(tr("tone.reset")); pump(0.1); ok(s.dressed(m).eye == white.eye && s.dressed(m).eyeR == blue.hex, "只還原左眼，右眼不變")
    ok(b[eye]?.value == tr("swatch.changed"), "右眼還改著，眼睛標成改過")
    s.catID = n.id; pump(0.1); b.tap(tr("color.gold")); pump(0.1); ok(s.dressed(n).eyeR == nil && s.dressed(n).eye == gold.hex, "換一隻兩眼同色的貓，回到兩眼一起改")
    s.catID = m.id; pump(0.1); b.tap(tr("color.gold")); pump(0.1); ok(s.dressed(m).eye == gold.hex && s.dressed(m).eyeR == blue.hex, "換回異色瞳的貓，先改左眼，不會一碰就變同色")
    b.tap(EyeSide.both.spoken); b.tap(tr("color.gold")); pump(0.1); ok(s.dressed(m).eyeR == nil && s.dressed(m).eye == gold.hex, "選兩眼就變回同色"); b.close()

    // 縮圖、匯出、存檔
    let art = PanelArt(renderer: renderer); s.paint(m, "eyeR", blue.hex); let x = s.dressed(m), f = art.face(x)!; s.paint(m, "eyeR", "#FF0000"); ok(art.face(s.dressed(m))! !== f, "改右眼後貓臉有重畫"); s.paint(m, "eyeR", blue.hex)
    let d = try! CatFile.data(x), back = try! CatFile.read(d, named: "x"); ok(back.eye == x.eye && back.eyeR == blue.hex, "匯出再匯入，兩眼都一樣")
    ok(!String(decoding: try! CatFile.data(white), as: UTF8.self).contains("eyeR"), "兩眼同色的貓，檔案跟以前一樣")
    let bad = String(decoding: d, as: UTF8.self).replacingOccurrences(of: "\"eyeR\":\"\(blue.hex)\"", with: "\"eyeR\":\"red\""); ok((try? CatFile.read(Data(bad.utf8), named: "x")) == nil && bad.contains("red"), "壞的右眼顏色讀不進來")
    let store = Memo(), p = Settings(store: store); p.paint(m, "eyeR", blue.hex); ok(Settings(store: store).dressed(m).eyeR == blue.hex, "重新打開後還在")
}
