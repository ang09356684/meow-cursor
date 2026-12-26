import AppKit
import Combine

/// 新增三花 → 改色 → 關花色 → 還原 → 改名 → 刪除，中間讓存檔失敗
@MainActor func coatPage() {
    let fm = FileManager.default, folder = temp.appendingPathComponent("cats-\(getpid())")
    func locked(_ on: Bool) { try! fm.setAttributes([.posixPermissions: on ? 0o555 : 0o755], ofItemAtPath: folder.path) }
    try! fm.createDirectory(at: folder, withIntermediateDirectories: true); defer { locked(false) }
    let b = Bench(CatLibrary(builtIn: cats, folder: folder)), s = b.settings, st = b.stage, library = b.library

    // 新增
    b.tap("新增貓咪"); pump(0.3); ok(st.coat.id == "panel-draft" && s.catID == "momo", "按＋先看樣子，桌面還是墨墨")
    ok(b.field == nil, "游標沒有自己跑進名字框"); b.straight("新增頁")
    let miss = CoatTemplates.all.filter { t in b.tap(t.name); return !wait { st.coat.look == t.look } }
    ok(miss.isEmpty, "\(CoatTemplates.all.count) 種基本毛色都點得到 \(miss.map(\.name))"); b.tap(calico.name)
    b.tap("名字"); ok(b.type("一二三四五六七八九十甲乙丙丁戊己庚辛") && b.says("只留前 16 字") && b.has("新增一二三四五六七八九十甲乙丙丁戊己"), "名字最多 16 個字，超過會說明"); b.straight("新增頁長名字"); b.type("麻糬")
    locked(true); b.tap("新增麻糬"); ok(b.says("麻糬沒有新增成功") && b.has("知道了"), "存不進去會說明原因")
    ok(library.cats.count == cats.count && s.catID == "momo" && st.coat.id == "panel-draft", "沒有多一隻貓，留在原頁"); b.straight("新增失敗")
    b.tap("知道了"); ok(!b.has("知道了"), "訊息關得掉"); locked(false); b.tap("新增麻糬")
    guard library.cats.count == cats.count + 1, let c = library.cats.last else { ok(false, "新增麻糬"); return }
    let file = folder.appendingPathComponent(c.id + ".json"); pump(0.3)
    ok(c.name == "麻糬" && s.catID == c.id && st.coat.id == c.id && fm.fileExists(atPath: file.path), "新增麻糬，自動選中，檔案有存")
    ok(b.field == nil && b.has("還原這個顏色"), "直接到毛色頁，游標不在輸入框"); b.straight("毛色頁")

    // 顏色
    func edit() -> CoatEdit { s.coatEdits[c.id] ?? CoatEdit() }
    b.tap("橘色的顏色"); b.tap("深橘"); let deep = edit().colors["orange"]
    ok(deep != nil && edit().colors.count == 1 && st.coat.colors["orange"] == deep, "橘色改深橘，只改這個顏色，大貓跟著變")
    var redraws = 0; let sink = s.$coatEdits.dropFirst().sink { _ in redraws += 1 }, began = CACurrentMediaTime()
    b.move(.leftMouseDown, b.spot("色調", 0.2, title: 44))
    for i in 0..<60 { b.post(.leftMouseDragged, b.spot("色調", 0.2 + CGFloat(i) * 0.0085, title: 44)); pump(0.008) }
    flush()
    let mid = st.coat.colors["orange"]; b.move(.leftMouseUp, b.spot("色調", 0.7015, title: 44)); pump(0.15); sink.cancel()
    let most = Int((CACurrentMediaTime() - began) / Throttle.gap) + 2, hue = HSB(hex: edit().colors["orange"] ?? "").h
    ok(mid != deep, "拖色調時大貓就在變"); ok(redraws <= most, "拖 60 步重畫 \(redraws) 次，沒有超過上限 \(most)")
    ok(abs(hue - 0.7015) < 0.01, String(format: "停在放手的位置 %.3f", hue))
    b.tap("色碼"); ok(b.type("8a919c"), "點得到色碼框"); b.command(#selector(NSResponder.insertNewline(_:))); ok(edit().colors["orange"] == "#8A919C", "輸入色碼")
    b.type("亂打"); b.command(#selector(NSResponder.insertNewline(_:))); ok(edit().colors["orange"] == "#8A919C", "亂打不會改")

    // 花色
    let g = calico.groups[0]; b.tap(g); ok(edit().hidden?.contains(g) == true && !st.coat.shows(g) && b[g]?.value == "關", "關掉\(g)")
    b.tap("還原這個顏色"); ok(edit().colors.isEmpty && edit().hidden != nil, "還原這個顏色，花色不動")
    b.tap(g); ok(edit().hidden == nil && b[g]?.value == "開", "再點一次打開，紀錄拿掉")
    let stuck = calico.groups.filter { n in let was = st.coat.shows(n); b.tap(n); let off = wait { st.coat.shows(n) != was }; b.tap(n); return !(off && wait { st.coat.shows(n) == was }) }
    ok(stuck.isEmpty, "\(calico.groups.count) 塊花色都關得掉、開得回來 \(stuck)")
    b.tap("橘色的顏色"); b.tap("深橘"); b.tap(g); b.tap("恢復原本毛色"); ok(s.coatEdits[c.id] == nil && st.coat.look == c.look, "恢復原本毛色，全部還原")

    // 改名
    b.tap("名字"); ok(b.type("阿花"), "點得到改名框"); b.tap("改名")
    ok(library[c.id]?.name == "阿花" && (try? String(contentsOf: file, encoding: .utf8))?.contains("阿花") == true, "改名有存檔")

    // 刪除
    s.paint(c, "orange", "#8A919C"); s.reshape(c, PanelPreset.all[0].physique(on: Physique())); pump(0.1)
    b.tap("刪除這隻貓"); ok(library[c.id] != nil && b.has("確定刪除阿花"), "刪除會先問"); b.straight("刪除確認")
    b.tap("取消"); ok(library[c.id] != nil && b.has("刪除這隻貓"), "取消就沒事")
    locked(true); b.tap("刪除這隻貓"); b.tap("確定刪除阿花"); ok(library[c.id] != nil && s.coatEdits[c.id] != nil && b.has("知道了"), "刪不掉時貓和設定都還在，會說明原因")
    locked(false); if !b.has("確定刪除阿花") { b.tap("刪除這隻貓") }; b.tap("確定刪除阿花")
    ok(library[c.id] == nil && !fm.fileExists(atPath: file.path) && trashed == [file.lastPathComponent], "刪除，檔案移到垃圾桶")
    ok(s.catID == "momo" && st.coat.id == "momo" && s.coatEdits.isEmpty && s.physiques.isEmpty, "選回第一隻，牠的設定清掉")
    pump(0.3); b.tap("左手拍"); ok(b.played == [.pawL], "回到動作頁")

    b.tap("調整毛色"); ok(!b.has("改名") && !b.has("刪除這隻貓"), "內建的貓不能改名、不能刪"); b.straight("內建貓毛色頁"); b.close()
}

/// 很多隻貓：箭頭、滾輪、＋、Esc
@MainActor func manyCats() {
    // 四隻不用捲；再多時，視窗拉寬就看得到更多
    do {
        let few = CatLibrary(builtIn: cats, folder: nil); for t in CoatTemplates.all.prefix(4 - cats.count) { _ = try! few.add(t, name: "") }
        let b = Bench(few); ok(few.cats.count == 4 && !b.has("往後捲") && few.cats.allSatisfy { b.has("選\($0.name)") }, "四隻全部看得到，不用捲")
        let miss = few.cats.reversed().filter { let c = $0; b.tap("選\(c.name)"); return !wait { b.settings.catID == c.id } }; ok(miss.isEmpty, "四隻都點得到 \(miss.map(\.name))")
        for t in CoatTemplates.all.dropFirst(5).prefix(3) { _ = try! few.add(t, name: "") }; ok(wait { b.has("往後捲") }, "七隻放不下，出現箭頭")
        b.w.setContentSize(CGSize(width: PanelView.size.width + 300, height: PanelView.size.height)); ok(wait { !b.has("往後捲") }, "視窗拉寬，七隻都看得到"); b.close()
    }
    let library = CatLibrary(builtIn: cats, folder: nil); for t in CoatTemplates.all { _ = try! library.add(t, name: "") }
    let b = Bench(library), s = b.settings, st = b.stage, list = library.cats, last = list.last!
    /// 那隻貓整格都在貓架裡，沒有被箭頭蓋住
    func shown(_ c: Coat) -> Bool {
        guard let f = b["選\(c.name)"]?.frame, let l = b["往前捲"]?.frame, let r = b["往後捲"]?.frame else { return false }
        return f.midX > l.maxX && f.midX < r.minX
    }
    func scroll(_ name: String) { for _ in 0..<list.count { b.tap(name) }; pump(0.3) }
    b.straight("很多貓"); let first = list.filter(shown); ok(first.count >= 2 && first.first?.id == list[0].id, "一開始看得到 \(first.map(\.name))")
    let miss = first.filter { let c = $0; b.tap("選\(c.name)"); return !wait { s.catID == c.id } }; ok(miss.isEmpty, "看得到的都點得到 \(miss.map(\.name))")
    scroll("往後捲"); ok(shown(last), "箭頭捲得到最後一隻"); b.tap("選\(last.name)"); ok(s.catID == last.id, "點得到最後一隻")
    scroll("往前捲"); ok(shown(list[0]), "捲得回最前面")
    s.catID = list[9].id; ok(wait(2) { shown(list[9]) }, "從別處選的貓會自己捲進來")

    b.tap("新增貓咪"); ok(st.coat.id == "panel-draft", "捲到哪裡都按得到＋")
    b.tap("選\(list[9].name)"); ok(st.coat.id == list[9].id, "點貓就離開新增")
    b.tap("新增貓咪"); b.tap("名字"); ok(b.field != nil, "點得到名字框"); b.command(#selector(NSResponder.cancelOperation(_:))); ok(st.coat.id == list[9].id, "打字時按 Esc 離開新增")

    // 一般滑鼠只有上下滾。事件只交給這個程式，不會送到系統
    s.catID = list[0].id; pump(0.5); let x0 = b["選\(list[3].name)"]?.frame.minX ?? 0, f = b["選\(list[1].name)"]!.frame, at = CGPoint(x: f.midX, y: f.midY)
    let e = CGEvent(scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: -100, wheel2: 0, wheel3: 0)!
    let p = b.w.convertPoint(toScreen: CGPoint(x: at.x, y: PanelView.size.height - at.y)); e.location = CGPoint(x: p.x, y: NSScreen.screens[0].frame.height - p.y)
    e.setIntegerValueField(.mouseEventWindowUnderMousePointer, value: Int64(b.w.windowNumber)); e.setIntegerValueField(CGEventField(rawValue: 51)!, value: Int64(b.w.windowNumber))
    typealias Put = @convention(c) (CGEvent, CGPoint) -> Void
    guard let sym = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGEventSetWindowLocation") else { skip("滾輪：這版系統沒有辦法指定事件的視窗"); b.close(); return }
    unsafeBitCast(sym, to: Put.self)(e, at); app.sendEvent(NSEvent(cgEvent: e)!); pump(0.4)
    ok(x0 - (b["選\(list[3].name)"]?.frame.minX ?? x0) > 60, "滾輪往下，貓往左捲"); b.close()
}
