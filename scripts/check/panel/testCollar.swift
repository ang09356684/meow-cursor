import AppKit

/// 項圈和鈴鐺：戴上、換顏色、拿掉、還原、畫花紋、匯出、存檔
@MainActor func collar() {
    let folder = temp.appendingPathComponent("cats"), library = CatLibrary(builtIn: cats, folder: folder), calico = CoatTemplates.all.first { $0.id == "calico" }!
    var dressed = calico; dressed.collar = "#5B8DD6"; dressed.bell = true
    let m = try! library.add(calico, name: "麻糬"), n = try! library.add(dressed, name: "豆花"), red = Coat.collarRed, green = CatPalette.yarn.first { $0.name == "grass" }!.hex
    let b = Bench(library), s = b.settings, st = b.stage, patch = tr("swatch.named", tr("swatch.collar")), off = CollarWear.off.title, band = CollarWear.band.title, bell = CollarWear.bell.title
    func shot(_ c: Coat) -> [UInt8] { let g = Preview.context(300, 300, .clear); g.draw(PanelArt.shot(renderer, c.borrowed(), PanelStage(coat: c).pose, yaw: -.pi / 2 + 0.5, center: Framing.home.center, span: Framing.home.span, px: 300, ink: 0.011, border: 0.026)!, in: CGRect(x: 0, y: 0, width: 300, height: 300)); return [UInt8](Data(bytes: g.data!, count: g.bytesPerRow * 300)) }
    func worn(_ c: Coat) -> String { let d = s.dressed(c); return "\(d.collar ?? "沒戴")\(d.bell == true ? "＋鈴鐺" : "")" }
    s.catID = m.id; pump(0.1); b.tap(tr("tab.coat"))
    ok(!b.has(off), "選別的顏色時沒有項圈的按鈕"); b.tap(patch); ok([off, band, bell].allSatisfy { b.has($0) } && worn(m) == "沒戴" && s.coatEdits.isEmpty, "點項圈只是打開選項，還沒戴上"); b.straight("項圈")
    b.tap(band); ok(worn(m) == red && st.coat.collar == red && b[patch]?.value == tr("swatch.changed"), "戴上項圈，先是紅色，大貓跟著戴 \(worn(m))")
    b.tap(bell); ok(worn(m) == red + "＋鈴鐺" && st.coat.bell == true, "加鈴鐺 \(worn(m))")
    b.tap(tr("color.grass")); ok(worn(m) == green + "＋鈴鐺", "換顏色，鈴鐺還在 \(worn(m))")
    let bellPatch = tr("swatch.named", tr("swatch.bell")), silver = CatPalette.bell.first { $0.name == "silver" }!.hex
    ok(b.has(bellPatch) && b[bellPatch]?.value == tr("swatch.original"), "掛了鈴鐺才有鈴鐺的顏色"); b.tap(bellPatch); ok(!b.has(off), "選鈴鐺時沒有項圈的按鈕"); b.straight("鈴鐺")
    b.tap(tr("color.silver")); ok(st.coat.bellColor == silver && worn(m) == green + "＋鈴鐺", "鈴鐺換成銀色，項圈的顏色不變"); ok(shot(st.coat) != shot({ var c = st.coat; c.bellColor = nil; return c }()), "畫出來的鈴鐺真的變色")
    b.tap(tr("tone.reset")); ok(s.dressed(m).bellColor == nil, "還原成金色"); b.tap(tr("color.silver")); b.tap(patch)
    b.tap(off); ok(worn(m) == "沒戴" && st.coat.collar == nil && st.coat.bellColor == nil && !b.has(bellPatch), "不戴，鈴鐺的顏色也收起來"); b.tap(bell); ok(st.coat.bellColor == silver, "再掛回來還是銀色"); b.tap(bellPatch); b.tap(tr("tone.reset")); b.tap(patch); b.tap(off); b.tap(band); ok(worn(m) == green, "再戴回來還是剛才的顏色 \(worn(m))")
    b.tap(tr("tone.reset")); ok(worn(m) == red, "還原顏色，項圈還戴著 \(worn(m))"); b.tap(off); ok(s.coatEdits.isEmpty, "跟原本一樣就不留紀錄")
    // 以後的新版可能多一種戴法。看不懂的當作沒選，不能讓所有貓改過的顏色和花紋一起不見
    let later = Data(##"{"a":{"colors":{"main":"#112233"},"wear":"bow"},"b":{"colors":{"eye":"#445566"},"wear":"bell"},"c":{"colors":{},"wear":3}}"##.utf8), kept = try? JSONDecoder().decode([String: CoatEdit].self, from: later)
    ok(kept?["a"] == CoatEdit(colors: ["main": "#112233"]) && kept?["b"]?.wear == .bell && kept?["c"]?.isEmpty == true, "看不懂的戴法當作沒選，顏色和別的貓都還在")
    s.catID = n.id; pump(0.1); b.tap(patch); b.tap(off); ok(b[tr("tone.reset")]?.enabled == false, "檔案裡就有項圈的貓，沒戴時不能按還原"); b.tap(bell); b.tap(tr("color.grass")); ok(b[tr("tone.reset")]?.enabled == true, "戴著又換過顏色，就能按還原"); s.wear(n, .bell); s.coatEdits = [:]; s.catID = m.id; pump(0.1); b.tap(patch)
    b.tap(tr("color.grass")); ok(worn(m) == green, "沒戴的時候挑顏色，直接戴上 \(worn(m))")

    // 畫花紋時先拿掉，畫完戴回來
    b.tap(tr("paint.start")); pump(0.1); ok(st.brush != nil && st.coat.collar == nil, "畫花紋時項圈先拿掉"); b.tap(tr("paint.done")); pump(0.1); ok(st.brush == nil && st.coat.collar == green, "畫完戴回來")
    b.tap(tr("coat.reset")); ok(worn(m) == "沒戴" && s.coatEdits.isEmpty, "恢復原本毛色，項圈也拿掉")

    // 檔案裡就戴著項圈的貓
    s.catID = n.id; pump(0.1); ok(worn(n) == "#5B8DD6＋鈴鐺" && b[patch]?.value == tr("swatch.original"), "檔案裡就有項圈 \(worn(n))")
    b.tap(off); ok(worn(n) == "沒戴" && s.dressed(n).bell == nil && b[patch]?.value == tr("swatch.changed"), "可以拿掉"); b.tap(bell); ok(worn(n) == "#5B8DD6＋鈴鐺" && s.coatEdits.isEmpty, "戴回來跟原本一樣，不留紀錄"); b.close()

    // 匯出、存檔、貓臉小圖
    s.wear(m, .bell); s.paint(m, "bell", silver); let x = s.dressed(m), back = try! CatFile.read(try! CatFile.data(x), named: "x"); ok(back.collar == red && back.bell == true && back.bellColor == silver, "匯出再匯入，項圈和鈴鐺的顏色都在")
    s.wear(n, .off); let bare = String(decoding: try! CatFile.data(s.dressed(n)), as: UTF8.self); ok(!bare.contains("collar") && !bare.contains("bell"), "拿掉後匯出，檔案裡沒有項圈")
    let store = Memo(), p = Settings(store: store); p.wear(m, .bell); p.paint(m, "collar", green); let again = Settings(store: store).dressed(m); ok(again.collar == green && again.bell == true, "重新打開後還戴著")
    let old = try? JSONDecoder().decode(CoatEdit.self, from: Data(##"{"colors":{"main":"#111111"}}"##.utf8)); ok(old?.colors["main"] == "#111111" && old?.wear == nil, "舊版存的毛色照樣讀得到")
}
