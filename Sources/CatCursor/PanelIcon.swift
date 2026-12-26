import AppKit

/// app 圖示：毛線色的針織方塊上貼著貓臉。
enum PanelIcon {
    @MainActor static func write(cats: [Coat], renderer: Renderer, to dir: String) {
        try? FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
        for pt in [16, 32, 128, 256, 512] {
            for s in [1, 2] {
                if let im = draw(cats: cats, renderer: renderer, px: pt * s) { Preview.write(im, "\(dir)/icon_\(pt)x\(pt)\(s == 2 ? "@2x" : "").png") }
            }
        }
    }

    static func draw(cats: [Coat], renderer: Renderer, px: Int) -> CGImage? {
        guard let first = cats.first, let c = CGContext(data: nil, width: px, height: px, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                                         bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        let k = CGFloat(px) / 1024, theme = PanelTheme(first, dark: false)
        // macOS 圖示格線：1024 裡的 824 圓角方塊
        let box = CGRect(x: 100, y: 100, width: 824, height: 824)
        c.scaleBy(x: k, y: k)
        c.saveGState()
        c.addPath(CGPath(roundedRect: box, cornerWidth: 186, cornerHeight: 186, transform: nil)); c.clip()
        c.setFillColor(PanelKnit.cg(px >= 128 ? PanelKnit.gap(theme.knit) : theme.knit)); c.fill(box)
        if px >= 128 {
            // 夠大才看得到針目
            let w: CGFloat = 824 / 9, h = w * 0.86
            c.saveGState(); c.translateBy(x: box.minX, y: box.maxY); c.scaleBy(x: 1, y: -1)
            for row in -1..<12 { for col in 0..<9 { PanelKnit.stitch(c, x: CGFloat(col) * w, y: CGFloat(row) * h, w: w, h: h, color: theme.knit) } }
            c.restoreGState()
        }
        // 兩隻的臉都要完整看得到，前面那隻只壓到後面的臉頰邊。最小的尺寸放不下，只放一隻
        func put(_ cat: Coat, _ r: CGRect, yaw: Float, tilt: Float) {
            let n = max(32, Int(r.width * k * 2)), thick: Float = px <= 32 ? 1.35 : 1
            if let f = PanelArt.face(renderer, cat, px: n, yaw: yaw, tilt: tilt, ink: 0.012 * thick, border: 0.028 * thick) {
                c.setShadow(offset: CGSize(width: 0, height: -10 * k), blur: 24 * k, color: CGColor(gray: 0, alpha: 0.28)); c.interpolationQuality = .high; c.draw(f, in: r)
            }
        }
        if px >= 32, cats.count > 1 {
            put(cats[1], CGRect(x: 448, y: 318, width: 500, height: 500), yaw: -.pi / 2 - 0.12, tilt: -0.12)
            put(first, CGRect(x: 84, y: 190, width: 540, height: 540), yaw: -.pi / 2 + 0.12, tilt: 0.10)
        } else { put(first, CGRect(x: 152, y: 150, width: 720, height: 720), yaw: -.pi / 2, tilt: 0) }
        c.restoreGState()
        return c.makeImage()
    }
}
