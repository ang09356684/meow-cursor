import AppKit
import SwiftUI

/// 面板的顏色、字級、間距。顏色全部從選中的貓算出來，加新貓不用另外配色。
struct PanelTheme: Equatable {
    /// 右半邊的紙、紙上的字、次要的字
    let page: V3, ink: V3, soft: V3
    /// 針織底（毛線色）與上面的字
    let knit: V3, onKnit: V3
    /// 貓主色的針織帶、上面的字、帶子上的花樣
    let band: V3, onBand: V3, cream: V3
    /// 主要按鈕
    let solid: V3, onSolid: V3
    /// 毛線本身、毛線的深色邊（跟背景要分得開）
    let yarn: V3, yarnEdge: V3
    let dark: Bool

    init(_ c: Coat, dark: Bool) {
        self.dark = dark
        let base = Coat.rgb(c.colors["base"] ?? "#FBF7F3"), main = Coat.rgb(c.colors["main"] ?? "#333333"), yarn = Coat.rgb(c.yarn)
        let black = V3(0.075, 0.062, 0.058), kraft = V3(0.90, 0.82, 0.73)
        let deep = PanelTheme.mix(main, black, 0.78)
        self.yarn = yarn
        if dark {
            page = PanelTheme.mix(PanelTheme.mix(black, main, 0.10), base, 0.035)
            ink = PanelTheme.push(PanelTheme.mix(base, page, 0.05), on: page, to: 7); soft = PanelTheme.push(PanelTheme.mix(base, page, 0.34), on: page, to: 4.6)
            knit = PanelTheme.mix(yarn, black, 0.60); onKnit = PanelTheme.readable(on: knit, base, black)
            band = PanelTheme.mix(main, black, PanelTheme.lum(main) > 0.1 ? 0.45 : 0.15); onBand = PanelTheme.readable(on: band, base, black)
        } else {
            // 底色調得很鮮豔時，紙只留一點那個顏色
            let vivid = min(1, max(0, max(base.x, base.y, base.z) - min(base.x, base.y, base.z) - 0.2) * 1.4), paper = PanelTheme.mix(base, V3(0.98, 0.97, 0.95), vivid * 0.88)
            // 底色調得很深時，紙還是要淺色
            page = PanelTheme.push(PanelTheme.mix(PanelTheme.mix(paper, kraft, 0.30), main, 0.015), on: V3(0, 0, 0), to: 12)
            ink = PanelTheme.push(deep, on: page, to: 7); soft = PanelTheme.push(PanelTheme.mix(ink, page, 0.30), on: page, to: 4.6)
            knit = yarn; onKnit = PanelTheme.readable(on: knit, deep, base)
            band = main; onBand = PanelTheme.readable(on: main, base, deep)
        }
        // 整隻同色的貓，帶子上的小貓頭要深一點才看得到
        let strip = band; cream = PanelTheme.contrast(base, strip) >= 1.25 ? base : PanelTheme.mix(strip, PanelTheme.lum(strip) > 0.35 ? black : V3(1, 1, 1), 0.28)
        // 主色跟底色太接近時（黑貓配深色模式）改用淺色按鈕，都不行就用字的顏色
        let paper = page; solid = [main, base].first { PanelTheme.contrast($0, paper) >= (dark ? 3 : 1.8) } ?? ink
        onSolid = PanelTheme.readable(on: solid, base, deep)
        var e = yarn, k: Float = 0
        let toward = dark ? V3(1, 1, 1) : deep
        while PanelTheme.contrast(e, page) < 3, k < 1 { k += 0.05; e = PanelTheme.mix(yarn, toward, k) }
        yarnEdge = dark && PanelTheme.contrast(yarn, page) >= 3 ? PanelTheme.mix(yarn, black, 0.45) : e
    }

    /// 針織上按鈕的底：半透明的一塊。跟布太像時改用字的顏色
    func patch(_ on: Bool) -> Color {
        let c = dark ? page : PanelTheme.lum(onKnit) > 0.4 ? V3(0, 0, 0) : V3(1, 1, 1)
        return PanelTheme.contrast(c, knit) < 1.3 ? Color(onKnit, on ? 0.30 : 0.12) : Color(c, on ? 0.62 : 0.28)
    }

    static func mix(_ a: V3, _ b: V3, _ t: Float) -> V3 { a + (b - a) * t }
    static func lum(_ c: V3) -> Float {
        func f(_ x: Float) -> Float { x <= 0.04045 ? x / 12.92 : pow((x + 0.055) / 1.055, 2.4) }
        return 0.2126 * f(c.x) + 0.7152 * f(c.y) + 0.0722 * f(c.z)
    }
    static func contrast(_ a: V3, _ b: V3) -> Float {
        let x = lum(a) + 0.05, y = lum(b) + 0.05; return max(x, y) / min(x, y)
    }
    /// 兩色選比較清楚的，還不夠就再推深或推淺
    static func readable(on bg: V3, _ a: V3, _ b: V3) -> V3 { push(contrast(a, bg) >= contrast(b, bg) ? a : b, on: bg, to: 4.6) }
    private static func push(_ c: V3, on bg: V3, to goal: Float) -> V3 {
        // 原本的方向推到底也不夠時，換另一個方向
        let ends = lum(c) > lum(bg) ? [V3(1, 1, 1), V3(0, 0, 0)] : [V3(0, 0, 0), V3(1, 1, 1)]
        let end = contrast(ends[0], bg) >= min(goal, contrast(ends[1], bg)) ? ends[0] : ends[1]
        var out = c, k: Float = 0
        while contrast(out, bg) < goal, k < 1 { k += 0.05; out = mix(c, end, k) }
        return out
    }
}

extension Color {
    init(_ c: V3, _ a: Double = 1) { self.init(.sRGB, red: Double(c.x), green: Double(c.y), blue: Double(c.z), opacity: a) }
}

/// 字只有四級，間距是 4 的倍數。
enum PanelType {
    /// 每種語言的手寫字型與字級倍率，粗細都挑接近的。前面的沒裝就用後面的，都沒有就用系統圓體
    private static let hands: [Language: [(name: String, scale: CGFloat)]] = {
        let latin: [(String, CGFloat)] = [("ChalkboardSE-Bold", 0.92), ("Noteworthy-Bold", 0.95)]
        return [.zh: [("HannotateTC-W7", 1), ("STYuanti-TC-Bold", 1)], .hans: [("HannotateSC-W7", 1), ("STYuanti-SC-Bold", 1)], .ja: [("TsukuBRdGothic-Bold", 1), ("HiraMaruProN-W4", 1)],
                .ko: [("BMJUAOTF", 1.05), ("AppleSDGothicNeo-Bold", 1)], .th: [("SukhumvitSet-Bold", 1), ("Thonburi-Bold", 0.95)], .en: latin, .es: latin]
    }()
    /// 貓名和小標用手寫體，其他用系統字。貓名是使用者取的，可能跟介面不同語言，所以傳進來挑一個每個字都有的字型
    static func handFont(_ size: CGFloat, _ name: String? = nil) -> NSFont {
        let now = L10n.language, order = [now] + (name == nil ? [] : Language.allCases.filter { $0 != now })
        for l in order { for h in hands[l]! {
            guard let f = NSFont(name: h.name, size: size * h.scale) else { continue }
            if let name, !covers(f, name) { continue }
            return f
        } }
        let f = NSFont.systemFont(ofSize: size, weight: .bold)
        return f.fontDescriptor.withDesign(.rounded).flatMap { NSFont(descriptor: $0, size: size) } ?? f
    }
    private static func covers(_ f: NSFont, _ s: String) -> Bool {
        let u = Array(s.utf16); var g = [CGGlyph](repeating: 0, count: u.count)
        return CTFontGetGlyphsForCharacters(f, u, &g, u.count)
    }
    static func hand(_ size: CGFloat, _ name: String? = nil) -> Font { Font(handFont(size, name)) }
    static var title: Font { hand(22) }
    static let label = Font.system(size: 14, weight: .semibold), note = Font.system(size: 12, weight: .regular)

    static func width(_ s: String, _ f: NSFont) -> CGFloat { ceil(NSAttributedString(string: s, attributes: [.font: f]).size().width) }
    /// 一欄名稱要留多寬：照這個語言最長的那個，介於 least 和 most 之間。hand 是手寫體的字級，不寫就是 label
    static func room(_ texts: [String], hand: CGFloat? = nil, gap: CGFloat = 4, _ limits: ClosedRange<CGFloat>) -> CGFloat {
        let f = hand.map { handFont($0) } ?? .systemFont(ofSize: 14, weight: .semibold)
        return min(limits.upperBound, max(limits.lowerBound, (texts.map { width($0, f) }.max() ?? 0) + gap))
    }
}
enum PanelGap { static let xs: CGFloat = 4, s: CGFloat = 8, m: CGFloat = 16, l: CGFloat = 24, xl: CGFloat = 32 }

private struct PanelThemeKey: EnvironmentKey {
    static let defaultValue = PanelTheme(Coat(id: "", name: "", order: nil, colors: [:], eye: "#000000", nose: "#000000",
                                              earInner: "#000000", yarn: "#F08DB3", shapes: []), dark: false)
}
extension EnvironmentValues {
    var panelTheme: PanelTheme {
        get { self[PanelThemeKey.self] } set { self[PanelThemeKey.self] = newValue }
    }
}
