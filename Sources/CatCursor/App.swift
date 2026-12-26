import AppKit
import Combine

/// 把設定、大腦、桌面層、控制面板接在一起。
final class AppController: NSObject, NSApplicationDelegate {
    private let library: CatLibrary, renderer: Renderer, settings = Settings.shared
    private let brain = Brain()
    private lazy var desktop = Desktop(renderer: renderer, brain: brain)
    private lazy var panel = ControlPanel(library: library, renderer: renderer, settings: settings) { [weak self] in self?.brain.play($0) }
    private var bag = Set<AnyCancellable>()
    /// 連按兩下貓咪檔打開 app 時，檔案會比啟動完成先到
    private var ready = false, waiting: [URL] = []

    init(cats: [Coat], renderer: Renderer) { library = CatLibrary(builtIn: cats, folder: CatLibrary.userFolder); self.renderer = renderer }

    func applicationDidFinishLaunching(_ n: Notification) {
        apply(); _ = panel
        desktop.aside = { [weak self] in self?.panel.painting(at: $0) ?? false }
        // 用 DispatchQueue：RunLoop.main 在開選單、拖曳控制項時會延後
        library.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] in self?.apply() }.store(in: &bag)
        settings.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] in self?.apply() }.store(in: &bag)
        if library.starter != nil || !UserDefaults.standard.bool(forKey: "launchedOnce") {
            UserDefaults.standard.set(true, forKey: "launchedOnce"); panel.show()
        }
        ready = true; if !waiting.isEmpty { panel.take(waiting); waiting = [] }
    }
    func application(_ s: NSApplication, open urls: [URL]) {
        let files = urls.filter { $0.isFileURL && [CatFile.ext, "json"].contains($0.pathExtension.lowercased()) }
        if ready { panel.take(files) } else { waiting += files }
    }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool { panel.show(); return true }
    func applicationWillTerminate(_ n: Notification) { desktop.stop() }

    private func apply() {
        let coat = settings.dressed(library[settings.catID] ?? library.cats[0])
        desktop.coat = coat
        brain.physique = coat.physique ?? Physique()
        desktop.markerStyle = settings.marker
        desktop.effectsEnabled = settings.effects
        brain.scale = Float(settings.scale)
        brain.restEnabled = settings.rest
        if settings.paused { if desktop.running { desktop.stop() } } else if !desktop.running { desktop.start() }
    }
}
