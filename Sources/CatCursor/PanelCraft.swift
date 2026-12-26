import AppKit
import SwiftUI

// 面板的手工素材：針織底、毛線、毛線球。全部用程式畫，顏色跟著貓走。

// MARK: - 針織底

/// 一塊針織布：上面是毛線色，下面是貓主色的帶子，交界織一排小貓頭。畫成一張圖，換貓時才重畫。
enum PanelKnit {
    static let cell = CGSize(width: 8, height: 7)
    private static let head = ["X.......X", "XX.....XX", "XXXXXXXXX", "XX.XXX.XX", "XXXX.XXXX", ".XXXXXXX."].map(Array.init)

    /// 這一針用什麼色：0 毛線、1 主色、2 奶油白。first 是帶子的第一排。
    private static func color(_ col: Int, _ row: Int, _ first: Int) -> Int {
        let r = row - first
        if r < 0 { return r == -2 && col % 2 == 0 ? 1 : 0 }
        if r == 1 || r == 10 { return col % 2 == 0 ? 0 : 1 }
        if (3...8).contains(r) {
            let c = (col + 10) % 12
            if c < 9, head[r - 3][c] == "X" { return 2 }
            if c == 10, r == 5 || r == 6, col > 2, col < 46 { return 0 }
        }
        return 1
    }

    /// 一針：兩片葉子拼成 V。y 往下。
    static func stitch(_ c: CGContext, x: CGFloat, y: CGFloat, w: CGFloat, h: CGFloat, color: V3) {
        let mid = x + w / 2
        for side in [CGFloat(-1), 1] {
            c.move(to: CGPoint(x: mid + side * w * 0.46, y: y))
            c.addQuadCurve(to: CGPoint(x: mid + side * w * 0.04, y: y + h * 1.35), control: CGPoint(x: mid + side * w * 0.56, y: y + h * 0.95))
            c.addQuadCurve(to: CGPoint(x: mid + side * w * 0.46, y: y), control: CGPoint(x: mid - side * w * 0.02, y: y + h * 0.30))
            c.setFillColor(cg(side < 0 ? PanelTheme.mix(color, V3(1, 1, 1), 0.05) : color)); c.fillPath()
        }
    }
    /// 針目之間的縫
    static func gap(_ v: V3) -> V3 { PanelTheme.mix(v, V3(0.1, 0.06, 0.05), 0.17) }
    static func cg(_ v: V3, _ a: CGFloat = 1) -> CGColor { CGColor(srgbRed: CGFloat(v.x), green: CGFloat(v.y), blue: CGFloat(v.z), alpha: a) }

    static func fabric(_ theme: PanelTheme, size: CGSize, bandTop: CGFloat, scale: CGFloat = 2) -> CGImage? {
        let w = cell.width, h = cell.height, first = Int((bandTop / h).rounded())
        let tones = [theme.knit, theme.band, theme.dark ? PanelTheme.mix(theme.cream, theme.band, 0.25) : theme.cream]
        let c = Preview.context(Int(size.width * scale), Int(size.height * scale), cg(gap(tones[0])))
        c.translateBy(x: 0, y: size.height * scale); c.scaleBy(x: scale, y: -scale)
        c.setFillColor(cg(gap(tones[1]))); c.fill(CGRect(x: 0, y: CGFloat(first) * h, width: size.width, height: size.height))
        for row in -1...Int(size.height / h) + 1 {
            for col in 0...Int(size.width / w) { stitch(c, x: CGFloat(col) * w, y: CGFloat(row) * h, w: w, h: h, color: tones[color(col, row, first)]) }
        }
        return c.makeImage()
    }
}

// MARK: - 毛線球

enum PanelYarn {
    /// ctx 的原點不拘，y 方向不拘。on 為 false 時畫成沒有顏色的線球。
    static func ball(_ c: CGContext, center: CGPoint, radius r: CGFloat, angle: CGFloat, theme: PanelTheme, on: Bool = true) {
        let cg = PanelKnit.cg
        let fill = on ? theme.yarn : PanelTheme.mix(theme.page, theme.soft, 0.22)
        let edge = on ? theme.yarnEdge : theme.soft
        let line = max(1, r * 0.09)
        c.saveGState()
        c.translateBy(x: center.x, y: center.y); c.rotate(by: angle)
        let disc = CGRect(x: -r, y: -r, width: 2 * r, height: 2 * r)
        c.setFillColor(cg(fill, 1)); c.fillEllipse(in: disc)
        c.addEllipse(in: disc); c.clip()
        // 三束繞線，方向錯開，一束蓋一束
        for (i, a) in [CGFloat(0.4), 2.5, 4.55].enumerated() {
            c.saveGState(); c.rotate(by: a); c.translateBy(x: r * 0.55, y: 0)
            let patch = CGRect(x: -r * 0.78, y: -r * 1.1, width: r * 1.56, height: r * 2.2)
            c.addEllipse(in: patch); c.clip()
            c.setFillColor(cg(i == 1 ? PanelTheme.mix(fill, V3(1, 1, 1), 0.18) : fill, 1)); c.fill(patch)
            c.setStrokeColor(cg(edge, 0.62)); c.setLineWidth(line)
            for k in -3...3 {
                let x = CGFloat(k) * r * 0.26
                c.move(to: CGPoint(x: x - r * 0.2, y: -r * 1.2))
                c.addQuadCurve(to: CGPoint(x: x - r * 0.2, y: r * 1.2), control: CGPoint(x: x + r * 0.38, y: 0))
            }
            c.strokePath(); c.addEllipse(in: patch); c.strokePath()
            c.restoreGState()
        }
        c.restoreGState()
        c.saveGState()
        c.setStrokeColor(cg(edge, 1)); c.setLineWidth(max(1.5, r * 0.12))
        c.strokeEllipse(in: CGRect(x: center.x - r, y: center.y - r, width: 2 * r, height: 2 * r).insetBy(dx: r * 0.05, dy: r * 0.05))
        c.restoreGState()
    }

    static func ballImage(_ diameter: CGFloat, theme: PanelTheme, pixelsPerPoint s: CGFloat = 2) -> CGImage? {
        let n = Int(diameter * s) + 4
        guard let c = CGContext(data: nil, width: n, height: n, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
                                bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        ball(c, center: CGPoint(x: n / 2, y: n / 2), radius: diameter * s / 2, angle: 0, theme: theme)
        return c.makeImage()
    }
}

struct YarnBall: View {
    var angle: Double = 0
    var on = true
    @Environment(\.panelTheme) private var theme
    var body: some View {
        Canvas { g, size in
            g.withCGContext { PanelYarn.ball($0, center: CGPoint(x: size.width / 2, y: size.height / 2), radius: min(size.width, size.height) / 2 - 1, angle: angle, theme: theme, on: on) }
        }
    }
}

// MARK: - 毛線

/// 一條有深色邊和捻紋的毛線
struct YarnThread<S: Shape>: View {
    let shape: S
    var width: CGFloat = 4
    @Environment(\.panelTheme) private var theme
    var body: some View {
        ZStack {
            shape.stroke(Color(theme.yarnEdge), style: StrokeStyle(lineWidth: width + 2, lineCap: .round, lineJoin: .round))
            shape.stroke(Color(theme.yarn), style: StrokeStyle(lineWidth: width, lineCap: .round, lineJoin: .round))
            shape.stroke(Color(theme.yarnEdge, 0.45), style: StrokeStyle(lineWidth: width * 0.8, lineCap: .butt, dash: [1, 4]))
        }
        .accessibilityHidden(true)
    }
}

/// 用毛線圈起來＝選中。線頭會交叉，像隨手繞的。
struct LoopShape: Shape {
    var progress: CGFloat = 1
    var animatableData: CGFloat { get { progress } set { progress = newValue } }
    func path(in r: CGRect) -> Path {
        var p = Path()
        let steps = 72, start = 0.62, sweep = (2 * Double.pi + 0.34) * Double(max(0, min(1, progress)))
        guard sweep > 0.01 else { return p }
        // 越扁的框越方，才不會切到內容
        let n = 2 / min(4.2, max(2.6, 2.2 * Double(max(r.width, r.height) / max(1, min(r.width, r.height)))))
        for i in 0...steps {
            let k = Double(i) / Double(steps), a = start + sweep * k, c = cos(a), s = sin(a)
            // 頭尾往外飄，中段微微歪
            let wobble = 1 + 0.018 * sin(a * 2 + 0.7) + (a > start + 2 * .pi - 0.25 ? (a - start - 2 * .pi + 0.25) * 0.16 : 0) - (a < start + 0.3 ? 0.03 * (start + 0.3 - a) / 0.3 : 0)
            let x = Double(r.midX) + (c < 0 ? -1 : 1) * pow(abs(c), n) * Double(r.width) / 2 * wobble
            let y = Double(r.midY) + (s < 0 ? -1 : 1) * pow(abs(s), n) * Double(r.height) / 2 * wobble
            if i == 0 { p.move(to: CGPoint(x: x, y: y)) } else { p.addLine(to: CGPoint(x: x, y: y)) }
        }
        return p
    }
}

struct YarnLoop: View {
    let shown: Bool
    @Environment(\.accessibilityReduceMotion) private var still
    var body: some View {
        YarnThread(shape: LoopShape(progress: shown ? 1 : 0), width: 3.5)
            .opacity(shown ? 1 : 0)
            .animation(still ? nil : .easeOut(duration: shown ? 0.38 : 0.12), value: shown)
            .allowsHitTesting(false)
    }
}

/// 紙上的縫線
struct SeamShape: Shape {
    func path(in r: CGRect) -> Path { Path { $0.move(to: CGPoint(x: r.minX, y: r.midY)); $0.addLine(to: CGPoint(x: r.maxX, y: r.midY)) } }
}

/// 分頁底下的毛線，微微起伏
struct WaveShape: Shape {
    var progress: CGFloat = 1
    var animatableData: CGFloat { get { progress } set { progress = newValue } }
    func path(in r: CGRect) -> Path {
        Path { p in
            let end = r.width * max(0, min(1, progress))
            p.move(to: CGPoint(x: r.minX, y: r.midY))
            for x in stride(from: CGFloat(0), through: end, by: 3) { p.addLine(to: CGPoint(x: r.minX + x, y: r.midY + sin(x / 11) * 1.8)) }
        }
    }
}
