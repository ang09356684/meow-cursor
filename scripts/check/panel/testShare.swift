import AppKit

/// 假裝從 Finder 拖檔案進來
private final class Drag: NSObject, NSDraggingInfo {
    let board = NSPasteboard(name: NSPasteboard.Name("catcursor-check-\(getpid())")), at: CGPoint, w: NSWindow
    init(_ files: [URL], at: CGPoint, in w: NSWindow) { self.at = at; self.w = w; super.init(); board.clearContents(); board.writeObjects(files as [NSURL]) }
    var draggingDestinationWindow: NSWindow? { w }
    var draggingSourceOperationMask: NSDragOperation { [.copy, .generic] }
    var draggingLocation: NSPoint { at }
    var draggedImageLocation: NSPoint { at }
    var draggedImage: NSImage? { nil }
    var draggingPasteboard: NSPasteboard { board }
    var draggingSource: Any? { nil }
    var draggingSequenceNumber: Int { 7 }
    func slideDraggedImage(to p: NSPoint) {}
    var draggingFormation: NSDraggingFormation = .default
    var animatesToDestination = false
    var numberOfValidItemsForDrop = 1
    func enumerateDraggingItems(options: NSDraggingItemEnumerationOptions, for v: NSView?, classes: [AnyClass], searchOptions: [NSPasteboard.ReadingOptionKey: Any], using f: (NSDraggingItem, Int, UnsafeMutablePointer<ObjCBool>) -> Void) {}
    var springLoadingHighlight: NSSpringLoadingHighlight { .none }
    func resetSpringLoading() {}
}
private struct Dice: RandomNumberGenerator { var s: UInt64; mutating func next() -> UInt64 { s = s &* 6364136223846793005 &+ 1442695040888963407; return s ^ (s >> 29) } }

/// 匯出、匯入貓咪檔，以及壞掉或故意弄壞的檔案
@MainActor func sharing() {
    let fm = FileManager.default, desk = temp.appendingPathComponent("desk"); try! fm.createDirectory(at: desk, withIntermediateDirectories: true)
    func put(_ name: String, _ d: Data) -> URL { let f = desk.appendingPathComponent(name); try! d.write(to: f); return f }
    func paint(_ c: Coat) -> [Data] { (0..<Coat.parts.count).map { let x = c.paint($0); return withExtendedLifetime(x) { Data(bytes: x.data!, count: x.bytesPerRow * x.height) } } }

    // 格式
    let all = cats + CoatTemplates.all
    let odd = all.filter { c in (try? CatFile.read(CatFile.data(c), named: "x")).map { $0.look != c.look || $0.shapes.count != c.shapes.count || $0.name != c.name } ?? true }.map(\.name)
    ok(odd.isEmpty, "\(all.count) 隻貓匯出再讀回來都一樣 \(odd)")
    for c in cats { ok(paint(try! CatFile.read(CatFile.data(c), named: "x")) == paint(c), "\(c.name)：匯出再匯入，花紋逐點相同") }
    let text = String(decoding: try! CatFile.data(cats[0]), as: UTF8.self)
    ok(!text.contains("note") && !text.contains(cats[0].id) && !text.contains("order") && text.contains("\"format\":1"), "檔案裡沒有花紋備註和編號")

    // 匯出：連同調過的毛色和體型
    var asked: [NSSavePanel] = [], answer: [URL] = []
    CatDialog.ask = { p, done in asked.append(p); done(answer) }
    let home = temp.appendingPathComponent("me"), mine = CatLibrary(builtIn: [], folder: home); _ = try! mine.adopt(calico, name: "a/b:麻糬")
    let b = Bench(mine, page: .coat), me = mine.cats[0]
    b.settings.paint(me, "orange", "#123456"); b.settings.flip(me, me.groups[0]); var fat = Physique(); fat.girth = 1.4; b.settings.reshape(me, fat); pump(0.2)
    let out = desk.appendingPathComponent("麻糬.meowcat"); answer = [out]
    for p in PanelPage.allCases {
        b.tap(p.title); let i = b["匯入…"]?.frame, o = b["匯出\(me.name)"]?.frame
        ok(i != nil && o != nil && i!.minY == o!.minY && i!.maxX < o!.minX && o!.maxX < 392 && i!.minY > b["選\(me.name)"]!.frame.midY, "\(p.title)：匯入和匯出並排在貓的下面")
    }
    b.tap("匯出\(me.name)"); let got = try? CatFile.read(out)
    ok(got?.colors["orange"] == "#123456" && got?.hidden == b.settings.dressed(me).hidden && got?.hidden?.contains(me.groups[0]) == true && got?.physique?.girth == 1.4 && got?.name == me.name, "匯出的是調過毛色和體型的樣子")
    ok(asked.last?.nameFieldStringValue == "a-b-麻糬.meowcat", "檔名裡不能用的字會換掉：\(asked.last?.nameFieldStringValue ?? "")")
    ok(asked.last?.message == tr("export.hint") && tr("export.hint").contains("體型"), "存檔視窗寫明會存毛色和體型")
    let before = asked.count; b.tap("新增貓咪"); b.tap("匯出\(me.name)"); ok(asked.count == before && b.has("匯入…"), "新增到一半只能匯入，不能匯出"); b.tap("取消")
    answer = []; let size = try! Data(contentsOf: out); b.tap("匯出\(me.name)"); ok((try? Data(contentsOf: out)) == size && !b.has("知道了"), "取消匯出什麼都不會發生")
    answer = [desk.appendingPathComponent("沒有這個資料夾/x.meowcat")]; b.tap("匯出\(me.name)"); ok(b.says("沒有匯出成功"), "存不進去時會說"); b.tap("知道了"); b.close()

    // 家人第一次打開就匯入：直接換掉先放的三花
    let hei = put("墨墨.meowcat", try! CatFile.data(cats[0])), fen = put("橘子.json", try! CatFile.data(cats[1]))
    let f1 = temp.appendingPathComponent("family"), l = CatLibrary(builtIn: [], folder: f1), c = Bench(l, draft: CatDraft(template: CatLibrary.firstPick.id)), id = l.cats[0].id
    for x in Language.allCases { c.settings.language = x; pump(0.15); c.straight("引導匯入-\(x.rawValue)") }
    c.settings.language = .zh; pump(0.2); answer = [hei, fen]; c.tap("匯入…")
    ok(l.cats.map(\.name) == ["墨墨", "橘子"] && l.cats[0].id == id && l.starter == nil, "引導頁一次匯入兩隻，三花換成墨墨 \(l.cats.map(\.name))")
    ok(c.settings.catID == id && c.stage.coat.look == cats[0].look && c.has("左手拍"), "指標變成墨墨，並到動作頁")
    ok((asked.last as? NSOpenPanel)?.allowsMultipleSelection == true, "可以一次選好幾個檔")
    ok(CatLibrary(builtIn: [], folder: f1).cats.map(\.look) == [cats[0].look, cats[1].look], "重開之後都還在")

    // 同一隻再匯入一次
    c.tap("新增貓咪"); answer = [fen]; c.tap("匯入…"); ok(l.cats.count == 2 && l[c.settings.catID]?.name == "橘子" && !c.says("還沒新增"), "已經有的不會重複加，只是換成那隻")

    // 壞掉的檔案
    var json = try! JSONSerialization.jsonObject(with: CatFile.data(cats[0])) as! [String: Any]
    func bad(_ name: String, _ why: String, _ change: (inout [String: Any]) -> Void) {
        var j = json; change(&j); check(name, put("壞.meowcat", try! JSONSerialization.data(withJSONObject: j)), why)
    }
    func check(_ name: String, _ f: URL, _ why: String) {
        c.tap("新增貓咪"); answer = [f]; c.tap("匯入…")
        ok(l.cats.count == 2 && c.says(why), "擋下\(name)"); c.tap("知道了"); c.tap("取消")
    }
    func shape(_ j: inout [String: Any], _ k: String, _ v: Any) { var s = j["shapes"] as! [[String: Any]]; s[0][k] = v; j["shapes"] = s }
    let no = "不是貓咪檔"
    check("不是 JSON 的檔", put("壞.meowcat", Data("你好".utf8)), no); check("空的檔", put("壞.meowcat", Data()), no)
    check("太大的檔", put("壞.meowcat", Data(count: CatFile.maxBytes + 1)), no)
    check("不存在的檔", desk.appendingPathComponent("無.meowcat"), "檔案打不開"); check("資料夾", desk, "檔案打不開")
    bad("新版格式", "新版") { $0["format"] = 2 }
    bad("壞的顏色", no) { $0["eye"] = "red" }
    bad("沒有主色", no) { $0["colors"] = ["base": "#FFFFFF"] }
    bad("少一個座標的點", no) { shape(&$0, "pts", [[1], [2, 3], [4, 5]]) }
    bad("超大的座標", no) { shape(&$0, "pts", [[1e30, 0], [2, 3], [-1e30, 5]]) }
    bad("沒有這個部位", no) { shape(&$0, "part", "wing") }
    bad("沒有這個顏色", no) { shape(&$0, "color", "gold") }
    bad("太粗的線", no) { shape(&$0, "width", 1e9) }
    bad("太多塊花紋", no) { let s = ($0["shapes"] as! [Any])[0]; $0["shapes"] = Array(repeating: s, count: CatFile.maxShapes + 1) }
    bad("太長的字", no) { $0["name"] = "e" + String(repeating: "\u{301}", count: 5000) }
    c.tap("新增貓咪"); answer = [put("壞.meowcat", Data()), put("好.meowcat", try! CatFile.data(CoatTemplates.all[1]))]; c.tap("匯入…")
    ok(l.cats.count == 3 && c.says("壞.meowcat") && c.has("左手拍"), "一好一壞：好的加進來，壞的會說"); c.tap("知道了")
    json["name"] = "  "; answer = [put("小黑.meowcat", try! JSONSerialization.data(withJSONObject: json))]; c.tap("新增貓咪"); c.tap("匯入…"); ok(l.cats.last?.name == "小黑", "檔案裡沒有名字時用檔名")

    // 拖進來
    let n = l.cats.count, drop = put("拖.meowcat", try! CatFile.data(CoatTemplates.all[2])), spot = CGPoint(x: 700, y: 300)
    func takers(_ v: NSView) -> [NSView] { (v.registeredDraggedTypes.isEmpty ? [] : [v]) + v.subviews.flatMap(takers) }
    let d = Drag([drop], at: spot, in: c.w), t = takers(c.host).first
    if let t {
        let e = t.draggingEntered(d); _ = t.draggingUpdated(d); pump(0.2); ok(e != [] && c.says("放開就加入"), "拖到面板上會提示放開")
        _ = t.prepareForDragOperation(d); _ = t.performDragOperation(d); t.concludeDragOperation(d)
        ok(l.cats.count == n + 1 && l[c.settings.catID]?.look == CoatTemplates.all[2].look, "放開就加入"); t.draggingEnded(d); pump(0.2); ok(!c.says("放開就加入"), "提示收掉")
    } else { ok(false, "面板沒有接受拖進來的檔案") }
    d.board.releaseGlobally(); c.close()

    // 在 Finder 連按兩下：面板沒開也會打開並加入
    let k = CatLibrary(builtIn: [], folder: temp.appendingPathComponent("open")), set = Settings(store: nil), panel = ControlPanel(library: k, renderer: renderer, settings: set) { _ in }
    func close() { app.windows.first { $0.isVisible && $0.title == "Meow Cursor" }?.performClose(nil); pump(0.1) }
    panel.take([hei]); ok(k.cats.map(\.name) == ["墨墨"] && set.catID == k.cats[0].id, "第一次打開就是連按兩下檔案：直接是墨墨")
    panel.take([fen]); ok(k.cats.count == 2 && k[set.catID]?.name == "橘子", "面板開著時再打開一個檔"); close()
    panel.take([hei]); ok(k.cats.count == 2 && k[set.catID]?.name == "墨墨", "面板關著時打開已經有的貓，換成牠"); close()

    // 隨機改壞：不是擋下來，就是畫得出來，而且不會太久（主執行緒卡 6 秒 app 會自己結束）
    var dice = Dice(s: 7), passed = 0, slow = 0.0; let raw = [UInt8](try! CatFile.data(cats[1])), marks = [UInt8]("0123456789-.,[]{}\"eE".utf8)
    for _ in 0..<1500 {
        var r = raw; for _ in 0..<Int.random(in: 1...4, using: &dice) { r[Int.random(in: 0..<r.count, using: &dice)] = marks.randomElement(using: &dice)! }
        guard let c = try? CatFile.read(Data(r), named: "x") else { continue }
        passed += 1; if passed % 12 == 0 { let t = Date(); _ = paint(c); slow = max(slow, Date().timeIntervalSince(t)) }
    }
    ok(passed > 50 && passed < 1500 && slow < 3, "隨機改壞 1500 次：\(passed) 次還能用，畫得出來，最慢 \(String(format: "%.2f", slow)) 秒")
    // 剛好在上限的檔案
    var big = cats[0]; big.shapes = (0..<CatFile.maxShapes).map { i in var s = Coat.Shape(part: "head", color: "main"); s.pts = [[-500, -240], [500, 240], [-480 + Float(i) / 10, 240]].map { $0.map { $0 * 0.45 } }; return s }
    let started = Date(); if let g = try? CatFile.read(CatFile.data(big), named: "x") { _ = paint(g) } else { ok(false, "上限測試檔應該要合格") }
    ok(Date().timeIntervalSince(started) < 3, "接近上限的檔案 \(String(format: "%.2f", Date().timeIntervalSince(started))) 秒畫完")
}
