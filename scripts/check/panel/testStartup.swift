import AppKit

/// 開機自動啟動：第一次自動登記、使用者關掉就不再打開、系統不允許時會講。登入項目是假的，不會動到這台電腦
@MainActor func startingUp() {
    /// 假的系統清單。allowed 是系統准不准改
    final class List { var on = false, allowed = true, asked: [Bool] = []
        func item(installed: Bool = true, misplaced: Bool = false) -> LoginItem {
            LoginItem(isOn: { self.on }, set: { self.asked.append($0); if self.allowed { self.on = $0 } else { throw CocoaError(.featureUnsupported) } }, installed: installed, misplaced: misplaced)
        }
    }
    func boot(_ l: List, _ m: Memo, installed: Bool = true) -> Startup { let s = Startup(l.item(installed: installed)); s.begin(m); pump(0.1); return s }

    // 自動登記
    let l = List(), m = Memo(), a = boot(l, m)
    ok(a.on && l.asked == [true], "第一次打開就登記")
    ok(boot(l, m).on && l.asked == [true], "下次打開不重複登記")
    l.on = false; ok(!boot(l, m).on && l.asked == [true], "在系統設定移除後，再打開也不會自己加回去")
    let b = boot(l, m); b.set(true); ok(b.on && l.on && b.trouble == nil, "自己打開開關就加回去")
    b.set(false); pump(0.1); ok(!b.on && !l.on && !boot(l, m).on, "用開關關掉，下次打開還是關的")
    l.on = true; b.refresh(); ok(b.on, "在系統設定加回來，開關會跟著變")
    let dev = List(), n = Memo(), c = boot(dev, n, installed: false)
    ok(!c.on && dev.asked.isEmpty && !n.bool(forKey: Startup.askedKey), "不在「應用程式」裡的不會自己登記"); c.set(true); ok(c.on && dev.on, "但是開關可以用")
    let moved = Startup(dev.item()); moved.begin(n); ok(n.bool(forKey: Startup.askedKey) && moved.on, "移到「應用程式」後打開就登記")

    // 改不成功
    let no = List(); no.allowed = false; let d = boot(no, Memo()); ok(!d.on && d.trouble == nil, "自動登記不成功時不打擾人")
    d.set(true); ok(!d.on && d.trouble == .refused, "系統不允許：開關彈回來，說明原因")
    no.on = true; d.refresh(); pump(0.1); d.set(false); ok(d.on && d.trouble == .refused, "關不掉也會說明")
    let lost = List(), e = Startup(lost.item(misplaced: true)); e.set(true); pump(0.1); ok(!e.on && e.trouble == .misplaced && lost.asked.isEmpty, "還在下載資料夾時，請他先移到「應用程式」")

    // 選單和面板
    let list = List(), up = Startup(list.item()), panel = ControlPanel(library: CatLibrary(builtIn: cats, folder: nil), renderer: renderer, settings: Settings(store: nil), startup: up) { _ in }
    let menu = FakeItem.last!.menu!
    func row() -> NSMenuItem? { menu.items.first { $0.title == "開機自動啟動" } }
    func open() { menu.delegate?.menuNeedsUpdate?(menu) }
    func windows() -> [NSWindow] { app.windows.filter { $0.title == "Meow Cursor" && $0.isVisible } }
    open(); ok(row()?.state == .off, "選單有這一項，沒登記時沒有打勾")
    menu.performActionForItem(at: menu.items.firstIndex { $0.title == "開機自動啟動" }!); ok(list.on && row()?.state == .on, "從選單打開，打勾")
    list.on = false; open(); ok(row()?.state == .off, "選單打開後問到系統已經移除，勾會拿掉"); ok(windows().isEmpty, "成功時不會跳出面板")
    list.allowed = false; menu.performActionForItem(at: menu.items.firstIndex { $0.title == "開機自動啟動" }!)
    ok(windows().count == 1 && up.trouble == .refused, "從選單改不成功，打開面板說明"); windows().first?.performClose(nil); pump(0.1); withExtendedLifetime(panel) {}

    let f = List(), g = Startup(f.item()), bench = Bench(CatLibrary(builtIn: cats, folder: nil), startup: g), name = "開機自動啟動"
    ok(bench[name]?.value == "0", "面板的開關照系統的狀態，現在是關"); bench.tap(name); ok(f.on && bench[name]?.value == "1", "按一下就打開")
    f.allowed = false; bench.tap(name); ok(bench[name]?.value == "1" && bench.says("登入項目"), "改不成功時，開關彈回來，下面有說明")
    bench.straight("開機自動啟動的說明"); bench.tap("知道了"); ok(!bench.says("登入項目") && g.trouble == nil, "說明可以關掉")
    f.allowed = true; bench.tap(name); ok(!f.on && bench[name]?.value == "0", "再按一下就關掉"); bench.close()
}
