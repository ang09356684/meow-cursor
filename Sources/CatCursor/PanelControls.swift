import AppKit
import SwiftUI

// 面板的控制項。貓會蓋住指標，所以每個都至少 44pt 高，滑過去的反應也做得明顯。

/// 最近一次是用鍵盤還是滑鼠；只有用鍵盤時才畫焦點框。
final class PanelInput: ObservableObject {
    /// 現在這一下是第幾次連按。不是滑鼠事件時讀 clickCount 會丟例外，所以先看種類。
    static var clicks: Int {
        guard let e = NSApp.currentEvent, [.leftMouseDown, .leftMouseDragged, .leftMouseUp].contains(e.type) else { return 1 }
        return e.clickCount
    }
    @Published var keyboard = false
    /// 在 Finder 打開的貓咪檔，等面板來拿
    @Published var files: [URL] = []
    private var monitor: Any?
    func start() {
        guard monitor == nil else { return }
        monitor = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .leftMouseDown]) { [weak self] e in
            let k = e.type == .keyDown
            if self?.keyboard != k { self?.keyboard = k }
            return e
        }
    }
    func stop() { if let m = monitor { NSEvent.removeMonitor(m) }; monitor = nil }
    deinit { stop() }
}

/// 讓控制項不必開系統的「鍵盤導覽」也能用 Tab 選到、用空白鍵或 Return 按下。
private struct KeyOperable: ViewModifier {
    let action: () -> Void, onFocus: () -> Void
    @FocusState private var focused: Bool
    @EnvironmentObject private var input: PanelInput
    @Environment(\.panelTheme) private var theme
    func body(content: Content) -> some View {
        Group {
            if NSApplication.shared.isFullKeyboardAccessEnabled { content } else {
                content.focusable(interactions: .edit).focusEffectDisabled()
                    .onKeyPress(keys: [.space, .return]) { _ in action(); return .handled }
            }
        }
        .focused($focused).onChange(of: focused) { if focused { onFocus() } }
        .overlay {
            RoundedRectangle(cornerRadius: 14).strokeBorder(Color(theme.ink), lineWidth: 2)
                .padding(-3).opacity(focused && input.keyboard ? 1 : 0).allowsHitTesting(false)
        }
    }
}
extension View {
    func keyOperable(_ action: @escaping () -> Void, onFocus: @escaping () -> Void = {}) -> some View { modifier(KeyOperable(action: action, onFocus: onFocus)) }
}

/// 貼紙：滑過去翹起來，按下去壓扁。
struct StickerStyle: ButtonStyle {
    var tilt: Double = -3
    @State private var hover = false
    @Environment(\.accessibilityReduceMotion) private var still
    func makeBody(configuration c: Configuration) -> some View {
        c.label
            .environment(\.lifted, hover)
            .contentShape(Rectangle())
            .scaleEffect(c.isPressed ? 0.94 : 1)
            .onHover { hover = $0 }
            .animation(still ? nil : .spring(duration: 0.22, bounce: 0.4), value: hover)
            .animation(still ? nil : .easeOut(duration: 0.08), value: c.isPressed)
    }
}
private struct LiftedKey: EnvironmentKey { static let defaultValue = false }
extension EnvironmentValues { var lifted: Bool { get { self[LiftedKey.self] } set { self[LiftedKey.self] = newValue } } }

/// 滑過去會翹起來的貼紙圖
struct StickerImage: View {
    let image: CGImage, size: CGSize
    var tilt: Double = -4
    @Environment(\.lifted) private var lifted
    @Environment(\.panelTheme) private var theme
    var body: some View {
        Image(decorative: image, scale: 1).resizable().interpolation(.high)
            .frame(width: size.width, height: size.height)
            .rotationEffect(.degrees(lifted ? tilt : 0)).scaleEffect(lifted ? 1.09 : 1)
            .shadow(color: .black.opacity(theme.dark ? 0.5 : lifted ? 0.26 : 0.16), radius: lifted ? 5 : 1.5, y: lifted ? 4 : 1)
    }
}

/// 主要按鈕：實心色塊
struct SolidStyle: ButtonStyle {
    @State private var hover = false
    @Environment(\.panelTheme) private var theme
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(PanelType.label).foregroundStyle(Color(theme.onSolid))
            .padding(.horizontal, 20).frame(height: 48)
            .background(Color(theme.solid), in: Capsule())
            .overlay(Capsule().inset(by: 4).stroke(Color(theme.onSolid, hover ? 0.9 : 0.4), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [5, 4])))
            .scaleEffect(c.isPressed ? 0.95 : 1).contentShape(Capsule())
            .onHover { hover = $0 }
    }
}

/// 次要按鈕：只有縫線外框
struct SeamStyle: ButtonStyle {
    @State private var hover = false
    @Environment(\.isEnabled) private var enabled
    @Environment(\.panelTheme) private var theme
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(PanelType.label).foregroundStyle(Color(theme.ink)).lineLimit(1).fixedSize()
            .padding(.horizontal, PanelGap.m).frame(height: 44)
            .background(Color(theme.ink, hover && enabled ? 0.12 : 0), in: Capsule())
            .overlay(Capsule().inset(by: 2).stroke(Color(theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [5, 4])))
            .opacity(enabled ? 1 : 0.45).scaleEffect(c.isPressed ? 0.95 : 1).contentShape(Capsule())
            .onHover { hover = $0 }
    }
}

/// 開關：毛線球滾到右邊就是開，後面拖著線。
struct YarnToggleStyle: ToggleStyle {
    @State private var hover = false
    @Environment(\.accessibilityReduceMotion) private var still
    @Environment(\.panelTheme) private var theme
    func makeBody(configuration c: Configuration) -> some View {
        let flip = { c.isOn.toggle() }
        Button(action: flip) {
            HStack(spacing: PanelGap.m) {
                c.label.frame(maxWidth: .infinity, alignment: .leading)
                ZStack(alignment: .leading) {
                    Capsule().fill(Color(theme.ink, hover ? 0.16 : 0.09))
                    Capsule().inset(by: 1).stroke(Color(theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [4, 4]))
                    YarnThread(shape: SeamShape()).frame(width: 26, height: 8).offset(x: 9).opacity(c.isOn ? 1 : 0)
                    YarnBall(angle: c.isOn ? 2.4 : 0, on: c.isOn).frame(width: 30, height: 30).offset(x: c.isOn ? 31 : 3)
                }
                .frame(width: 64, height: 36)
            }
            .frame(minHeight: 44).contentShape(Rectangle())
        }
        .buttonStyle(.plain).onHover { hover = $0 }
        .animation(still ? nil : .spring(duration: 0.28, bounce: 0.25), value: c.isOn)
        .keyOperable(flip)
        .accessibilityRepresentation { Toggle(isOn: c.$isOn) { c.label } }
    }
}

/// 大小：從左邊的針織拉出一條線，線頭是毛線球。球本身會跟著變大。
struct YarnSlider: View {
    @Binding var value: Double
    let range: ClosedRange<Double>, home: Double
    /// 線往左延伸多少才碰到針織
    let lead: CGFloat
    @FocusState private var focused: Bool
    @State private var hover = false
    @EnvironmentObject private var input: PanelInput
    @Environment(\.panelTheme) private var theme
    private static let pad: CGFloat = 26
    /// 鍵盤按一下是 2%
    private var step: Double { home * 0.02 }

    private struct Line: Shape {
        let lead: CGFloat; var end: CGFloat
        var animatableData: CGFloat { get { end } set { end = newValue } }
        func path(in r: CGRect) -> Path {
            // 從針織邊緣垂下來，再拉直
            Path {
                $0.move(to: CGPoint(x: -lead - 6, y: r.midY - 20))
                $0.addCurve(to: CGPoint(x: min(20, end), y: r.midY), control1: CGPoint(x: -lead + 20, y: r.midY - 24), control2: CGPoint(x: -lead + 18, y: r.midY + 1))
                $0.addLine(to: CGPoint(x: end, y: r.midY))
            }
        }
    }
    private func set(_ v: Double) { value = min(range.upperBound, max(range.lowerBound, v)) }

    var body: some View {
        GeometryReader { g in
            let w = g.size.width - Self.pad * 2, k = (value - range.lowerBound) / (range.upperBound - range.lowerBound)
            let x = Self.pad + w * k, homeX = Self.pad + w * (home - range.lowerBound) / (range.upperBound - range.lowerBound)
            let d = 28 + 20 * k
            ZStack(alignment: .topLeading) {
                SeamShape().stroke(Color(theme.soft), style: StrokeStyle(lineWidth: 2, lineCap: .round, dash: [6, 6]))
                    .frame(width: max(0, g.size.width - x - 8)).offset(x: x)
                Circle().fill(Color(theme.soft)).frame(width: 9, height: 9).position(x: homeX, y: g.size.height / 2)
                YarnThread(shape: Line(lead: lead, end: x))
                YarnBall(angle: x / (d / 2)).frame(width: d, height: d)
                    .shadow(color: .black.opacity(hover ? 0.28 : 0.15), radius: hover ? 5 : 2, y: hover ? 3 : 1)
                    .scaleEffect(hover ? 1.08 : 1)
                    .position(x: x, y: g.size.height / 2)
            }
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { e in
                if PanelInput.clicks >= 2 { set(home); return }
                let v = range.lowerBound + Double((e.location.x - Self.pad) / w) * (range.upperBound - range.lowerBound)
                let p = v / home * 100
                set(abs(p - 100) < 3 ? home : p.rounded() / 100 * home)   // 每次 1%，靠近 100% 會吸住
            })
        }
        .frame(height: 52)
        .onHover { hover = $0 }
        .focusable(interactions: .edit).focused($focused).focusEffectDisabled()
        .onKeyPress(keys: [.leftArrow, .downArrow]) { _ in set(value - step); return .handled }
        .onKeyPress(keys: [.rightArrow, .upArrow]) { _ in set(value + step); return .handled }
        .overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Color(theme.ink), lineWidth: 2).opacity(focused && input.keyboard ? 1 : 0).allowsHitTesting(false))
        .accessibilityElement()
        .accessibilityLabel(tr("size.cat")).accessibilityValue("\(Int((value / home * 100).rounded()))%")
        .accessibilityAdjustableAction { set(value + ($0 == .increment ? step * 2 : -step * 2)) }
    }
}

/// 點擊點標記：直接用桌面的畫法放大，看到的就是會出現的樣子
struct MarkerIcon: View {
    let style: MarkerStyle
    @Environment(\.panelTheme) private var theme
    var body: some View {
        Canvas { g, s in
            if style == .none {
                let r = CGRect(x: s.width / 2 - 12, y: s.height / 2 - 12, width: 24, height: 24)
                g.stroke(Path(ellipseIn: r), with: .color(Color(theme.soft)), style: StrokeStyle(lineWidth: 2, lineCap: .round, dash: [4, 5]))
            } else if style == .arrow {
                let im = NSCursor.arrow.image, k = 27 / Self.arrow.height   // 只看有畫的那一塊，才會在正中間
                g.draw(Image(nsImage: im), in: CGRect(x: s.width / 2 - Self.arrow.midX * k, y: s.height / 2 - Self.arrow.midY * k, width: im.size.width * k, height: im.size.height * k))
            } else {
                g.withCGContext { c in
                    let k: CGFloat = 1.8
                    c.translateBy(x: s.width / 2, y: s.height / 2); c.scaleBy(x: k, y: -k)
                    Marker.draw(in: c, frame: CatFrame(), style: style, yarn: PanelKnit.cg(theme.yarn), scale: 58)
                }
            }
        }
        .frame(width: 56, height: 40).accessibilityHidden(true)
    }
    /// 系統箭頭的圖裡有畫的範圍，y 往下
    private static let arrow: CGRect = {
        let im = NSCursor.arrow.image, w = Int(im.size.width), h = Int(im.size.height), all = CGRect(origin: .zero, size: im.size)
        guard let c = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue), let d = c.data else { return all }
        NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(cgContext: c, flipped: false)
        im.draw(in: all); NSGraphicsContext.restoreGraphicsState()
        var r = CGRect.null
        for y in 0..<h { for x in 0..<w where d.load(fromByteOffset: y * c.bytesPerRow + x * 4 + 3, as: UInt8.self) > 128 { r = r.union(CGRect(x: x, y: y, width: 1, height: 1)) } }
        return r.isNull ? all : r
    }()
}
extension MarkerStyle {
    var title: String { tr("marker.\(self)") }
}
