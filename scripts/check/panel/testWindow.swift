import AppKit

private func megabytes() -> Double {
    var i = task_vm_info_data_t(), n = mach_msg_type_number_t(MemoryLayout<task_vm_info_data_t>.size / 4)
    _ = withUnsafeMutablePointer(to: &i) { $0.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &n) } }
    return Double(i.phys_footprint) / 1_048_576
}

/// 真的 ControlPanel：選單列選單、開關視窗、記憶體。圖示是假的，視窗看不見
@MainActor func controlPanel() {
    let library = CatLibrary(builtIn: cats, folder: nil), s = Settings(store: nil), panel = ControlPanel(library: library, renderer: renderer, settings: s) { _ in }
    guard let item = FakeItem.last, let menu = item.menu else { ok(false, "選單列圖示沒有選單"); return }
    /// 打開選單，照名稱按下去
    func open() -> [NSMenuItem] { menu.delegate?.menuNeedsUpdate?(menu); return menu.items }
    func pick(_ name: String) { let m = open(); if let i = m.firstIndex(where: { $0.title == name }) { menu.performActionForItem(at: i); pump(0.1) } else { ok(false, "選單沒有「\(name)」") } }
    func faces() -> [String: NSImage] { Dictionary(open().filter { $0.submenu == nil }.compactMap { i in i.image.map { (i.title, $0) } }, uniquingKeysWith: { a, _ in a }) }
    func windows() -> [NSWindow] { app.windows.filter { $0.title == "Meow Cursor" && $0.isVisible } }

    // 選單
    ok(open().filter { !$0.isSeparatorItem }.map(\.title) == cats.map(\.name) + ["暫停，換回原本的指標", "打開控制面板…", "開機自動啟動", "語言", "結束"] && item.fake.image != nil, "選單的項目，圖示有貓臉")
    let icon = item.fake.image; pick("橘子"); ok(s.catID == "juzi" && open().first { $0.state == .on }?.title == "橘子" && item.fake.image !== icon, "從選單換橘子，圖示跟著換")
    pick("暫停，換回原本的指標"); ok(s.paused && item.fake.appearsDisabled && item.fake.toolTip?.contains("橘子") == true, "從選單暫停，圖示變淡")
    pick("讓橘子繼續"); ok(!s.paused && !item.fake.appearsDisabled, "從選單繼續"); pick("墨墨")
    let a = faces(), c = try! library.add(calico, name: "麻糬"); wait { faces()["麻糬"] != nil }; let n = faces(); ok(n["麻糬"] != nil && n.count == a.count + 1, "新增後選單馬上有麻糬")
    s.paint(c, "eye", "#0000FF"); pump(0.5); let d = faces(); ok(d["麻糬"] !== n["麻糬"] && d["墨墨"] === n["墨墨"], "改眼睛後只重畫麻糬的臉")
    s.flip(c, c.groups[0]); pump(0.5); ok(faces()["麻糬"] !== d["麻糬"], "關掉花色後重畫")
    try! library.rename(c.id, to: "阿花"); pump(0.1); ok(faces()["阿花"] != nil && faces()["麻糬"] == nil, "改名後選單跟著改")
    try! library.remove(c.id); s.forget(c.id); pump(0.1); ok(faces()["阿花"] == nil, "刪除後選單拿掉")
    let keys = app.mainMenu?.items.compactMap(\.submenu).flatMap(\.items).map(\.keyEquivalent) ?? []; ok(Set("wmqzxcva".map(String.init)).isSubset(of: keys), "⌘W ⌘M ⌘Q ⌘Z ⌘X ⌘C ⌘V ⌘A 都有")

    // 視窗
    weak var gone: CatStageView?; var draws = false
    autoreleasepool {
        pick("打開控制面板…"); guard let w = windows().first, let v = find(w.contentView!, CatStageView.self) else { ok(false, "從選單打開面板"); return }
        ok(w.contentView!.frame.size == PanelView.size, "從選單打開面板 \(w.contentView!.frame.size)"); gone = v
        draws = wait(3) { v.frames > 5 }; if draws { ok(true, "打開就在畫") } else if w.occlusionState.contains(.visible) { ok(false, "打開了，大貓卻沒有在畫") } else { skip("打開就在畫：螢幕鎖住或睡著了") }
        panel.show(); ok(windows().count == 1, "再開一次還是同一個視窗"); w.performClose(nil)
    }
    ok(wait(3) { gone == nil } && windows().isEmpty, "關窗後整個釋放")

    // 拉大小
    let big = CGSize(width: PanelView.size.width + 200, height: PanelView.size.height + 60)
    autoreleasepool {
        panel.show(); guard let w = windows().first else { ok(false, "打不開面板"); return }
        ok(w.styleMask.contains(.resizable) && w.contentMinSize == PanelView.size && !w.collectionBehavior.contains(.fullScreenPrimary), "視窗可以拉，不會比原本小")
        w.setContentSize(big); wait { find(w.contentView!, CatStageView.self) != nil }; pump(0.2); let side = find(w.contentView!, CatStageView.self)?.bounds.width ?? 0
        ok(w.contentView!.frame.size == big && abs(side - 452) < 1, "拉高時大貓跟著變大 \(side)"); w.performClose(nil)
    }
    pump(0.1)
    autoreleasepool { panel.show(); let now = windows().first?.contentView?.frame.size ?? .zero; ok(now == big, "再打開還是上次的大小 \(now)"); windows().first?.setContentSize(PanelView.size); windows().first?.performClose(nil) }
    let box = UserDefaults(suiteName: "panel-size-check")!; Settings(store: box).panelSize = big; ok(Settings(store: box).panelSize == big, "大小存得起來"); box.set(["x", 3], forKey: "panelSize"); ok(Settings(store: box).panelSize == nil, "存的大小壞掉就用原本的")
    box.removePersistentDomain(forName: "panel-size-check"); pump(0.1)
    var good = 0
    for _ in 0..<8 { autoreleasepool { panel.show(); guard let w = windows().first else { return }
        // 剛打開時內容還沒排好，要等一下才找得到大貓
        if wait(8, { find(w.contentView!, CatStageView.self).map { !draws || $0.frames > 0 } ?? false }) { good += 1 }; w.performClose(nil) }; pump(0.1) }
    ok(good == 8 && windows().isEmpty, "關掉再開 8 次，成功 \(good) 次")

    // 記憶體
    for t in CoatTemplates.all { _ = try! library.add(t, name: "") }; panel.show(); pump(0.8); let m = megabytes()
    for k in library.cats { s.catID = k.id; pump(0.25) }; let grew = megabytes() - m; windows().first?.performClose(nil); pump(0.3)
    // 一套貼圖約 50 MB，正常約 100；都沒放掉會超過 1000
    ok(grew < 300, String(format: "逛完 %d 隻貓多用 %.0f MB，上限 300", library.cats.count, grew))
}
