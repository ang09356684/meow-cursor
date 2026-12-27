import SwiftUI
import simd

// 放大看大貓：看多近、看哪裡，和旁邊的按鈕。每一頁都能用，畫花紋時也一樣。最小就是整隻。

/// 一按就到的地方。自己放大或移動過就都不是
enum PanelLook: String, CaseIterable { case whole, head, body; var title: String { tr("paint.view.\(rawValue)") } }

/// 看大貓的鏡頭。長度的單位跟骨架一樣，1 是貓的站高
struct PanelLens {
    /// 最多放大幾倍：花紋的邊緣還清楚，一隻眼睛約佔畫面一半。再大只看得到一片毛色
    static let most: Float = 8
    /// 放大時畫布上緣讓給貓名、下緣讓給角度按鈕，少用這兩段（pt）
    static let lid: Float = 16, trim: Float = 34
    /// 看得到的那一塊的中心，離畫布中心多遠（1 是畫布的寬）
    static let middle = V2(0, (trim - lid) / 2 / Framing.side)

    /// 現在放大幾倍、要到幾倍
    var scale: Float = 1, goal: Float = 1
    /// 換地方看時，鏡頭還差多遠
    var slip = V2()
    /// 跟著骨架的哪一點（6–8 脊椎、9 頭）、離它多遠。方向照貓自己的，轉動貓時還是看著同一個部位
    private var bone = 7, away = V3()
    /// 那一點放在畫布的哪裡
    private var spot = V2()

    var moving: Bool { scale != goal || slip != V2() }

    /// 讓畫面上的 p 固定在畫布的 s
    mutating func aim(_ p: V2, at s: V2, _ rig: Rig, yaw: Float) {
        bone = (6...9).min { simd_distance(rig.screen($0), p) < simd_distance(rig.screen($1), p) }!
        let d = p - rig.screen(bone); away = PanelLens.turned(V3(d.x, 0, d.y / Rig.cosB), -yaw); spot = s
    }
    /// 看骨架的一點，up 是往上多高
    mutating func aim(bone i: Int, up: Float) { bone = i; away = V3(0, 0, up / Rig.cosB); spot = PanelLens.middle }
    /// 畫布中心現在該對著哪裡
    func center(_ rig: Rig, yaw: Float, span: Float) -> V2 { rig.screen(bone) + Rig.project(PanelLens.turned(away, yaw)) - spot * span }

    mutating func step(_ dt: Float) {
        let k = 1 - exp(-dt * 12)
        scale = abs(log(goal / scale)) < 0.004 ? goal : exp(lerp(log(scale), log(goal), k))
        slip = simd_length(slip) < 0.0005 ? V2() : slip * (1 - k)
    }
    private static func turned(_ v: V3, _ a: Float) -> V3 { V3(v.x * cos(a) - v.y * sin(a), v.x * sin(a) + v.y * cos(a), v.z) }
}

/// 大貓右邊的放大、縮小；放大之後多一顆看整隻
struct ZoomButtons: View {
    @ObservedObject var stage: PanelStage
    @Environment(\.panelTheme) private var theme
    static let width: CGFloat = 40

    var body: some View {
        let whole = stage.look == .whole
        VStack(spacing: 0) {
            button("plus", tr("zoom.in"), "=", off: stage.closest) { stage.zoom(by: 1.5) }
            button("minus", tr("zoom.out"), "-", off: whole) { stage.zoom(by: 1 / 1.5) }
            if !whole { button("arrow.down.right.and.arrow.up.left", PanelLook.whole.title, "0", off: false) { stage.see(.whole) } }
        }
        .padding(.vertical, 4)
        .background(Color(theme.solid), in: Capsule())
        .overlay(Capsule().inset(by: 3).stroke(Color(theme.onSolid, 0.4), style: StrokeStyle(lineWidth: 1.2, lineCap: .round, dash: [4, 4])))
    }
    /// 到底時只變淡、不停用，不然用鍵盤按到底，選取的位置會跳掉
    private func button(_ icon: String, _ name: String, _ key: KeyEquivalent, off: Bool, _ go: @escaping () -> Void) -> some View {
        Button(action: go) {
            Image(systemName: icon).font(.system(size: 14, weight: .bold)).foregroundStyle(Color(theme.onSolid, off ? 0.35 : 1)).frame(width: Self.width, height: 40)
        }
        .buttonStyle(StickerStyle()).keyOperable(go).keyboardShortcut(key, modifiers: .command).help(name).accessibilityLabel(name)
    }
}
