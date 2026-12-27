import AppKit

/// 點擊點的標記：平常是小光點，拖曳時是毛線球。app 與模擬影片共用。
enum Marker {
    /// 畫布邊長（pt），點擊點在正中央。毛線球大的時候用 ballSide
    static let size: CGFloat = 64
    static let rippleTime: Float = 0.35
    /// 放得下毛線球和線頭的畫布邊長
    static func ballSide(_ scale: CGFloat) -> CGFloat { max(size, (CGFloat(Brain.ballRadius(Double(scale))) * 2.05 + 6).rounded(.up) * 2) }

    /// ctx 原點在點擊點，y 往上，單位 pt。scale 是貓的大小（1 單位等於幾 pt）。
    static func draw(in ctx: CGContext, frame: CatFrame, style: MarkerStyle, yarn: CGColor, scale: CGFloat) {
        if frame.yarn { ball(ctx, frame, yarn, scale); return }
        guard style != .none else { return }
        ripple(in: ctx, age: frame.clickAge)
        if style == .arrow { return }   // 箭頭是系統畫的
        // 按下的瞬間縮一下
        let k = frame.clickAge >= 0 && frame.clickAge < 0.18 ? CGFloat(1 - 0.22 * bump(frame.clickAge / 0.18)) : 1
        ctx.saveGState(); ctx.scaleBy(x: k, y: k)
        style == .laser ? laser(ctx) : paw(ctx)
        ctx.restoreGState()
    }

    /// 點擊漣漪；age 超過 rippleTime 或小於 0 就不畫
    static func ripple(in ctx: CGContext, age: Float) {
        guard age >= 0, age < rippleTime else { return }
        let t = CGFloat(age / rippleTime), e = 1 - (1 - t) * (1 - t)
        let r = 10 + 14 * e, box = CGRect(x: -r, y: -r, width: r * 2, height: r * 2)
        ctx.saveGState(); ctx.setAlpha(1 - t * t); ctx.beginTransparencyLayer(auxiliaryInfo: nil)
        ctx.setStrokeColor(Sticker.ink); ctx.setLineWidth(5.2 - 2.4 * t); ctx.strokeEllipse(in: box)
        ctx.setStrokeColor(Sticker.white); ctx.setLineWidth(4 - 2.4 * t); ctx.strokeEllipse(in: box)
        ctx.setStrokeColor(Sticker.red); ctx.setLineWidth(1.9 - 1.1 * t); ctx.strokeEllipse(in: box)
        ctx.endTransparencyLayer(); ctx.restoreGState()
    }

    private static func laser(_ ctx: CGContext) {
        let p = CGPath(ellipseIn: CGRect(x: -3.3, y: -3.3, width: 6.6, height: 6.6), transform: nil)
        // 白邊外再壓一圈淡淡的深色，淺色背景才看得到邊
        Sticker.stroke(ctx, p, Sticker.color(0x33292A, 0.55), 4.4)
        Sticker.stroke(ctx, p, Sticker.white, 3.2)
        Sticker.fill(ctx, p, Sticker.red)
        Sticker.fill(ctx, CGPath(ellipseIn: CGRect(x: -1.9, y: 0.2, width: 1.9, height: 1.7), transform: nil), Sticker.color(0xFFFFFF, 0.75))
    }

    private static func paw(_ ctx: CGContext) {
        let pads = CGMutablePath()
        // 掌墊：上窄下寬的圓三角
        pads.move(to: CGPoint(x: 0, y: 1.6))
        pads.addCurve(to: CGPoint(x: 4.7, y: -3.3), control1: CGPoint(x: 2.6, y: 1.6), control2: CGPoint(x: 4.7, y: -1.2))
        pads.addCurve(to: CGPoint(x: 0, y: -4.7), control1: CGPoint(x: 4.7, y: -5.9), control2: CGPoint(x: 1.7, y: -4.7))
        pads.addCurve(to: CGPoint(x: -4.7, y: -3.3), control1: CGPoint(x: -1.7, y: -4.7), control2: CGPoint(x: -4.7, y: -5.9))
        pads.addCurve(to: CGPoint(x: 0, y: 1.6), control1: CGPoint(x: -4.7, y: -1.2), control2: CGPoint(x: -2.6, y: 1.6))
        pads.closeSubpath()
        for (x, y, a) in [(-5.6, 1.5, 0.45), (-2.1, 5.0, 0.12), (2.1, 5.0, -0.12), (5.6, 1.5, -0.45)] as [(CGFloat, CGFloat, CGFloat)] {
            pads.addEllipse(in: CGRect(x: -1.45, y: -1.95, width: 2.9, height: 3.9), transform: CGAffineTransform(translationX: x, y: y).rotated(by: a))
        }
        Sticker.stroke(ctx, pads, Sticker.white, 5.2)
        Sticker.stroke(ctx, pads, Sticker.ink, 1.8)
        Sticker.fill(ctx, pads, Sticker.color(0xF58FA0))
    }

    /// 毛線球：圓心就是點擊點，紋路跟著 yarnAngle 轉，光影不轉
    private static func ball(_ ctx: CGContext, _ f: CatFrame, _ color: CGColor, _ scale: CGFloat) {
        let r = CGFloat(Brain.ballRadius(Double(scale))), lw = max(0.9, r * 0.085)
        let dark = Sticker.mix(color, 0x33292A, 0.38), light = Sticker.mix(color, 0xFFFFFF, 0.45)

        // 線頭：貼著地面往貓的前方延伸，隨滾動擺動
        let dir = CGPoint(x: CGFloat(cos(f.yaw)), y: CGFloat(sin(f.yaw)) * 0.55), wag = CGFloat(sin(f.yarnAngle * 0.7)) * r * 0.22
        let nrm = CGPoint(x: -dir.y, y: dir.x)
        func at(_ d: CGFloat, _ s: CGFloat) -> CGPoint { CGPoint(x: dir.x * d + nrm.x * s, y: -r * 0.62 + dir.y * d + nrm.y * s) }
        let tail = CGMutablePath()
        tail.move(to: at(r * 0.3, 0))
        tail.addCurve(to: at(r * 1.45, wag), control1: at(r * 0.8, -r * 0.40), control2: at(r * 1.15, -r * 0.42 + wag))
        tail.addCurve(to: at(r * 1.95, r * 0.05 + wag), control1: at(r * 1.62, r * 0.28 + wag), control2: at(r * 1.85, r * 0.34 + wag))
        let ballPath = CGPath(ellipseIn: CGRect(x: -r, y: -r, width: r * 2, height: r * 2), transform: nil)
        let yarnW = max(1.7, r * 0.17)
        ctx.setLineCap(.round); ctx.setLineJoin(.round)
        Sticker.stroke(ctx, tail, Sticker.white, yarnW + 5.4); Sticker.stroke(ctx, ballPath, Sticker.white, 5.6)
        Sticker.stroke(ctx, tail, Sticker.ink, yarnW + 1.8); Sticker.stroke(ctx, ballPath, Sticker.ink, 1.9)
        Sticker.stroke(ctx, tail, color, yarnW)
        Sticker.fill(ctx, ballPath, color)

        // 紋路：三束不同方向的弧線，一束蓋一束
        ctx.saveGState(); ctx.addPath(ballPath); ctx.clip(); ctx.rotate(by: CGFloat(f.yarnAngle))
        for (a, off) in [(0.3, 0.55), (2.45, 0.35), (4.5, 0.62)] as [(CGFloat, CGFloat)] {
            ctx.saveGState(); ctx.rotate(by: a)
            let c = CGPoint(x: 0, y: -r * (1.5 + off)), inner = r * (1.25 + off * 0.55)
            let band = CGMutablePath()
            band.addArc(center: c, radius: inner + r * 0.92, startAngle: 0, endAngle: .pi, clockwise: false)
            band.addArc(center: c, radius: inner, startAngle: .pi, endAngle: 0, clockwise: true); band.closeSubpath()
            Sticker.fill(ctx, band, color)
            for i in 0...4 {
                let rr = inner + r * 0.23 * CGFloat(i), arc = CGMutablePath()
                arc.addArc(center: c, radius: rr, startAngle: 0, endAngle: .pi, clockwise: false)
                Sticker.stroke(ctx, arc, i == 2 ? light : dark, lw)
            }
            ctx.restoreGState()
        }
        ctx.restoreGState()
        // 固定光影：右下暗、左上亮
        ctx.saveGState(); ctx.addPath(ballPath); ctx.clip()
        let shade = CGMutablePath(); shade.addRect(CGRect(x: -r * 2, y: -r * 2, width: r * 4, height: r * 4))
        shade.addEllipse(in: CGRect(x: -r * 1.22, y: -r * 0.80, width: r * 2.05, height: r * 2.05))
        ctx.addPath(shade); ctx.setFillColor(Sticker.color(0x33292A, 0.16)); ctx.fillPath(using: .evenOdd)
        ctx.restoreGState()
        ctx.saveGState(); ctx.translateBy(x: -r * 0.42, y: r * 0.48); ctx.rotate(by: 0.7)
        Sticker.fill(ctx, CGPath(ellipseIn: CGRect(x: -r * 0.24, y: -r * 0.12, width: r * 0.48, height: r * 0.24), transform: nil), Sticker.color(0xFFFFFF, 0.6))
        ctx.restoreGState()
    }
}

/// 貼紙風格的共用畫法：白邊、深色細線、填色
enum Sticker {
    static func color(_ hex: UInt32, _ a: CGFloat = 1) -> CGColor {
        CGColor(srgbRed: CGFloat((hex >> 16) & 255) / 255, green: CGFloat((hex >> 8) & 255) / 255, blue: CGFloat(hex & 255) / 255, alpha: a)
    }
    static let ink = color(0x33292A), white = color(0xFFFFFF), red = color(0xFF3B3F)

    static func mix(_ c: CGColor, _ hex: UInt32, _ t: CGFloat) -> CGColor {
        let s = CGColorSpace(name: CGColorSpace.sRGB)!
        guard let a = c.converted(to: s, intent: .defaultIntent, options: nil)?.components, a.count >= 3, let b = color(hex).components else { return c }
        return CGColor(srgbRed: a[0] + (b[0] - a[0]) * t, green: a[1] + (b[1] - a[1]) * t, blue: a[2] + (b[2] - a[2]) * t, alpha: 1)
    }
    static func fill(_ ctx: CGContext, _ p: CGPath, _ c: CGColor) { ctx.addPath(p); ctx.setFillColor(c); ctx.fillPath() }
    static func stroke(_ ctx: CGContext, _ p: CGPath, _ c: CGColor, _ w: CGFloat) {
        ctx.addPath(p); ctx.setStrokeColor(c); ctx.setLineWidth(w); ctx.setLineCap(.round); ctx.setLineJoin(.round); ctx.strokePath()
    }
    /// 白邊＋深色線＋填色，一次畫好
    static func draw(_ ctx: CGContext, _ p: CGPath, _ c: CGColor, ink w: CGFloat = 1, border b: CGFloat = 1.7) {
        stroke(ctx, p, white, (w + b) * 2); stroke(ctx, p, ink, w * 2); fill(ctx, p, c)
    }
    /// 整組一起淡出，才不會透出內層的線。box 是會畫到的範圍，越小越省
    static func faded(_ ctx: CGContext, _ alpha: CGFloat, in box: CGRect, _ body: () -> Void) {
        guard alpha > 0.01 else { return }
        ctx.saveGState()
        if alpha < 0.995 { ctx.setAlpha(alpha); ctx.beginTransparencyLayer(in: box, auxiliaryInfo: nil); body(); ctx.endTransparencyLayer() } else { body() }
        ctx.restoreGState()
    }
}
