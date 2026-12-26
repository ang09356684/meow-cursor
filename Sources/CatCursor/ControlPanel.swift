import AppKit
import Combine
import SwiftUI

/// 面板在背景時，第一下點擊就要有反應；內容延伸到標題列底下，不留安全區。
final class PanelHost<V: View>: NSHostingView<V> {
    required init(rootView: V) { super.init(rootView: rootView); safeAreaRegions = []; sizingOptions = [] }
    required init?(coder: NSCoder) { fatalError() }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

/// 控制面板視窗與選單列圖示。視窗關掉就整個釋放，不留任何計時器。
final class ControlPanel: NSObject, NSWindowDelegate, NSMenuDelegate {
    private let cats: [Coat], renderer: Renderer, settings: Settings, play: (Mode) -> Void
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private var window: NSWindow?, input: PanelInput?, bag = Set<AnyCancellable>(), faces: [String: (shape: Physique, image: NSImage)] = [:]

    init(cats: [Coat], renderer: Renderer, settings: Settings, play: @escaping (Mode) -> Void) {
        self.cats = cats; self.renderer = renderer; self.settings = settings; self.play = play
        super.init()
        let menu = NSMenu(); menu.delegate = self; item.menu = menu
        if NSApp.mainMenu == nil { NSApp.mainMenu = shortcuts() }
        // 等值寫進去之後再讀
        settings.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] in self?.refreshItem() }.store(in: &bag)
        // 拖體型滑桿時，選單列的貓臉等停下來再重畫
        settings.$physiques.dropFirst().debounce(for: 0.3, scheduler: DispatchQueue.main).sink { [weak self] _ in self?.refreshItem(fresh: true) }.store(in: &bag)
        refreshItem()
    }

    private var cat: Coat { cats.first { $0.id == settings.catID } ?? cats[0] }

    // MARK: 視窗

    func show() {
        if window == nil {
            let stage = PanelStage(coat: settings.dressed(cat)), input = PanelInput()
            stage.asleep = settings.paused
            let view = PanelView(cats: cats, art: PanelArt(renderer: renderer), settings: settings, stage: stage, play: play).environmentObject(input)
            let w = NSWindow(contentRect: CGRect(origin: .zero, size: PanelView.size), styleMask: [.titled, .closable, .miniaturizable, .fullSizeContentView],
                             backing: .buffered, defer: false)
            w.title = "貓滑鼠指標"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true
            w.isReleasedWhenClosed = false; w.delegate = self
            w.contentView = PanelHost(rootView: view)
            w.setContentSize(PanelView.size); w.center()
            input.start(); self.input = input; window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }

    func windowWillClose(_ n: Notification) {
        input?.stop(); input = nil
        window?.contentView = nil; window?.delegate = nil; window = nil
    }

    // MARK: 選單列

    private func face(_ cat: Coat, fresh: Bool = true) -> NSImage? {
        let c = settings.dressed(cat), shape = c.homePhysique
        if let f = faces[c.id], !fresh || f.shape == shape { return f.image }
        // 選單列很小，線條與白邊要粗一點
        guard let im = PanelArt.face(renderer, c, px: 88, tilt: 0, ink: 0.018, border: 0.040) else { return nil }
        let f = NSImage(cgImage: im, size: CGSize(width: 22, height: 22)); faces[c.id] = (shape, f); return f
    }
    private func refreshItem(fresh: Bool = false) {
        guard let b = item.button else { return }
        b.image = face(cat, fresh: fresh); b.appearsDisabled = settings.paused
        let s = settings.paused ? "\(cat.name)休息中" : "\(cat.name)正在當滑鼠指標"
        b.toolTip = s; b.setAccessibilityLabel("貓滑鼠指標，\(s)")
    }
    func menuNeedsUpdate(_ menu: NSMenu) { menu.removeAllItems(); menuItems().forEach(menu.addItem) }
    func menuItems() -> [NSMenuItem] {
        func make(_ title: String, _ sel: Selector, key: String = "") -> NSMenuItem {
            let i = NSMenuItem(title: title, action: sel, keyEquivalent: key); i.target = self; return i
        }
        let list = cats.map { c -> NSMenuItem in
            let i = make(c.name, #selector(pick(_:))); i.representedObject = c.id; i.state = c.id == cat.id ? .on : .off; i.image = face(c); return i
        }
        return list + [.separator(), make(settings.paused ? "讓\(cat.name)繼續" : "暫停，換回原本的指標", #selector(togglePause)),
                       make("打開控制面板…", #selector(open), key: ","), .separator(), make("結束", #selector(quit), key: "q")]
    }
    @objc private func pick(_ i: NSMenuItem) { if let id = i.representedObject as? String { settings.catID = id } }
    @objc private func togglePause() { settings.paused.toggle() }
    @objc private func open() { show() }
    @objc private func quit() { NSApp.terminate(nil) }

    /// 沒有 Dock 圖示的 app 不顯示主選單，但快速鍵要靠它
    private func shortcuts() -> NSMenu {
        let main = NSMenu(), sub = NSMenu(), top = NSMenuItem()
        sub.addItem(withTitle: "關閉視窗", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        sub.addItem(withTitle: "縮到最小", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        sub.addItem(withTitle: "結束", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        top.submenu = sub; main.addItem(top); return main
    }

    // MARK: 截圖

    /// 把面板畫成 PNG，不開視窗。path 是 a/b.png 時輸出 a/b-<貓>.png 與 a/b-<貓>-dark.png，
    /// 體型頁另外輸出第一隻的淺色（a/b-<貓>-shape.png）與第二隻的深色（a/b-<貓>-shape-dark.png）；
    /// path 以 .iconset 結尾時改成輸出 app 圖示（scripts/build.sh 用）。
    static func snapshot(cats: [Coat], renderer: Renderer, to path: String) {
        _ = NSApplication.shared
        MainActor.assumeIsolated {
            if path.hasSuffix(".iconset") { PanelIcon.write(cats: cats, renderer: renderer, to: path); return }
            let url = URL(fileURLWithPath: path), stem = url.deletingPathExtension().path
            try? FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
            let art = PanelArt(renderer: renderer)
            @MainActor func save(_ c: Coat, _ page: PanelPage, dark: Bool, preset: PanelPreset? = nil) {
                let s = Settings(store: nil); s.catID = c.id
                if let p = preset { s.reshape(c, p.physique(on: c.homePhysique)) }
                let out = "\(stem)-\(c.id)\(page == .shape ? "-shape" : "")\(dark ? "-dark" : "").png"
                if let im = image(cats: cats, art: art, settings: s, stage: PanelStage(coat: s.dressed(c)), dark: dark, page: page) { Preview.write(im, out); print(out) }
            }
            for c in cats { for dark in [false, true] { save(c, .actions, dark: dark) } }
            // 套一個體型才看得出滑桿拉開的樣子
            save(cats[0], .shape, dark: false, preset: PanelPreset.all.first)
            save(cats[cats.count > 1 ? 1 : 0], .shape, dark: true, preset: PanelPreset.all.dropFirst().first)
        }
    }
    @MainActor static func image(cats: [Coat], art: PanelArt, settings: Settings, stage: PanelStage, dark: Bool, page: PanelPage = .actions) -> CGImage? {
        let view = PanelView(cats: cats, art: art, settings: settings, stage: stage, play: { _ in }, still: true, page: page)
            .environmentObject(PanelInput()).environment(\.colorScheme, dark ? .dark : .light)
        let r = ImageRenderer(content: view); r.scale = 2; return r.cgImage
    }
}
