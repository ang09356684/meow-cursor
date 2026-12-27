import AppKit
import Combine
import SwiftUI

/// 面板在背景時，第一下點擊就要有反應；內容延伸到標題列底下，不留安全區。
final class PanelHost<V: View>: NSHostingView<V> {
    required init(rootView: V) { super.init(rootView: rootView); safeAreaRegions = []; sizingOptions = [] }
    required init?(coder: NSCoder) { fatalError() }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

/// 語言選單，選單列和面板共用
final class LanguageMenu: NSMenu {
    private let settings: Settings
    init(_ settings: Settings) {
        self.settings = settings; super.init(title: tr("language"))
        add(tr("language.system", Language.system.name), nil); addItem(.separator())
        for l in Language.allCases { add(l.name, l) }
    }
    required init(coder: NSCoder) { fatalError() }
    private func add(_ title: String, _ l: Language?) {
        let i = addItem(withTitle: title, action: #selector(pick(_:)), keyEquivalent: "")
        i.target = self; i.representedObject = l?.rawValue; i.state = settings.language == l ? .on : .off
    }
    @objc private func pick(_ i: NSMenuItem) { settings.language = (i.representedObject as? String).flatMap(Language.init) }
}

/// 控制面板視窗與選單列圖示。視窗關掉就整個釋放，不留任何計時器。
final class ControlPanel: NSObject, NSWindowDelegate, NSMenuDelegate {
    private let library: CatLibrary, renderer: Renderer, settings: Settings, startup: Startup, play: (Mode) -> Void
    private var cats: [Coat] { library.cats }
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private weak var stage: PanelStage?
    private var window: NSWindow?, input: PanelInput?, bag = Set<AnyCancellable>(), faces: [String: (style: Coat.Style, image: NSImage)] = [:]

    init(library: CatLibrary, renderer: Renderer, settings: Settings, startup: Startup = Startup(), play: @escaping (Mode) -> Void) {
        self.library = library; self.renderer = renderer; self.settings = settings; self.startup = startup; self.play = play
        super.init()
        let menu = NSMenu(); menu.delegate = self; item.menu = menu
        if NSApp.mainMenu == nil { NSApp.mainMenu = shortcuts() }
        settings.$language.dropFirst().removeDuplicates().receive(on: DispatchQueue.main).sink { [weak self] _ in
            guard let self else { return }
            NSApp.mainMenu = shortcuts(); window?.title = tr("app.name")
        }.store(in: &bag)
        // 等值寫進去之後再讀
        settings.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] in self?.refreshItem() }.store(in: &bag)
        // 拖滑桿時，選單列的貓臉等停下來再重畫
        settings.$physiques.map { _ in }.merge(with: settings.$coatEdits.map { _ in }).dropFirst(2)
            .debounce(for: 0.3, scheduler: DispatchQueue.main).sink { [weak self] in self?.refreshItem(fresh: true) }.store(in: &bag)
        library.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] in
            guard let self else { return }
            faces = faces.filter { self.library[$0.key] != nil }; refreshItem(fresh: true)
        }.store(in: &bag)
        // 選單打開後才問到系統的狀態，要改到已經打開的選單上
        startup.$on.receive(on: DispatchQueue.main).sink { [weak self] on in
            self?.item.menu?.items.first { $0.action == #selector(ControlPanel.toggleStartup) }?.state = on ? .on : .off
        }.store(in: &bag)
        // 從選單改不成功時沒有地方講，打開面板說明
        startup.$trouble.compactMap { $0 }.receive(on: DispatchQueue.main).sink { [weak self] _ in self?.show() }.store(in: &bag)
        // 一套貼圖約 50 MB，換貓後舊的那隻不用留著
        settings.$catID.removeDuplicates().dropFirst().receive(on: DispatchQueue.main).sink { [weak self] _ in self?.renderer.forgetCoats() }.store(in: &bag)
        refreshItem()
    }

    private var cat: Coat { library[settings.catID] ?? cats[0] }

    // MARK: 視窗

    func show() {
        if window == nil {
            // 第一次打開直接進引導，先幫他選好一種
            let first = library.starter.map { _ in CatDraft(template: CatLibrary.firstPick.id) }
            let stage = PanelStage(coat: first?.coat.borrowed("panel-draft") ?? settings.dressed(cat)), input = PanelInput()
            stage.asleep = settings.paused; self.stage = stage
            let view = PanelView(library: library, art: PanelArt(renderer: renderer), settings: settings, stage: stage, startup: startup, play: play, draft: first).environmentObject(input)
            let w = NSWindow(contentRect: CGRect(origin: .zero, size: PanelView.size), styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
                             backing: .buffered, defer: false)
            w.title = tr("app.name"); w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true
            w.isReleasedWhenClosed = false; w.delegate = self
            w.contentView = PanelHost(rootView: view)
            // 綠色按鈕是放到最大，不進全螢幕
            w.collectionBehavior = .fullScreenNone; w.contentMinSize = PanelView.size; w.contentMaxSize = PanelView.largest
            let most = (w.screen ?? .main)?.visibleFrame.size ?? PanelView.largest, last = settings.panelSize ?? PanelView.size
            func fit(_ v: CGFloat, _ k: KeyPath<CGSize, CGFloat>) -> CGFloat { max(PanelView.size[keyPath: k], min(v, most[keyPath: k], PanelView.largest[keyPath: k])) }
            w.setContentSize(CGSize(width: fit(last.width, \.width), height: fit(last.height, \.height))); w.center()
            input.start(); self.input = input; window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }

    /// 螢幕上這一點是不是正在畫花紋的畫布
    func painting(at p: CGPoint) -> Bool { stage?.canvas?.covers(p) ?? false }

    /// 在 Finder 連按兩下貓咪檔
    func take(_ files: [URL]) { show(); input?.files = files }

    func windowDidBecomeKey(_ n: Notification) { startup.refresh() }
    func windowDidResize(_ n: Notification) { if let v = window?.contentView { settings.panelSize = v.frame.size } }
    func windowWillClose(_ n: Notification) {
        input?.stop(); input = nil
        window?.contentView = nil; window?.delegate = nil; window = nil
        renderer.forgetCoats()   // 縮圖用過的貼圖一起放掉，桌面那隻下一幀會重畫
    }

    // MARK: 選單列

    private func face(_ cat: Coat, fresh: Bool = true) -> NSImage? {
        let c = settings.dressed(cat), style = c.style
        if let f = faces[c.id], !fresh || f.style == style { return f.image }
        // 選單列很小，線條與白邊要粗一點
        guard let im = PanelArt.face(renderer, c.id == self.cat.id ? c : c.borrowed(), px: 88, tilt: 0, ink: 0.018, border: 0.040) else { return nil }
        let f = NSImage(cgImage: im, size: CGSize(width: 22, height: 22)); faces[c.id] = (style, f); return f
    }
    private func refreshItem(fresh: Bool = false) {
        guard let b = item.button else { return }
        b.image = face(cat, fresh: fresh); b.appearsDisabled = settings.paused
        let s = tr(settings.paused ? "status.resting" : "status.working", cat.name)
        b.toolTip = s; b.setAccessibilityLabel(tr("pair", tr("app.name"), s))
    }
    func menuNeedsUpdate(_ menu: NSMenu) { menu.removeAllItems(); menuItems().forEach(menu.addItem); startup.refresh() }
    func menuItems() -> [NSMenuItem] {
        func make(_ title: String, _ sel: Selector, key: String = "") -> NSMenuItem {
            let i = NSMenuItem(title: title, action: sel, keyEquivalent: key); i.target = self; return i
        }
        let list = cats.map { c -> NSMenuItem in
            let i = make(c.name, #selector(pick(_:))); i.representedObject = c.id; i.state = c.id == cat.id ? .on : .off; i.image = face(c); return i
        }
        let auto = make(tr("startup"), #selector(toggleStartup)); auto.state = startup.on ? .on : .off
        // 地球圖示：看不懂現在的語言也找得到
        let lang = NSMenuItem(title: tr("language"), action: nil, keyEquivalent: "")
        lang.submenu = LanguageMenu(settings); lang.image = NSImage(systemSymbolName: "globe", accessibilityDescription: nil)
        return list + [.separator(), make(settings.paused ? tr("menu.resume", cat.name) : tr("menu.pause"), #selector(togglePause)),
                       make(tr("menu.panel"), #selector(open), key: ","), auto, lang, .separator(), make(tr("menu.quit"), #selector(quit), key: "q")]
    }
    @objc private func pick(_ i: NSMenuItem) { if let id = i.representedObject as? String { settings.catID = id } }
    @objc private func togglePause() { settings.paused.toggle() }
    @objc private func toggleStartup() { startup.set(!startup.on) }
    @objc private func open() { show() }
    @objc private func quit() { NSApp.terminate(nil) }

    /// 沒有 Dock 圖示的 app 不顯示主選單，但快速鍵要靠它
    private func shortcuts() -> NSMenu {
        let main = NSMenu(), sub = NSMenu(), top = NSMenuItem()
        sub.addItem(withTitle: tr("menu.close"), action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        sub.addItem(withTitle: tr("menu.minimize"), action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        sub.addItem(withTitle: tr("menu.quit"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        top.submenu = sub; main.addItem(top)
        // 輸入框要有「編輯」選單，⌘C、⌘V 才有作用
        let edit = NSMenu(), editTop = NSMenuItem()
        for (name, action, key) in [("undo", Selector(("undo:")), "z"), ("cut", #selector(NSText.cut(_:)), "x"), ("copy", #selector(NSText.copy(_:)), "c"),
                                     ("paste", #selector(NSText.paste(_:)), "v"), ("selectAll", #selector(NSText.selectAll(_:)), "a")] {
            edit.addItem(withTitle: tr("edit.\(name)"), action: action, keyEquivalent: key)
        }
        editTop.submenu = edit; main.addItem(editTop); return main
    }

    // MARK: 截圖

    /// 把面板畫成 PNG，不開視窗。path 是 a/b.png 時輸出：
    /// a/b-<貓>.png 與 -dark（動作頁）、第一隻的 -shape 與第二隻的 -shape-dark（體型頁）、第一隻的 -coat 與 -coat-dark（毛色頁）、
    /// a/b-new.png 與 -dark（選毛色）、a/b-welcome.png 與 -dark（第一次打開的引導）、a/b-calico-coat.png 與 -dark（新增的三花，改過顏色並關掉一塊）、
    /// a/b-paint.png 與 -dark（畫花紋）、a/b-paint-head.png 與 -dark（拉近看頭）、a/b-zoom.png（放大）。
    /// path 以 .iconset 結尾時改成輸出 app 圖示（scripts/build.sh 用）。
    static func snapshot(cats: [Coat], renderer: Renderer, to path: String) {
        _ = NSApplication.shared
        MainActor.assumeIsolated {
            if path.hasSuffix(".iconset") { PanelIcon.write(cats: cats, renderer: renderer, to: path); return }
            let url = URL(fileURLWithPath: path), stem = url.deletingPathExtension().path
            try? FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
            let art = PanelArt(renderer: renderer), library = CatLibrary(builtIn: cats, folder: nil)
            @MainActor func save(_ c: Coat, _ page: PanelPage, _ name: String, dark: Bool, draft: CatDraft? = nil, _ change: (Settings) -> Void = { _ in }) {
                let s = Settings(store: nil); s.catID = c.id; change(s)
                let out = "\(stem)-\(name)\(dark ? "-dark" : "").png", stage = PanelStage(coat: draft.map { $0.coat.borrowed("panel-draft") } ?? s.dressed(c))
                if let im = image(library: library, art: art, settings: s, stage: stage, dark: dark, page: page, draft: draft) { Preview.write(im, out); print(out) }
            }
            for c in cats { for dark in [false, true] { save(c, .actions, c.id, dark: dark) } }
            // 套一個體型才看得出滑桿拉開的樣子
            let first = cats[0], second = cats[cats.count > 1 ? 1 : 0]
            save(first, .shape, "\(first.id)-shape", dark: false) { $0.reshape(first, PanelPreset.all[0].physique(on: first.homePhysique)) }
            save(second, .shape, "\(second.id)-shape", dark: true) { $0.reshape(second, PanelPreset.all[1].physique(on: second.homePhysique)) }
            for dark in [false, true] { save(first, .coat, "\(first.id)-coat", dark: dark) }
            for dark in [false, true] { save(first, .actions, "new", dark: dark, draft: CatDraft(template: "calico")) }
            let new = CatLibrary(builtIn: [], folder: nil), s = Settings(store: nil), pick = CatDraft(template: CatLibrary.firstPick.id)
            for dark in [false, true] {
                let out = "\(stem)-welcome\(dark ? "-dark" : "").png"
                if let im = image(library: new, art: art, settings: s, stage: PanelStage(coat: pick.coat.borrowed("panel-draft")), dark: dark, draft: pick) { Preview.write(im, out); print(out) }
            }
            guard let calico = try? library.add(CatLibrary.firstPick, name: "麻糬") else { return }
            for dark in [false, true] {
                save(calico, .coat, "calico-coat", dark: dark) { $0.paint(calico, "orange", "#B4682B"); $0.flip(calico, calico.groups[0]) }
            }
            guard let white = CoatTemplates.all.first(where: { $0.id == "white" }), let plain = try? library.add(white, name: "麻糬") else { return }
            for (name, swatch) in [("eyes", "eye"), ("collar", "collar")] {
                let s = Settings(store: nil); s.catID = plain.id
                if swatch == "eye" { s.paint(plain, "eyeR", "#E2B53C") } else { s.wear(plain, .bell) }
                let stage = PanelStage(coat: s.dressed(plain)), out = "\(stem)-\(name).png"; if swatch == "eye" { stage.drag(-.pi / 2 - stage.yaw, dt: 0) }; for _ in 0..<240 { stage.step(1 / 60) }
                if let im = image(library: library, art: art, settings: s, stage: stage, dark: false, page: .coat, swatch: swatch) { Preview.write(im, out); print(out) }
            }
            let near = Settings(store: nil), lens = PanelStage(coat: calico); near.catID = calico.id
            lens.drag(-1.2 - lens.yaw, dt: 0); lens.see(.head); for _ in 0..<90 { lens.step(1 / 60) }; lens.zoom(by: 2.2, at: V2(0.02, -0.02)); for _ in 0..<90 { lens.step(1 / 60) }
            if let im = image(library: library, art: art, settings: near, stage: lens, dark: false, page: .coat) { Preview.write(im, "\(stem)-zoom.png"); print("\(stem)-zoom.png") }
            for look in [PanelLook.whole, .head] { for dark in [false, true] {
                let s = Settings(store: nil), stage = PanelStage(coat: plain), head = look == .head; s.catID = plain.id
                stage.drag((head ? -0.35 : -1.05) - stage.yaw, dt: 0); stage.brush = PaintBrush(color: head ? "orange" : "dark"); stage.see(look); for _ in 0..<240 { stage.step(1 / 60) }
                scribble(s, plain, stage); stage.past = [[]]; stage.coat = s.dressed(plain).forPainting
                let out = "\(stem)-paint\(head ? "-head" : "")\(dark ? "-dark" : "").png"
                if let im = image(library: library, art: art, settings: s, stage: stage, dark: dark, page: .coat) { Preview.write(im, out); print(out) }
            } }
        }
    }
    /// 截圖用：在白貓身上畫幾筆。位置是離骨架上那一點多遠
    @MainActor private static func scribble(_ s: Settings, _ c: Coat, _ stage: PanelStage) {
        let rig = PanelArt.rig(stage.shown, stage.pose, yaw: stage.yaw, center: V2(0, 0), span: 2, px: 800, ink: 0, border: 0, time: 0), skin = CoatSkin(rig), back = rig.screen(7), head = rig.headScreen
        let strokes: [(String, Float, [V2])] = [("dark", 0.05, [back + V2(-0.06, 0.05), back + V2(0.08, 0.06)]), ("orange", 0.045, [back + V2(-0.02, -0.03), back + V2(0.06, -0.02)]),
                                                ("orange", 0.05, [head + V2(0.10, 0.17), head + V2(0.12, 0.10)]), ("dark", 0.02, [head + V2(-0.04, 0.17), head + V2(-0.03, 0.10)])]
        for (color, r, path) in strokes {
            var k = CoatPaint.Stroke(color: color), last: V2?
            for p in path { k.drag(skin, from: last, to: p, radius: r); last = p }
            s.draw(c, CoatPaint.add(k, to: s.painted(c)))
        }
    }
    @MainActor static func image(library: CatLibrary, art: PanelArt, settings: Settings, stage: PanelStage, dark: Bool, page: PanelPage = .actions,
                                 swatch: String = "main", draft: CatDraft? = nil, notice: String? = nil) -> CGImage? {
        let view = PanelView(library: library, art: art, settings: settings, stage: stage, play: { _ in }, still: true, swatch: swatch, page: page, draft: draft, notice: notice)
            .environmentObject(PanelInput()).environment(\.colorScheme, dark ? .dark : .light)
        let r = ImageRenderer(content: view); r.scale = 2; return r.cgImage
    }
}
