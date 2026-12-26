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
        if r.size != frame.size { setFrame(r, display: false) } else if r.origin != frame.origin { setFrameOrigin(r.origin) }
        let d = CGPoint(x: x - r.minX, y: y - r.minY)
        if d != offset { offset = d; contentView?.layer?.sublayerTransform = CATransform3DMakeTranslation(d.x, d.y, 0) }
    }
    private(set) var offset = CGPoint.zero
    /// 用程式畫一張圖給圖層；原點在正中央，y 往上，單位 pt
    func bitmap(side: CGFloat, _ draw: (CGContext) -> Void) -> CGImage? {
        let b = backingScaleFactor, n = Int(side * b)
        guard let c = CGContext(data: nil, width: n, height: n, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else { return nil }
        c.scaleBy(x: b, y: b); c.translateBy(x: side / 2, y: side / 2); draw(c)
        return c.makeImage()
    }
}
