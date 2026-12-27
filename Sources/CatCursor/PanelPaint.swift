import AppKit
import simd
import SwiftUI

// 「調整毛色」頁的「畫花紋」：左邊的大貓變成畫布，右邊下半換成畫筆工具。做法見 docs/12_paint_coat.md。

/// 現在拿的筆
struct PaintBrush: Equatable {
    var color = "main", size = CoatPaint.size

    /// 滑桿的 0–1。細的那頭要調得比較準，所以用比例算
    var knob: Double {
        get { let r = CoatPaint.sizes; return Double(log(size / r.lowerBound) / log(r.upperBound / r.lowerBound)) }
        set { let r = CoatPaint.sizes; size = r.lowerBound * pow(r.upperBound / r.lowerBound, Float(min(1, max(0, newValue)))) }
    }
}

// MARK: - 畫布

/// 大貓變成畫布時的滑鼠：在貓身上是畫，在旁邊是轉動
final class PaintCanvas {
    private unowned let view: NSView
    private let stage: PanelStage, halo = CAShapeLayer(), ring = CAShapeLayer()
    private var stroke: CoatPaint.Stroke?, last: V2?, inside = false
    /// 最近一次畫出來的骨架。照畫面上看到的樣子算，貓還在轉也點得準
    var rig: Rig?

    init(_ view: NSView, _ stage: PanelStage) {
        self.view = view; self.stage = stage
        for (l, w) in [(halo, 3.5), (ring, 1.5)] as [(CAShapeLayer, CGFloat)] {
            l.lineWidth = w; l.zPosition = 3; l.isHidden = true; l.fillColor = nil; view.layer?.addSublayer(l)
        }
        halo.strokeColor = .white; ring.strokeColor = CGColor(srgbRed: 0.13, green: 0.10, blue: 0.10, alpha: 1)
    }
    var busy: Bool { stroke != nil }
    /// 滑鼠在畫布上（桌面的貓要讓開）
    func covers(_ p: CGPoint) -> Bool {
        guard stage.brush != nil, inside || busy, let w = view.window, w.isVisible else { return false }
        return busy || view.bounds.contains(view.convert(w.convertPoint(fromScreen: p), from: nil))
    }

    private var unit: CGFloat { max(1, view.bounds.width) / CGFloat(stage.span) }
    private func spot(_ e: NSEvent) -> V2 {
        let p = view.convert(e.locationInWindow, from: nil); return V2(Float((p.x - view.bounds.midX) / unit), Float((p.y - view.bounds.midY) / unit))
    }
    /// 放大時框外看不到，不能畫，拖了是轉動
    private func open(_ e: NSEvent) -> Bool {
        guard stage.look != .whole else { return true }
        let b = view.bounds, y = view.convert(e.locationInWindow, from: nil).y; return y > b.minY + CGFloat(PanelLens.trim) && y < b.maxY - CGFloat(PanelLens.lid)
    }
    /// 回傳有沒有點到貓；沒有的話是要轉動
    func down(_ e: NSEvent) -> Bool {
        guard let b = stage.brush, let rig, open(e) else { return false }
        let s = spot(e), skin = CoatSkin(rig)
        guard skin.hit(s) != nil else { return false }
        guard !CoatPaint.full(stage.coat) else { stage.full?(); return true }
        stage.hold(); stroke = CoatPaint.Stroke(color: b.color); last = nil; draw(to: s, skin); return true
    }
    func drag(_ e: NSEvent) { if let rig, open(e) { draw(to: spot(e), CoatSkin(rig)) } else { last = nil }; follow(e) }
    private func draw(to s: V2, _ skin: CoatSkin) {
        guard let b = stage.brush, stroke != nil else { return }
        if stroke!.drag(skin, from: last, to: s, radius: b.size) { stage.wet = stroke!.shapes }
        last = s
    }
    func up() {
        guard let s = stroke else { return }
        stroke = nil; last = nil
        if s.isEmpty { stage.wet = [] } else { stage.finish?(s) }
    }

    // MARK: 筆的圈圈

    func enter(_ on: Bool) { inside = on; if !on, !busy { show(nil) } }
    func follow(_ e: NSEvent) {
        guard stage.brush != nil else { return }
        let p = view.convert(e.locationInWindow, from: nil), on = busy || open(e) && rig.map { CoatSkin($0).hit(spot(e)) != nil } ?? false
        (on ? PaintCanvas.cross : NSCursor.openHand).set(); show(on ? p : nil)
    }
    /// 每一幀呼叫。滑鼠不在貓身上時，調粗細會先把圈圈放在正中間給你看多大
    func tick() {
        if stage.brush == nil { show(nil); inside = inside && !ring.isHidden; return }
        if stage.sample > 0, !inside { show(CGPoint(x: view.bounds.midX, y: view.bounds.midY)) } else if !inside, !busy { show(nil) } else if let p = place { show(p) }
    }
    private var place: CGPoint?
    private func show(_ p: CGPoint?) {
        place = p; ring.isHidden = p == nil; halo.isHidden = p == nil
        guard let p, let b = stage.brush else { return }
        let r = CGFloat(b.size) * unit, path = CGPath(ellipseIn: CGRect(x: p.x - r, y: p.y - r, width: r * 2, height: r * 2), transform: nil)
        CATransaction.begin(); CATransaction.setDisableActions(true); ring.path = path; halo.path = path; CATransaction.commit()
    }
    /// 圈圈中間的小十字
    private static let cross = NSCursor(image: NSImage(size: CGSize(width: 17, height: 17), flipped: false) { r in
        for (c, w) in [(NSColor.white, 3.0), (NSColor(srgbRed: 0.13, green: 0.10, blue: 0.10, alpha: 1), 1.2)] {
            let p = NSBezierPath(); p.lineWidth = w; p.lineCapStyle = .round
            p.move(to: CGPoint(x: r.midX - 5, y: r.midY)); p.line(to: CGPoint(x: r.midX + 5, y: r.midY))
            p.move(to: CGPoint(x: r.midX, y: r.midY - 5)); p.line(to: CGPoint(x: r.midX, y: r.midY + 5)); c.setStroke(); p.stroke()
        }
        return true
    }, hotSpot: CGPoint(x: 8.5, y: 8.5))
}

// MARK: - 工具

/// 還沒開始畫：一列說明和按鈕
struct PaintIntro: View {
    let start: () -> Void
    @Environment(\.panelTheme) private var theme
    var body: some View {
        HStack(spacing: PanelGap.s) {
            Text(tr("paint")).font(PanelType.hand(16))
            Text(tr("paint.note")).font(PanelType.note).foregroundStyle(Color(theme.soft)).lineLimit(2).fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
            Button(tr("paint.start"), action: start).buttonStyle(SeamStyle()).keyOperable(start)
        }
        .frame(height: 44)
    }
}

/// 畫筆工具：粗細、看哪裡、復原
struct PaintTools: View {
    @Binding var brush: PaintBrush
    /// 大貓現在看哪裡
    let look: PanelLook?, see: (PanelLook) -> Void
    let ink: V3, undoable: Bool, clearable: Bool
    let undo: () -> Void, clear: () -> Void, done: () -> Void
    @Environment(\.panelTheme) private var theme

    var body: some View {
        VStack(alignment: .leading, spacing: PanelGap.m) {
            VStack(alignment: .leading, spacing: 0) {
                Text(tr("paint.size")).font(PanelType.hand(16))
                PaintSize(value: brush.knob, ink: ink) { brush.knob = $0 }
            }
            HStack(spacing: PanelGap.s) {
                Text(tr("paint.view")).font(PanelType.hand(16)).padding(.trailing, PanelGap.xs)
                ForEach(PanelLook.allCases, id: \.self) { l in
                    let on = look == l, go = { see(l) }
                    Button(action: go) {
                        Text(l.title).font(PanelType.label).padding(.horizontal, PanelGap.m).frame(height: 38)
                            .background(Color(theme.ink, on ? 0.10 : 0), in: Capsule())
                            .overlay(Capsule(style: .circular).inset(by: 0.75).stroke(Color(on ? theme.ink : theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: on ? [] : [4, 4])))
                    }
                    .buttonStyle(StickerStyle()).keyOperable(go).accessibilityAddTraits(on ? .isSelected : [])
                }
            }
            .lineLimit(1)
            HStack(spacing: PanelGap.s) {
                Button(action: undo) { HStack(spacing: 6) { Image(systemName: "arrow.uturn.backward"); Text(tr("paint.undo")) } }
                    .buttonStyle(SeamStyle()).keyOperable(undo).keyboardShortcut("z", modifiers: .command).disabled(!undoable)
                Button(tr("paint.clear"), action: clear).buttonStyle(SeamStyle()).keyOperable(clear).disabled(!clearable)
                Spacer(minLength: 0)
                Button(tr("paint.done"), action: done).buttonStyle(SolidStyle()).keyOperable(done)
            }
            .padding(.top, PanelGap.xs)
        }
    }
}

/// 粗細滑桿：線從細到粗，把手就是筆的顏色
private struct PaintSize: View {
    let value: Double, ink: V3, set: (Double) -> Void
    @State private var hover = false
    @FocusState private var focused: Bool
    @EnvironmentObject private var input: PanelInput
    @Environment(\.panelTheme) private var theme
    private static let pad: CGFloat = 20

    private struct Wedge: Shape {
        func path(in r: CGRect) -> Path {
            Path { $0.addArc(center: CGPoint(x: r.maxX - 9, y: r.midY), radius: 9, startAngle: .degrees(-90), endAngle: .degrees(90), clockwise: false)
                $0.addArc(center: CGPoint(x: r.minX + 1.5, y: r.midY), radius: 1.5, startAngle: .degrees(90), endAngle: .degrees(270), clockwise: false); $0.closeSubpath() }
        }
    }
    var body: some View {
        GeometryReader { g in
            let w = g.size.width - Self.pad * 2, d = 12 + 24 * value
            ZStack(alignment: .leading) {
                Wedge().fill(Color(theme.ink, 0.14)).overlay(Wedge().stroke(Color(theme.ink, 0.45), lineWidth: 1)).padding(.horizontal, Self.pad - 6)
                SewingButton(fill: ink).frame(width: d, height: d).shadow(color: .black.opacity(hover ? 0.32 : 0.2), radius: hover ? 4 : 1.5, y: 1)
                    .position(x: Self.pad + w * value, y: g.size.height / 2)
            }
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { set(Double(($0.location.x - Self.pad) / w)) })
        }
        .frame(height: 44).onHover { hover = $0 }
        .focusable(interactions: .edit).focused($focused).focusEffectDisabled()
        .onKeyPress(keys: [.leftArrow, .downArrow]) { _ in set(value - 0.04); return .handled }
        .onKeyPress(keys: [.rightArrow, .upArrow]) { _ in set(value + 0.04); return .handled }
        .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(Color(theme.ink), lineWidth: 2).opacity(focused && input.keyboard ? 1 : 0).allowsHitTesting(false))
        .accessibilityElement().accessibilityLabel(tr("paint.size")).accessibilityValue("\(Int((value * 100).rounded()))%")
        .accessibilityAdjustableAction { set(value + ($0 == .increment ? 0.08 : -0.08)) }
    }
}
