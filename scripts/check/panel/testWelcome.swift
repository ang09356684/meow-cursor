import AppKit

/// 第一次打開：先放一隻、引導做第一隻、離開引導、只剩一隻不能刪
@MainActor func firstCat() {
    let fm = FileManager.default
    func fresh(_ name: String) -> (CatLibrary, URL) { let f = temp.appendingPathComponent(name); return (CatLibrary(builtIn: [], folder: f), f) }
    func files(_ f: URL) -> [String] { ((try? fm.contentsOfDirectory(atPath: f.path)) ?? []).filter { $0.hasSuffix(".json") } }
    func open(_ l: CatLibrary) -> Bench { Bench(l, draft: l.starter.map { _ in CatDraft(template: CatLibrary.firstPick.id) }) }

    // 做第一隻
    let (l, f) = fresh("a"), id = l.cats[0].id
    ok(l.cats.count == 1 && l.starter == id && l.cats[0].name == "三花貓" && files(f) == [id + ".json"], "還沒有貓時先放一隻三花，有存檔")
    let b = open(l), s = b.settings
    ok(b.says("做你的第一隻貓") && b.has("語言") && !b.has("取消") && b.says("選單列的貓臉") && b.says("開機後貓會自己出現"), "直接進引導，可以換語言，會說開機自動啟動"); b.straight("引導")
    b.tap("橘貓"); b.tap("名字"); b.type("小橘"); s.language = .en; pump(0.2)
    ok(b.says("Make your first cat") && b.has("Add 小橘") && b.stage.coat.look == CoatTemplates.all.first { $0.id == "orange" }!.look, "中途換語言，選好的毛色和名字還在"); b.straight("引導英文")
    s.language = .zh; pump(0.2); b.tap("新增小橘")
    ok(l.cats.count == 1 && l.cats[0].id == id && l.cats[0].name == "小橘" && s.catID == id && l.starter == nil && files(f) == [id + ".json"], "三花直接換成小橘，沒有多一隻")
    ok(b.stage.coat.id == id && b.stage.coat.look == l.cats[0].look && b.has("左手拍") && !b.says("做你的第一隻貓"), "做好就到動作頁，大貓是小橘")
    let again = CatLibrary(builtIn: [], folder: f); ok(again.starter == nil && again.cats.map(\.name) == ["小橘"], "下次打開不再引導")

    // 只剩一隻不能刪
    b.tap("調整毛色"); ok(b.has("改名") && !b.has("刪除這隻貓"), "只有一隻時可以改名，不能刪")
    try! l.remove(id); ok(l.cats.count == 1 && trashed.isEmpty, "直接叫程式刪最後一隻也不會刪")
    b.tap("新增貓咪"); ok(b.says("新增貓咪") && b.has("取消") && !b.says("做你的第一隻貓"), "第二隻是一般的新增頁"); b.tap("新增白貓"); pump(0.1)
    ok(l.cats.count == 2 && b.has("刪除這隻貓"), "有兩隻就可以刪"); b.close()

    // 不想做
    let (m, _) = fresh("b"), c = open(m); c.tap("選三花貓")
    ok(m.starter == nil && c.has("左手拍") && m.cats.count == 1, "點左下的三花就離開引導，直接用牠"); c.tap("新增貓咪"); ok(!c.says("做你的第一隻貓"), "之後按＋是一般的新增頁"); c.close()

    // 真的視窗；沒選就關掉，再打開還是引導
    let (n, _) = fresh("c"), panel = ControlPanel(library: n, renderer: renderer, settings: Settings(store: nil)) { _ in }
    func guiding() -> Bool { app.windows.first { $0.isVisible && $0.title == "Meow Cursor" }.flatMap { find($0.contentView!, CatStageView.self) }?.stage.coat.id == "panel-draft" }
    panel.show(); ok(guiding(), "控制面板第一次打開是引導"); app.windows.first { $0.isVisible && $0.title == "Meow Cursor" }?.performClose(nil); pump(0.1)
    panel.show(); ok(guiding(), "還沒選就關掉，再打開還是引導"); app.windows.first { $0.isVisible && $0.title == "Meow Cursor" }?.performClose(nil)

    // 資料夾寫不進去也要有貓
    let shut = temp.appendingPathComponent("d"); try! fm.createDirectory(at: shut, withIntermediateDirectories: true); try! fm.setAttributes([.posixPermissions: 0o555], ofItemAtPath: shut.path)
    let o = CatLibrary(builtIn: [], folder: shut.appendingPathComponent("cats")); ok(o.cats.count == 1, "存不進去也有貓可以用"); try! fm.setAttributes([.posixPermissions: 0o755], ofItemAtPath: shut.path)
}
