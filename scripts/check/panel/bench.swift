import AppKit
import Combine
import SwiftUI

// 面板測試的共用工具：看不見的視窗、照名稱找按鈕、假的選單列圖示與垃圾桶。

/// 還沒成立時最多再等 2 秒：機器忙的時候只會慢，不會誤判
func ok(_ b: @autoclosure () -> Bool, _ s: @autoclosure () -> String) { let good = wait(2, b); print(good ? "OK" : "NG", s()) }
/// 這台機器現在測不了，不算通過也不算沒過
func skip(_ s: String) { print("略過", s) }

let app = NSApplication.shared
private var arrived = 0, sent = 0
/// 處理事件 s 秒，至少轉 5 圈
func pump(_ s: Double) {
    let end = Date().addingTimeInterval(s); var turns = 0
    repeat {
        if let e = app.nextEvent(matching: .any, until: Date().addingTimeInterval(0.004), inMode: .default, dequeue: true) {
            if e.type == .applicationDefined, e.subtype.rawValue == 77 { arrived = e.data1 } else { app.sendEvent(e) }
        }
        CATransaction.flush(); turns += 1
    } while Date() < end || turns < 5
}
/// 等到前面送出的事件都處理完
func flush() {
    sent += 1; let n = sent
    app.postEvent(NSEvent.otherEvent(with: .applicationDefined, location: .zero, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: 0, context: nil, subtype: 77, data1: n, data2: 0)!, atStart: false)
    wait(5) { arrived >= n }; pump(0.02)
}
/// 等到條件成立，最多 s 秒
@discardableResult func wait(_ s: Double = 2, _ f: () -> Bool) -> Bool {
    let end = Date().addingTimeInterval(s)
    while !f() { if Date() > end { return false }; pump(0.02) }
    return true
}
func find<T: NSView>(_ v: NSView, _ t: T.Type) -> T? { if let x = v as? T { return x }; for s in v.subviews { if let x = find(s, t) { return x } }; return nil }

// MARK: 不打擾使用者

extension NSWindow {
    /// 看不見、不擋滑鼠、不進 Mission Control
    func hush() { alphaValue = 0; ignoresMouseEvents = true; collectionBehavior = [.stationary, .ignoresCycle, .canJoinAllSpaces] }
    @objc func quietFront(_ s: Any?) { hush(); orderFrontRegardless() }
}
extension NSApplication { @objc func quietActivate(_ force: Bool) {} }
/// 不放進選單列的假圖示
final class FakeItem: NSStatusItem {
    static var last: FakeItem?
    let fake = NSStatusBarButton(frame: CGRect(x: 0, y: 0, width: 22, height: 22)); private var list: NSMenu?
    override var button: NSStatusBarButton? { fake }
    override var menu: NSMenu? { get { list } set { list = newValue } }
}
extension NSStatusBar { @objc func quietItem(_ l: CGFloat) -> NSStatusItem { let i = FakeItem(); FakeItem.last = i; return i } }
/// 不真的跳出選單，只記下來
extension NSMenu {
    static var popped: NSMenu?
    @objc func quietPop(_ i: NSMenuItem?, at p: NSPoint, in v: NSView?) -> Bool { NSMenu.popped = self; return true }
}
/// 這次測試的暫存資料夾，由 panel.sh 建立並清掉
let temp = URL(fileURLWithPath: CommandLine.arguments[4])
/// 刪掉的檔案移到這裡，不丟進真的垃圾桶
let bin = temp.appendingPathComponent("bin-\(getpid())")
var trashed: [String] = []
extension FileManager {
    @objc func quietTrash(_ url: NSURL, _ result: AutoreleasingUnsafeMutablePointer<NSURL?>?) throws {
        try moveItem(at: url as URL, to: bin.appendingPathComponent(url.lastPathComponent!)); trashed.append(url.lastPathComponent!)
    }
}
private func swap(_ c: AnyClass, _ a: Selector, _ b: Selector) {
    guard let x = class_getInstanceMethod(c, a), let y = class_getInstanceMethod(c, b) else { ok(false, "換不掉 \(a)，為了不打擾使用者，不繼續"); exit(2) }
    method_exchangeImplementations(x, y)
}
func quiet() {
    // 家目錄要先被 panel.sh 換成暫存資料夾，才不會碰到使用者的貓和設定
    guard let f = CatLibrary.userFolder, f.resolvingSymlinksInPath().path.hasPrefix(temp.resolvingSymlinksInPath().path + "/") else { ok(false, "家目錄不是暫存資料夾，不繼續。請用 scripts/check/panel.sh 執行"); exit(2) }
    app.setActivationPolicy(.prohibited)
    // SwiftUI 平常不建輔助功能樹，這樣才會建；只影響這個程式自己
    app.perform(NSSelectorFromString("accessibilitySetValue:forAttribute:"), with: true, with: "AXEnhancedUserInterface")
    swap(NSWindow.self, #selector(NSWindow.makeKeyAndOrderFront(_:)), #selector(NSWindow.quietFront(_:)))
    swap(NSApplication.self, NSSelectorFromString("activateIgnoringOtherApps:"), #selector(NSApplication.quietActivate(_:)))
    swap(NSStatusBar.self, #selector(NSStatusBar.statusItem(withLength:)), #selector(NSStatusBar.quietItem(_:)))
    swap(NSMenu.self, #selector(NSMenu.popUp(positioning:at:in:)), #selector(NSMenu.quietPop(_:at:in:)))
    swap(FileManager.self, NSSelectorFromString("trashItemAtURL:resultingItemURL:error:"), #selector(FileManager.quietTrash(_:_:)))
    try! FileManager.default.createDirectory(at: bin, withIntermediateDirectories: true)
}
/// 畫面上有沒有這個程式看得見的視窗（含選單列圖示），以及有沒有搶到焦點
var seen = Set<String>()
func watch() {
    let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
    for w in list where w[kCGWindowOwnerPID as String] as? Int32 == getpid() && (w[kCGWindowAlpha as String] as? Double ?? 1) > 0 { seen.insert("看得見的視窗 \(w[kCGWindowBounds as String] ?? "")") }
    if app.isActive || NSWorkspace.shared.frontmostApplication?.processIdentifier == getpid() { seen.insert("搶到焦點") }
}
let watcher = Timer(timeInterval: 0.1, repeats: true) { _ in watch() }

// MARK: 面板

/// 看不見的視窗裡放一個真的面板，送合成的滑鼠與鍵盤事件
final class Bench {
    let library: CatLibrary, settings = Settings(store: nil), stage: PanelStage, input = PanelInput(), w: NSWindow
    private(set) var host: PanelHost<AnyView>!
    /// 桌面那隻收到要做的動作
    var played: [Mode] = []

    init(_ library: CatLibrary, page: PanelPage = .actions, draft: CatDraft? = nil, startup: Startup = Startup()) {
        self.library = library; settings.catID = library.cats[0].id; stage = PanelStage(coat: draft?.coat.borrowed("panel-draft") ?? library.cats[0])
        w = NSWindow(contentRect: CGRect(origin: .zero, size: PanelView.size), styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        let v = PanelView(library: library, art: PanelArt(renderer: renderer), settings: settings, stage: stage, startup: startup, play: { [unowned self] in played.append($0) }, page: page, draft: draft)
        host = PanelHost(rootView: AnyView(v.environmentObject(input)))
        w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden; w.isReleasedWhenClosed = false
        w.contentView = host; w.setContentSize(PanelView.size); input.start()
        w.hush(); w.level = .init(rawValue: -1); w.orderBack(nil); wait { !parts.isEmpty }; pump(0.2)
    }
    func close() { w.orderOut(nil); w.contentView = nil; input.stop(); pump(0.05) }
    /// 預覽往前走，不靠螢幕更新
    func run(_ s: Float) { for _ in 0..<Int(s * 60) { stage.step(1 / 60) } }

    // MARK: 照名稱找

    /// 照輔助功能的名稱找控制項。版面移動時測試不用改；名稱不見了 VoiceOver 也念不到，本來就該失敗
    struct Part { let label: String, value: String, frame: CGRect, focused: Bool, enabled: Bool }
    var parts: [Part] {
        var out: [Part] = []
        // SwiftUI 的節點沒有正式宣告符合 NSAccessibilityProtocol，所以用名稱讀
        func read(_ o: NSObject, _ k: String) -> Any? { o.responds(to: NSSelectorFromString(k)) ? o.value(forKey: k) : nil }
        func walk(_ o: NSObject, _ depth: Int) {
            let f = w.convertFromScreen((read(o, "accessibilityFrame") as? NSValue)?.rectValue ?? .zero), v = read(o, "accessibilityValue")
            let p = Part(label: read(o, "accessibilityLabel") as? String ?? "",
                         value: v as? String ?? (v as? NSNumber)?.stringValue ?? read(o, "accessibilityValueDescription") as? String ?? "",
                         frame: CGRect(x: f.minX, y: PanelView.size.height - f.maxY, width: f.width, height: f.height),
                         focused: o.responds(to: NSSelectorFromString("isAccessibilityFocused")) && o.value(forKey: "accessibilityFocused") as? Bool == true,
                         enabled: !o.responds(to: NSSelectorFromString("isAccessibilityEnabled")) || o.value(forKey: "accessibilityEnabled") as? Bool != false)
            if depth > 0, !p.label.isEmpty || !p.value.isEmpty { out.append(p) }
            if depth < 40 { for case let c as NSObject in read(o, "accessibilityChildren") as? [Any] ?? [] { walk(c, depth + 1) } }
        }
        walk(host, 0); return out
    }
    /// 名稱相同，或名稱後面接著說明（「特效、愛心…」）。連接的符號由系統照語言決定
    subscript(name: String) -> Part? { let all = parts; return all.first { $0.label == name } ?? all.first { p in ["、", "，", ","].contains { p.label.hasPrefix(name + $0) } } }
    func has(_ name: String) -> Bool { self[name] != nil }
    /// 畫面上有沒有這段字
    func says(_ s: String) -> Bool { parts.contains { $0.value.contains(s) || $0.label.contains(s) } }

    // MARK: 滑鼠

    func post(_ t: NSEvent.EventType, _ p: CGPoint, clicks: Int = 1) {
        app.postEvent(NSEvent.mouseEvent(with: t, location: CGPoint(x: p.x, y: PanelView.size.height - p.y), modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
                                         windowNumber: w.windowNumber, context: nil, eventNumber: 0, clickCount: clicks, pressure: 1)!, atStart: false)
    }
    /// 按下和放開一起送：輸入框會自己等到放開為止
    func tap(at p: CGPoint, clicks: Int = 1) { post(.leftMouseDown, p, clicks: clicks); post(.leftMouseUp, p, clicks: clicks); flush(); pump(0.08) }
    func move(_ t: NSEvent.EventType, _ p: CGPoint) { post(t, p); flush() }
    func tap(_ name: String, clicks: Int = 1) {
        guard let p = self[name] else { ok(false, "找不到「\(name)」"); return }
        tap(at: CGPoint(x: p.frame.midX, y: p.frame.midY), clicks: clicks)
    }

    /// 滑桿上的位置，0 是最左、1 是最右。左右各留 14，顏色滑桿的左邊還有 44 寬的名稱
    func spot(_ name: String, _ k: CGFloat, title: CGFloat = 0) -> CGPoint {
        guard let f = self[name]?.frame else { ok(false, "找不到滑桿「\(name)」"); return .zero }
        return CGPoint(x: f.minX + title + 14 + (f.width - title - 28) * k, y: f.midY)
    }
    func slide(_ name: String, to k: CGFloat, clicks: Int = 1) { tap(at: spot(name, k), clicks: clicks) }

    // MARK: 鍵盤

    func key(_ code: UInt16, _ s: String) {
        for t in [NSEvent.EventType.keyDown, .keyUp] {
            app.postEvent(NSEvent.keyEvent(with: t, location: .zero, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: w.windowNumber,
                                           context: nil, characters: s, charactersIgnoringModifiers: s, isARepeat: false, keyCode: code)!, atStart: false)
        }
        flush()
    }
    func space() { key(49, " ") }
    func right() { key(124, "\u{F703}") }
    /// 用 Tab 走完一整圈，每停一站就做 f。回傳走過的名稱。滑桿不會回報焦點，名稱是 nil
    @discardableResult func tour(_ f: (String?) -> Void) -> [String] {
        w.makeFirstResponder(host); w.makeKey(); var been: [String] = [], last: String?
        func focus() -> String? { parts.first(where: \.focused)?.label }
        for _ in 0..<80 {
            key(48, "\t"); wait(0.2) { focus() != last }; last = focus()
            guard let n = last else { f(nil); continue }
            if n == been.first { break }
            if !been.contains(n) { been.append(n); f(n) }
        }
        return been
    }

    // MARK: 打字

    var field: NSTextView? { w.firstResponder as? NSTextView }
    /// 直接放進輸入框，不經過輸入法，才不會在使用者畫面跳出選字窗
    @discardableResult func type(_ s: String) -> Bool {
        guard let e = field else { return false }
        e.selectAll(nil); e.insertText(s, replacementRange: e.selectedRange()); pump(0.1); return true
    }
    func command(_ s: Selector) { field?.doCommand(by: s); pump(0.15) }

    // MARK: 版面

    /// 內容太寬會把整個面板推歪：右邊的紙固定 568 寬，分界要剛好在那裡。推歪時把畫面存到 .build/check
    func straight(_ name: String) {
        host.layoutSubtreeIfNeeded()
        let r = host.bitmapImageRepForCachingDisplay(in: host.bounds)!; host.cacheDisplay(in: host.bounds, to: r)
        let k = r.pixelsWide / Int(PanelView.size.width)
        func at(_ x: Int, _ y: Int) -> [Int] { let c = r.colorAt(x: x * k, y: y * k)!; return [c.redComponent, c.greenComponent, c.blueComponent].map { Int($0 * 255) } }
        let edge = Int(PanelView.size.width), paper = edge - 568 + 5, knit = edge - 568 - 4
        let good = at(paper, 8) == at(edge - 5, 8) && at(paper, 712) == at(edge - 5, 712) && at(knit, 8) != at(paper, 8)
        if !good { Preview.write(r.cgImage!, ".build/check/panel-\(name).png") }
        ok(good, "\(name)：版面沒有被推歪")
    }
}

/// 三花，花色最多種、三個顏色都有
let calico = CoatTemplates.all.first { $0.id == "calico" }!
/// 全部參數一起到最小、最大
func extreme(_ pick: (ClosedRange<Float>) -> Float) -> Physique { var p = Physique(); for f in Physique.fields { p[keyPath: f.path] = pick(f.range) }; return p }
let smallest = extreme(\.lowerBound), largest = extreme(\.upperBound)
let actions = PanelMotion.rows.flatMap(\.actions)
