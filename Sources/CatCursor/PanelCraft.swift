import AppKit
import SwiftUI

// 面板的手工素材：針織底、毛線、毛線球。全部用程式畫，顏色跟著貓走。

// MARK: - 針織底

/// 針織布：上面是毛線色，下面是貓主色的帶子，交界織一排小貓頭。
/// 只畫三小塊再接起來（KnitCloth），所以視窗拉多大都不用重畫；換貓時才重畫。
enum PanelKnit {
    static let cell = CGSize(width: 8, height: 7)
    /// plain 是上面那片（8×10 針）；band 是帶子和它上面兩排（8 針寬）；head 是一隻貓頭加後面的間隔（12×7 針）
    struct Cloth { let plain: CGImage, band: CGImage, head: CGImage }
    /// 帶子高度，從視窗底部往上算
    static let bandHeight: CGFloat = 188
    private static let head = ["X.......X", "XX.....XX", "XXXXXXXXX", "XX.XXX.XX", "XXXX.XXXX", ".XXXXXXX."].map(Array.init)

    /// 帶子的這一針用什麼色：0 毛線、1 主色。row 從帶子的第一排算起，負的是帶子上面。
    private static func color(_ col: Int, _ row: Int) -> Int {
        if row < 0 { return row == -2 && col % 2 == 0 ? 1 : 0 }
        return (row == 1 || row == 10) && col % 2 == 0 ? 0 : 1
    }
    /// 貓頭那幾排，2 是奶油白。第 10 針是兩隻貓頭中間的小點
    private static func headColor(_ col: Int, _ row: Int) -> Int {
        guard (3...8).contains(row) else { return 1 }
        if (0..<9).contains(col), head[row - 3][col] == "X" { return 2 }
        return col == 10 && (row == 5 || row == 6) ? 0 : 1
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

    static func cloth(_ theme: PanelTheme) -> Cloth? {
        let tones = [theme.knit, theme.band, theme.dark ? PanelTheme.mix(theme.cream, theme.band, 0.25) : theme.cream]
        guard let plain = patch(tones, cols: 8, rows: 0..<10, ground: 0, { _, _ in 0 }),
              let band = patch(tones, cols: 8, rows: -2..<Int((bandHeight / cell.height).rounded(.up)), ground: 1, color),
              let head = patch(tones, cols: 12, rows: 3..<10, ground: 1, headColor) else { return nil }
        return Cloth(plain: plain, band: band, head: head)
    }
    /// 畫一塊，ground 是針目縫隙的底色。四周多畫一針，接起來才看不出縫
    private static func patch(_ tones: [V3], cols: Int, rows: Range<Int>, ground: Int, _ pick: (Int, Int) -> Int) -> CGImage? {
        let w = cell.width, h = cell.height, scale: CGFloat = 2, size = CGSize(width: CGFloat(cols) * w, height: CGFloat(rows.count) * h)
        let c = Preview.context(Int(size.width * scale), Int(size.height * scale), cg(gap(tones[ground])))
        c.translateBy(x: 0, y: size.height * scale); c.scaleBy(x: scale, y: -scale)
        if rows.lowerBound < 0 { c.setFillColor(cg(gap(tones[0]))); c.fill(CGRect(x: 0, y: 0, width: size.width, height: CGFloat(-rows.lowerBound) * h)) }
        for row in rows.lowerBound - 1...rows.upperBound {
            for col in -1...cols { stitch(c, x: CGFloat(col) * w, y: CGFloat(row - rows.lowerBound) * h, w: w, h: h, color: tones[pick(col, row)]) }
        }
        return c.makeImage()
    }
}

/// 把三小塊針織布接成任意大小。帶子固定在最下面，貓頭有幾隻看寬度，置中。
struct KnitCloth: View {
    let cloth: PanelKnit.Cloth, size: CGSize
    var body: some View {
        let w = PanelKnit.cell.width, h = PanelKnit.cell.height, tile = h * 10
        let top = size.height - PanelKnit.bandHeight, cols = Int(size.width / w), heads = max(1, (cols + 3) / 12), wide = heads * 12 - 3
        ZStack(alignment: .bottomLeading) {
            // 從帶子往上接，多出來的在最上面切掉
            Image(decorative: cloth.plain, scale: 2).resizable(resizingMode: .tile)
                .frame(width: size.width, height: (top / tile).rounded(.up) * tile).offset(y: -PanelKnit.bandHeight)
            Image(decorative: cloth.band, scale: 2).resizable(resizingMode: .tile)
                .frame(width: size.width, height: CGFloat(cloth.band.height) / 2).offset(y: CGFloat(cloth.band.height) / 2 - h * 2 - PanelKnit.bandHeight)
            HStack(spacing: 0) { ForEach(0..<heads, id: \.self) { _ in Image(decorative: cloth.head, scale: 2) } }.fixedSize()
                .frame(width: CGFloat(wide) * w, alignment: .leading).clipped()
                .offset(x: CGFloat((cols - wide) / 2) * w, y: h * 10 - PanelKnit.bandHeight)
        }
        .frame(width: size.width, height: size.height, alignment: .bottomLeading).clipped().accessibilityHidden(true)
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
