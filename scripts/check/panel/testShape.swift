import AppKit

/// 調整體型：11 條滑桿、一鍵變身、每隻貓各記各的
@MainActor func shapePage() {
    let b = Bench(CatLibrary(builtIn: cats, folder: nil), page: .shape), s = b.settings, st = b.stage
    func now(_ id: String = "heitang") -> Physique? { s.physiques[id] }
    b.straight("體型頁")

    // 拖曳腿長。中間是標準，右端是最大
    let top = Physique.fields.first { $0.title == "腿長" }!.range.upperBound
    b.move(.leftMouseDown, b.spot("腿長", 0.5)); for k in [0.6, 0.7, 0.75] { b.move(.leftMouseDragged, b.spot("腿長", k)) }
    let half = now()?.leg ?? 0; b.run(0.6); ok(abs(half - (1 + (top - 1) / 2)) < 0.011, "腿長拖到右半邊的一半是 \(half)")
    ok(abs(st.shape.leg - half) < 0.002, "拖的時候大貓跟著變")
    b.move(.leftMouseDragged, b.spot("腿長", 0.51)); ok(now() == nil, "靠近標準會吸住，不留紀錄")
    b.move(.leftMouseDragged, b.spot("腿長", 1.3)); ok(now()?.leg == top, "拖過頭停在最大")
    b.move(.leftMouseUp, b.spot("腿長", 1.3))
    b.slide("頭大小", to: 0); let head = now()?.head; ok(head == Physique.fields[0].range.lowerBound && now()?.leg == top, "點左端是最小，其他部位不變")
    b.slide("腿長", to: 1, clicks: 2); ok(now()?.leg == 1 && now()?.head == head, "雙擊只讓這條回到標準")

    // 各記各的
    b.tap("選粉圓"); ok(st.shape == Physique() && now("fenyuan") == nil, "換粉圓是標準體型")
    let off = PanelPreset.all.filter { p in b.tap("變成\(p.title)"); return !wait { (now("fenyuan") ?? Physique()).looksLike(p.physique(on: Physique())) } }
    ok(off.isEmpty, "\(PanelPreset.all.count) 個一鍵變身都套得上 \(off.map(\.title))"); let round = now("fenyuan")
    b.tap("選黑糖"); ok(st.shape.head == head && now("fenyuan") == round, "換回黑糖，兩隻各記各的")
    b.tap("恢復標準體型"); b.run(1); ok(now() == nil && now("fenyuan") == round, "恢復標準只清黑糖")
    ok(st.shape == Physique() && st.frame == Framing.home, "大貓回到標準大小")

    // 每一條
    var bad = Physique.fields.filter { f in b.slide(f.title, to: 1); return !wait { now()?[keyPath: f.path] == f.range.upperBound && b[f.title]?.value == "\(Int((f.range.upperBound * 100).rounded()))%" } }
    ok(bad.isEmpty, "\(Physique.fields.count) 條都拉得到最大，數字也對 \(bad.map(\.title))")
    bad = Physique.fields.filter { f in b.slide(f.title, to: 0); return !wait { now()?[keyPath: f.path] == f.range.lowerBound } }
    ok(bad.isEmpty, "都拉得到最小 \(bad.map(\.title))")
    for f in Physique.fields { b.slide(f.title, to: 0.5) }; ok(now() == nil, "全部點回中間，紀錄拿掉")

    // 拖到一半換貓、換頁
    b.move(.leftMouseDown, b.spot("頭大小", 0.5)); b.move(.leftMouseDragged, b.spot("頭大小", 0.9)); let end = b.spot("頭大小", 0.9)
    s.catID = "fenyuan"; pump(0.1); s.catID = "heitang"; b.move(.leftMouseUp, end)
    b.tap("試試動作"); b.tap("左手拍"); ok(st.playing == .pawL, "拖到一半換貓換頁，之後還能正常按"); b.close()

    // 不是從 100% 出發的貓
    var odd = cats[1]; odd.physique = PanelPreset.all[1].physique(on: Physique()); let t = Settings(store: nil)
    t.reshape(odd, Physique()); let kept = t.physiques[odd.id] == Physique(); t.reshape(odd, odd.homePhysique)
    ok(kept && t.physiques.isEmpty, "原本就胖的貓，調成 100% 要記，調回牠自己的樣子才不用記")
}
