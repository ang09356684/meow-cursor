import AppKit
import simd

/// 試試動作：每個按鈕、換貓、記號、開關、暫停、大小、轉方向
@MainActor func actionsPage() {
    let b = Bench(CatLibrary(builtIn: cats, folder: nil)), s = b.settings, st = b.stage
    ok(b.host.frame.size == PanelView.size, "面板大小 \(b.host.frame.size)"); b.straight("動作頁")

    let miss = actions.filter { a in b.played = []; b.tap(a.title); return !wait { b.played == [a.mode] && st.playing == a.mode } }
    ok(miss.isEmpty, "\(actions.count) 個動作按了，桌面和大貓都會做 \(miss.map(\.title))")

    b.tap("選橘子"); ok(s.catID == "juzi" && st.coat.id == "juzi", "換成橘子")
    b.tap("選墨墨"); ok(s.catID == "momo" && st.coat.id == "momo", "換回墨墨")
    let marks = MarkerStyle.allCases.reversed().filter { m in b.tap("點擊記號：\(m.title)"); return !wait { s.marker == m } }
    ok(marks.isEmpty, "\(MarkerStyle.allCases.count) 種點擊記號都選得到 \(marks)")
    b.tap("特效"); b.tap("休息"); ok(!s.effects && !s.rest && b["特效"]?.value == "0", "關掉特效和休息")
    b.tap("特效"); b.tap("休息"); ok(s.effects && s.rest && b["特效"]?.value == "1", "再打開")
    ok(!s.capture && b["截圖時不拍到貓"]?.value == "0", "一開始截圖拍得到")
    b.tap("截圖時不拍到貓"); ok(s.capture && b["截圖時不拍到貓"]?.value == "1", "截圖的開關按了會變")
    b.tap("截圖時不拍到貓"); ok(!s.capture && s.effects && s.rest, "再按一次就變回來，不影響別的開關")
    let store = Memo(), kept = Settings(store: store); kept.capture = true
    let again = Settings(store: store); ok(again.capture, "截圖的開關會記住")
    store.set(1, forKey: "capture"); let bad = Settings(store: store); ok(!bad.capture, "壞的紀錄用預設")

    b.tap("暫停"); ok(s.paused && st.asleep && b.has("繼續"), "暫停，大貓去睡")
    b.played = []; b.tap("左手拍"); ok(b.played.isEmpty && st.playing == .pawL, "暫停時只有大貓會動")
    b.tap("繼續"); ok(!s.paused && b.has("暫停"), "繼續")

    // 大小
    let r = Settings.scaleRange, home = Settings.defaultScale, homeAt = CGFloat((home - r.lowerBound) / (r.upperBound - r.lowerBound))
    b.move(.leftMouseDown, b.spot("貓的大小", homeAt)); var sizes: [Double] = []
    for i in 1...6 { b.move(.leftMouseDragged, b.spot("貓的大小", homeAt + CGFloat(i) * 0.08)); sizes.append(s.scale) }
    b.move(.leftMouseUp, b.spot("貓的大小", homeAt + 0.48))
    ok(sizes == sizes.sorted() && Set(sizes).count == 6, "拖大小，每一步都變大 \(sizes)")
    b.slide("貓的大小", to: 1); ok(s.scale == r.upperBound, "點右端是最大 \(s.scale)")
    b.slide("貓的大小", to: 0); ok(s.scale == r.lowerBound, "點左端是最小 \(s.scale)")
    b.slide("貓的大小", to: homeAt + 0.01); ok(s.scale == home && b["貓的大小"]?.value == "100%", "靠近 100% 會吸住")
    b.slide("貓的大小", to: 1); b.slide("貓的大小", to: 0.9, clicks: 2); ok(s.scale == home, "雙擊回到 100%")
    s.scale = 500; let big = s.scale; s.scale = 1; let small = s.scale; s.scale = .nan
    ok(big == r.upperBound && small == r.lowerBound && s.scale == home, "壞的大小會收回範圍內")

    // 方向
    let wrong = PanelFacing.allCases.filter { f in b.tap("看\(f.title)"); return !wait { b.run(0.5); return st.facing == f } }
    ok(wrong.isEmpty, "四個方向都轉得到 \(wrong)")
    // deltaX 要用 CGEvent 才帶得進去；只交給預覽，不會送到系統
    let v = find(b.host, CatStageView.self)!, before = st.yaw
    v.mouseDown(with: NSEvent.mouseEvent(with: .leftMouseDown, location: .zero, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: b.w.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!)
    for _ in 0..<10 { let e = CGEvent(mouseEventSource: nil, mouseType: .leftMouseDragged, mouseCursorPosition: .zero, mouseButton: .left)!; e.setIntegerValueField(.mouseEventDeltaX, value: 8); v.mouseDragged(with: NSEvent(cgEvent: e)!) }
    ok(abs(PanelStage.wrap(st.yaw - before) - 0.96) < 0.02, "在大貓上拖 80 pt 轉 55°"); st.release()

    // 看得到才畫
    if wait(3, { v.isRunning && v.frames > 5 }) {
        b.w.orderOut(nil); wait(2) { !v.isRunning }; let n = v.frames; pump(0.4); ok(!v.isRunning && v.frames == n, "視窗收起來就停止畫")
    } else if b.w.occlusionState.contains(.visible) { ok(false, "視窗開著，大貓卻沒有在畫") } else { skip("視窗收起來就停止畫：螢幕鎖住或睡著了，現在畫不出來") }
    b.close()
}

/// 只用鍵盤：Tab 走得到每個控制項，空白鍵和方向鍵有作用
@MainActor func keyboard() {
    let b = Bench(CatLibrary(builtIn: cats, folder: nil)), s = b.settings
    let stay = Set(PanelPage.allCases.map(\.title) + PanelFacing.allCases.map { "看\($0.title)" } + ["新增貓咪", "暫停", "繼續", "放大", "縮小"])   // 按了會離開這一頁，或只是轉方向、放大，另外試
    var worked = Set<String>()
    let been = b.tour { name in
        func now() -> [String] { [s.catID, "\(s.marker)", "\(s.scale)", "\(b.played.count)"] + [s.effects, s.rest, s.capture].map(String.init) }
        let n = name ?? "滑桿", was = now()
        if name == nil { b.right() } else if !stay.contains(n) { b.space() }
        if wait(0.2, { now() != was }) { worked.insert(n) }
    }
    ok(Set(b.played).count == actions.count, "鍵盤按得到 \(actions.count) 個動作，實際 \(Set(b.played).count)")
    let want = ["選橘子", "滑桿"] + MarkerStyle.allCases.dropFirst().map { "點擊記號：\($0.title)" }
    ok(want.allSatisfy(worked.contains), "鍵盤可以換貓、調大小、換記號 \(want.filter { !worked.contains($0) })")
    let flips = ["特效", "休息", "截圖時不拍到貓"]
    ok(flips.allSatisfy { f in worked.contains { $0.hasPrefix(f) } }, "鍵盤切得到 \(flips.count) 個開關 \(worked.sorted())")
    ok(Set(PanelFacing.allCases.map { "看\($0.title)" }).union(PanelPage.allCases.map(\.title)).union(["新增貓咪", "暫停", "放大", "縮小"]).isSubset(of: been), "走得到方向、分頁、新增、暫停、放大")
    ok(b.input.keyboard, "用鍵盤時會顯示目前在哪一個")

    b.tap("調整體型"); s.catID = "momo"; var moved = Set<String>(); let titles = Set(Physique.fields.map(\.title))
    b.tour { n in
        guard n == nil else { return }
        let was = s.physiques["momo"] ?? Physique(); b.right(); wait(0.3) { (s.physiques["momo"] ?? Physique()) != was }; let now = s.physiques["momo"] ?? Physique()
        for f in Physique.fields where was[keyPath: f.path] != now[keyPath: f.path] { moved.insert(f.title) }
    }
    ok(moved == titles, "鍵盤調得到 \(moved.count) 條體型滑桿 \(titles.subtracting(moved))")

    b.tap("調整毛色"); s.physiques = [:]; var tones = 0
    b.tour { n in guard n == nil else { return }; let was = s.coatEdits; b.right(); if wait(0.3, { s.coatEdits != was }) { tones += 1 } }
    ok(tones == 3, "鍵盤調得到色調、濃淡、明暗，實際 \(tones) 條"); b.close()
}
