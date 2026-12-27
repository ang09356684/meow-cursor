import AppKit

/// 系統游標：藏住、還原、讀出目前的形狀。
/// 用到的私有或已棄用的函式都在執行時找，找不到就略過，不會讓程式打不開。
/// 風險：SDK 標頭寫明 NSCursor.currentSystem 未來版本一律回傳 nil，見 docs/08_desktop.md 第 3 節。
final class DesktopCursor {
    enum Kind { case arrow, hand, busy, image }

    private typealias SetProp = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
    private typealias GetInt = @convention(c) () -> Int32
    private static func sym<T>(_ n: String, _ t: T.Type) -> T? {
        dlsym(UnsafeMutableRawPointer(bitPattern: -2), n).map { unsafeBitCast($0, to: t) }
    }
    private static let connection = sym("CGSMainConnectionID", GetInt.self)
    private static let setProperty = sym("CGSSetConnectionProperty", SetProp.self)
    private static let isVisible = sym("CGCursorIsVisible", GetInt.self)
    private static let seed = sym("CGSCurrentCursorSeed", GetInt.self)

    // MARK: 藏與還原。計數永遠是 0 或 1，藏一次對應還原一次

    private(set) var hidden = false
    /// 系統把游標又顯示出來、我們再藏一次的次數
    private(set) var rehides = 0

    /// nil 表示系統查不到
    static var visible: Bool? { isVisible.map { $0() != 0 } }

    /// 在背景藏或還原游標，要先請系統准許。做完馬上收回：一直開著的話，
    /// 別的程式的游標會被我們改成箭頭，例如 VS Code 編輯區的文字游標
    private func allowed(_ work: () -> Void) {
        func set(_ on: Bool) {
            guard let c = Self.connection?(), let set = Self.setProperty else { return }
            _ = set(c, c, "SetsCursorInBackground" as CFString, on ? kCFBooleanTrue : kCFBooleanFalse)
        }
        set(true); work(); set(false)
    }
    /// 系統現在准不准我們在背景改游標（測試用）
    var meddles: Bool {
        typealias Copy = @convention(c) (Int32, Int32, CFString, UnsafeMutablePointer<Unmanaged<CFTypeRef>?>) -> Int32
        guard let c = Self.connection?(), let copy = Self.sym("CGSCopyConnectionProperty", Copy.self) else { return false }
        var v: Unmanaged<CFTypeRef>?
        return copy(c, c, "SetsCursorInBackground" as CFString, &v) == 0 && (v?.takeRetainedValue() as? Bool ?? false)
    }
    func hide() {
        guard !hidden else { return }
        allowed { hidden = CGDisplayHideCursor(CGMainDisplayID()) == .success }
    }
    func show() {
        guard hidden else { return }
        allowed { CGDisplayShowCursor(CGMainDisplayID()) }; hidden = false
    }
    /// 定期呼叫：應該藏著卻看得到，就先還原再藏，計數不會累積
    func enforce() {
        guard hidden, Self.visible == true else { return }
        allowed { CGDisplayShowCursor(CGMainDisplayID()); CGDisplayHideCursor(CGMainDisplayID()) }; rehides += 1
    }

    // MARK: 形狀

    private(set) var kind = Kind.arrow
    private(set) var image: NSImage?
    private(set) var hotSpot = CGPoint.zero
    /// 形狀每變一次就加一，用來判斷要不要重畫
    private(set) var version = 0
    private var lastSeed: Int32 = -1, lastRead = 0.0

    private struct Print { var size: CGSize, hot: CGPoint, px: [UInt8] }
    private lazy var known: [(Kind, Print)] = {
        var l: [(Kind, NSCursor)] = [(.arrow, .arrow), (.hand, .pointingHand)]
        let s = NSSelectorFromString("busyButClickableCursor")   // 箭頭旁邊有轉圈的那種
        if NSCursor.responds(to: s), let c = NSCursor.perform(s)?.takeUnretainedValue() as? NSCursor { l.append((.busy, c)) }
        return l.map { ($0.0, Self.fingerprint($0.1)) }
    }()

    /// 每一幀呼叫。seed 沒變就不讀，讀一次約 0.3 ms
    func update(now: Double) {
        if let s = Self.seed?() {
            guard s != lastSeed, now - lastRead > 0.03 else { return }
            lastSeed = s
        } else if now - lastRead < 0.1 { return }
        lastRead = now
        guard let c = NSCursor.currentSystem else { return }
        let f = Self.fingerprint(c)
        kind = Self.isBeachBall(f) ? .busy : known.first { Self.same($0.1, f) }?.0 ?? .image
        image = c.image; hotSpot = c.hotSpot; version += 1
    }

    private static func fingerprint(_ c: NSCursor) -> Print {
        let w = max(1, Int(c.image.size.width)), h = max(1, Int(c.image.size.height))
        var px = [UInt8](repeating: 0, count: w * h * 4)
        px.withUnsafeMutableBytes { b in
            guard let g = CGContext(data: b.baseAddress, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
            NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(cgContext: g, flipped: false)
            c.image.draw(in: NSRect(x: 0, y: 0, width: w, height: h)); NSGraphicsContext.restoreGraphicsState()
        }
        return Print(size: c.image.size, hot: c.hotSpot, px: px)
    }
    private static func same(_ a: Print, _ b: Print) -> Bool {
        guard a.size == b.size, abs(a.hot.x - b.hot.x) < 1.5, abs(a.hot.y - b.hot.y) < 1.5 else { return false }
        var d = 0; for i in 0..<a.px.count { d += abs(Int(a.px[i]) - Int(b.px[i])) }
        return d < a.px.count * 2
    }
    /// 彩色轉圈沒有公開的圖可以比對，改看特徵：熱點附近一圈都不透明、很鮮豔，而且紅黃綠藍紫幾乎都有
    private static func isBeachBall(_ p: Print) -> Bool {
        let w = Int(p.size.width), h = Int(p.size.height)
        guard w >= 16, h >= 16, abs(w - h) <= 4 else { return false }
        var hues = Set<Int>(), vivid = 0
        for i in 0..<24 {
            let a = Double(i) / 24 * 2 * .pi, r = Double(w) * 0.27
            let x = Int(Double(p.hot.x) + cos(a) * r), y = Int(Double(p.hot.y) + sin(a) * r)
            guard x >= 0, y >= 0, x < w, y < h else { return false }
            let o = (y * w + x) * 4, c = NSColor(srgbRed: CGFloat(p.px[o]) / 255, green: CGFloat(p.px[o + 1]) / 255, blue: CGFloat(p.px[o + 2]) / 255, alpha: 1)
            guard p.px[o + 3] > 230 else { return false }
            if c.saturationComponent > 0.35 { vivid += 1; hues.insert(Int(c.hueComponent * 6 + 0.5) % 6) }
        }
        return vivid >= 20 && hues.count >= 4
    }
}
