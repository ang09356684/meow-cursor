import AppKit

/// 永遠在最上層、點不到、不搶焦點的透明視窗。
final class DesktopWindow: NSPanel {
    init(above: Int) {
        super.init(contentRect: NSRect(x: 0, y: 0, width: 64, height: 64), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        // 跟系統游標同一層：高於選單、Dock、全螢幕 app
        level = NSWindow.Level(Int(CGWindowLevelForKey(.cursorWindow)) - 1 + above)
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        isOpaque = false; backgroundColor = .clear; hasShadow = false
        ignoresMouseEvents = true; hidesOnDeactivate = false; canHide = false
        isExcludedFromWindowsMenu = true; isReleasedWhenClosed = false; animationBehavior = .none
        let v = NSView(); v.wantsLayer = true; contentView = v
    }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    /// 系統預設會把視窗推回螢幕內，貓要能走到邊緣外
    override func constrainFrameRect(_ r: NSRect, to s: NSScreen?) -> NSRect { r }

    /// 把畫面中心放到 c，對齊到實際像素。系統只讓視窗停在整數 pt，剩下的小數用圖層位移補
    func place(center c: CGPoint, side: CGFloat) {
        let b = backingScaleFactor, x = ((c.x - side / 2) * b).rounded() / b, y = ((c.y - side / 2) * b).rounded() / b
        let r = NSRect(x: x.rounded(.down), y: y.rounded(.down), width: side + 1, height: side + 1)
        if r.size != frame.size { setFrame(r, display: false); spot = r.origin; home = .null } else if r.origin != spot { shift(r, c) }
        let d = CGPoint(x: x - r.minX, y: y - r.minY)
        if d != offset { offset = d; contentView?.layer?.sublayerTransform = CATransform3DMakeTranslation(d.x, d.y, 0) }
    }
    private(set) var offset = CGPoint.zero
    /// 最後一次放的位置。AppKit 的 frame 會晚一點才更新，不能拿來比
    private var spot = CGPoint(x: CGFloat.nan, y: 0)
    /// 現在這個螢幕，和其他螢幕的範圍
    private var home = CGRect.null, others: [CGRect] = []
    /// 視窗現在的範圍
    var rect: CGRect { spot.x.isFinite ? CGRect(origin: spot, size: frame.size) : frame }
    /// 螢幕可能換了，下一次移動交給 AppKit
    func forget() { home = .null }

    private static func sym<T>(_ n: String, _ t: T.Type) -> T? { dlsym(UnsafeMutableRawPointer(bitPattern: -2), n).map { unsafeBitCast($0, to: t) } }
    private static let connection = sym("CGSMainConnectionID", (@convention(c) () -> Int32).self)
    private static let move = sym("CGSMoveWindow", (@convention(c) (Int32, Int32, UnsafePointer<CGPoint>) -> Int32).self)
    private static let bounds = sym("CGSGetWindowBounds", (@convention(c) (Int32, Int32, UnsafeMutablePointer<CGRect>) -> Int32).self)
    /// 系統的座標 y 往下，從主螢幕的上緣算起
    private func flip(_ p: CGPoint) -> CGPoint { CGPoint(x: p.x, y: CGDisplayBounds(CGMainDisplayID()).height - p.y - frame.height) }
    /// 直接請系統移動，不經過 AppKit
    private func direct(_ o: CGPoint) -> Bool {
        guard isVisible, windowNumber > 0, let c = Self.connection?(), let move = Self.move else { return false }
        var q = flip(o); return move(c, Int32(windowNumber), &q) == 0
    }
    /// 視窗實際的位置，直接問系統
    private var actual: CGPoint? {
        guard isVisible, windowNumber > 0, let c = Self.connection?(), let bounds = Self.bounds else { return nil }
        var b = CGRect.zero; return bounds(c, Int32(windowNumber), &b) == 0 ? flip(b.origin) : nil
    }
    /// setFrameOrigin 每次都會通知「幕前調度」，比直接請系統移動多花五倍以上的 CPU。找不到函式或失敗時照舊。
    /// 換螢幕、跨在兩個螢幕上時也照舊，倍率和更新率才會跟著換
    private func shift(_ r: CGRect, _ center: CGPoint) {
        spot = r.origin
        if home.contains(center), !others.contains(where: { $0.intersects(r) }), direct(spot) { return }
        // AppKit 不知道直接移過，它以為已經在那裡時不會動，要先移開一點
        if frame.origin == spot { setFrameOrigin(CGPoint(x: spot.x + 1, y: spot.y)) }
        setFrameOrigin(spot)
        let all = NSScreen.screens.map(\.frame)
        home = all.first { $0.contains(center) } ?? .null; others = all.filter { $0 != home }
        if others.contains(where: { $0.intersects(r) }) { home = .null }
    }
    /// 視窗移動後 AppKit 會收到通知。跨在兩個螢幕上時，它會把視窗拉回上一個螢幕的舊位置，貓就在交界處亂跳，
    /// 所以不給它處理，自己確認位置就好。真的被系統移走時會移回來
    override func sendEvent(_ e: NSEvent) {
        guard e.type == .appKitDefined, e.subtype == .windowMoved, spot.x.isFinite, let now = actual else { return super.sendEvent(e) }
        if now != spot { strays += 1; _ = direct(spot) }
    }
    /// 被移走幾次（測試用）
    private(set) var strays = 0
    /// 停下來時叫一次，讓 AppKit 記的位置跟實際的一樣
    func settle() { if spot.x.isFinite, frame.origin != spot { setFrameOrigin(spot) } }

    /// 這個視窗所在螢幕的顏色。用它畫，系統就不必把每張圖再轉一次
    var space: CGColorSpace? { screen?.colorSpace?.cgColorSpace }
    static func canvas(_ w: Int, _ h: Int, _ space: CGColorSpace?) -> CGContext? {
        func make(_ s: CGColorSpace) -> CGContext? {
            CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: s, bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
        }
        return space.flatMap { $0.model == .rgb ? make($0) : nil } ?? make(CGColorSpace(name: CGColorSpace.sRGB)!)
    }
    /// 用程式畫一張圖給圖層；原點在正中央，y 往上，單位 pt
    func bitmap(side: CGFloat, _ draw: (CGContext) -> Void) -> CGImage? { bitmap(CGRect(x: -side / 2, y: -side / 2, width: side, height: side), draw) }
    /// 只畫 r 這一塊
    func bitmap(_ r: CGRect, _ draw: (CGContext) -> Void) -> CGImage? {
        let b = backingScaleFactor
        guard let c = Self.canvas(Int(r.width * b), Int(r.height * b), space) else { return nil }
        c.scaleBy(x: b, y: b); c.translateBy(x: -r.minX, y: -r.minY); draw(c)
        return c.makeImage()
    }
}
