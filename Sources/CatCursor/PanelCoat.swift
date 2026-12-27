import SwiftUI

// 「調整毛色」頁：上面選要改哪個顏色、中間挑顏色、下面開關每一塊花色。

// MARK: - 資料

extension Coat {
    /// 畫出來長什麼樣子的全部因素，縮圖快取用
    struct Style: Equatable { var shape: Physique, look: Look, details: [String] }
    var style: Style { Style(shape: homePhysique, look: look, details: [eye, eyeR ?? eye, nose, earInner, yarn, collar ?? "", bell == true ? color("bell") : ""]) }

    /// Renderer 每個 id 會留一套貼圖（約 50 MB），縮圖用共用的 id 畫，才不會每隻都留一套
    func borrowed(_ slot: String = "panel-scratch") -> Coat { var c = self; c.id = slot; return c }

    /// 畫花紋時的樣子：用另一份貼圖，還沒畫完的不會影響桌面的貓。項圈先拿掉，才不會擋住要畫的地方
    var forPainting: Coat {
        var c = borrowed("panel-paint"); c.collar = nil
        // 這隻貓原本沒有的顏色先補上，正在畫的那一筆才找得到顏色
        for (k, v) in CoatPaint.spare where c.colors[k] == nil { c.colors[k] = v }
        return c
    }

    func shows(_ group: String) -> Bool { !(hidden ?? []).contains(group) }
    /// 這一塊用的顏色
    func hex(of group: String) -> String { shapes.first { $0.group == group }.map { color($0.color) } ?? color("main") }
    /// 從哪個方向看得到這一塊
    func facing(_ group: String) -> PanelFacing {
        guard let s = shapes.first(where: { $0.group == group }) else { return .front }
        let p = s.pts ?? s.line ?? [], n = Float(max(1, p.count))
        // 頭的第一個數字是方位角，超過 180 是繞到另一邊
        if s.part == "head" { return p.reduce(0) { $0 + abs($1[0]) } / n > 110 ? .back : .front }
        let u = p.reduce(0) { $0 + min(1.2, max(0, $1[0])) } / n, v = p.reduce(0) { $0 + min(180, max(-180, $1[1])) } / n
        switch s.part {
        case "earL", "earR": return .front
        case "legFL", "legHL", "tail": return .left
        case "legFR", "legHR": return .right
        default: return abs(v) > 110 && u > 0.7 ? .front : abs(v) < 12 ? .back : v > 0 ? .left : .right
        }
    }
}

extension Settings {
    /// 改毛色。跟原本一樣的項目會拿掉，全部一樣就不留紀錄。cat 要用還沒套設定的。
    private func edit(_ cat: Coat, _ change: (inout CoatEdit) -> Void) {
        var e = coatEdits[cat.id] ?? CoatEdit(); change(&e)
        // 右眼沒有自己的顏色時跟著左眼，所以要跟改過的左眼比
        let right = cat.eyeR ?? e.colors["eye"] ?? cat.eye
        e.colors = e.colors.filter { $0.value.uppercased() != ($0.key == "eyeR" ? right : cat.color($0.key)).uppercased() }
        if let h = e.hidden, Set(h) == Set(cat.hidden ?? []) { e.hidden = nil }
        if e.painted?.isEmpty == true { e.painted = nil }
        if e.wear == cat.wear { e.wear = nil }
        let next = e.isEmpty ? nil : e
        if coatEdits[cat.id] != next { coatEdits[cat.id] = next }
    }
    /// hex 是 nil 就還原這個顏色
    /// eye 是兩眼一起，eyeL、eyeR 只改一眼
    func paint(_ cat: Coat, _ id: String, _ hex: String?) {
        edit(cat) { e in
            switch id {
            case "eye": e.colors["eye"] = hex; e.colors["eyeR"] = cat.eyeR == nil ? nil : hex
            case "eyeL": e.colors["eyeR"] = e.colors["eyeR"] ?? cat.eyeR ?? e.colors["eye"] ?? cat.eye; e.colors["eye"] = hex
            case "eyeR": e.colors["eyeR"] = hex ?? cat.color("eyeR")
            // 沒戴的時候挑顏色，就是要戴
            case "collar": e.colors[id] = hex; if hex != nil, (e.wear ?? cat.wear) == .off { e.wear = .band }
            default: e.colors[id] = hex
            }
        }
    }
    func wear(_ cat: Coat, _ w: CollarWear) { edit(cat) { $0.wear = w } }
    /// 換掉所有用畫筆畫的花紋
    func draw(_ cat: Coat, _ painted: [Coat.Shape]) { edit(cat) { $0.painted = painted } }
    func painted(_ cat: Coat) -> [Coat.Shape] { coatEdits[cat.id]?.painted ?? [] }
    func flip(_ cat: Coat, _ group: String) {
        edit(cat) { e in
            var h = e.hidden ?? cat.hidden ?? []
            if let i = h.firstIndex(of: group) { h.remove(at: i) } else { h.append(group) }
            e.hidden = h.sorted()
        }
    }
}

/// 色調、濃淡、明暗，都是 0–1
struct HSB: Equatable {
    var h = 0.0, s = 0.0, b = 0.0
    init(_ h: Double, _ s: Double, _ b: Double) { self.h = h; self.s = s; self.b = b }
    init(hex: String) {
        let c = Coat.rgb(hex), r = Double(c.x), g = Double(c.y), u = Double(c.z), top = max(r, g, u), d = top - min(r, g, u)
        b = top; s = top > 0 ? d / top : 0
        guard d > 0 else { return }
        let k = top == r ? (g - u) / d : top == g ? (u - r) / d + 2 : (r - g) / d + 4
        h = (k < 0 ? k + 6 : k) / 6
    }
    private var rgb: [Double] {
        [5.0, 3, 1].map { n in let k = (n + h * 6).truncatingRemainder(dividingBy: 6); return b - b * s * max(0, min(k, 4 - k, 1)) }
    }
    var hex: String { "#" + rgb.map { String(format: "%02X", Int(($0 * 255).rounded())) }.joined() }
    var color: Color { let c = rgb; return Color(.sRGB, red: c[0], green: c[1], blue: c[2]) }
}

/// 常見的貓毛色。名稱是翻譯檔裡「color.」後面的部分
enum CatPalette {
    typealias Tone = (name: String, hex: String)
    static let fur: [Tone] = [("snow", "#FBF8F4"), ("cream", "#F1E2CB"), ("silver", "#BFC1C5"), ("bluegray", "#8A919C"), ("charcoal", "#55575F"), ("black", "#29262B"),
                              ("apricot", "#EDBE88"), ("orange", "#DE9A56"), ("rust", "#B4682B"), ("sand", "#A98D6C"), ("chocolate", "#54423A")]
    static let eye: [Tone] = [("amber", "#C48E3E"), ("gold", "#E2B53C"), ("copper", "#A8622C"), ("hazel", "#9C7A45"), ("chartreuse", "#B9B04A"), ("grass", "#8FB26A"),
                              ("emerald", "#4F9B78"), ("teal", "#5AA6A6"), ("sky", "#6FA6D2"), ("sapphire", "#4C78B8"), ("slate", "#8FA3B5")]
    static let skin: [Tone] = [("palepink", "#F2C4BE"), ("pink", "#E99A9C"), ("coral", "#E58C88"), ("peach", "#DDA79C"), ("brick", "#C0695E"), ("rosebrown", "#A67E78"),
                               ("mauve", "#8C7078"), ("coffee", "#6B5049"), ("darkbrown", "#4B3A36"), ("charcoal", "#4A464C"), ("black", "#2E2A2D")]
    static let yarn: [Tone] = [("hotpink", "#F08DB3"), ("red", "#E2574C"), ("orange", "#F2A65A"), ("yellow", "#F3C64B"), ("grass", "#7CC47F"), ("mint", "#7FC8A9"),
                               ("sky", "#8CC8EE"), ("blue", "#5B8DD6"), ("purple", "#B79BE0"), ("beige", "#E9D9C0"), ("gray", "#9BA0A8")]
    /// 鈴鐺：三種金屬色，加上毛線球那幾種
    static let bell: [Tone] = [("gold", Coat.bellGold), ("silver", "#CDD2DA"), ("copper", "#D08A5B")] + yarn.filter { !["yellow", "beige", "gray"].contains($0.name) }
    static func tones(_ id: String) -> [Tone] {
        switch id { case "eye": return eye; case "nose", "earInner": return skin; case "yarn", "collar": return yarn; case "bell": return bell; default: return fur }
    }
}

/// 拖曳時合併更新：最多每 gap 秒做一次，最後一次一定會做。
final class Throttle: ObservableObject {
    /// 重畫一套花紋約 15 ms，一秒 20 次
    static let gap = 0.05
    private var last: CFTimeInterval = 0, waiting: (() -> Void)?
    func run(_ f: @escaping () -> Void) {
        let now = CACurrentMediaTime(), left = Self.gap - (now - last)
        if waiting != nil { waiting = f; return }
        if left <= 0 { last = now; f(); return }
        waiting = f
        DispatchQueue.main.asyncAfter(deadline: .now() + left) { [weak self] in self?.flush() }
    }
    func flush() { if let f = waiting { waiting = nil; last = CACurrentMediaTime(); f() } }
}

// MARK: - 頁面

enum PaintStep { case start, undo, clear, done }

/// 正在改哪一眼。左右是貓自己的左右，跟花色的名稱一樣；rawValue 是 Settings.paint 用的名稱
enum EyeSide: String, CaseIterable {
    case both = "eye", left = "eyeL", right = "eyeR"
    var title: String { tr("eyes.\(self)") }
    /// 給 VoiceOver 念的。有些語言的「左」跟轉方向的按鈕一樣
    var spoken: String { "\(tr("swatch.eye")) \(title)" }
    /// 兩眼不同色的貓，一開始先改左眼，才不會一碰就變成同色
    static func start(_ c: Coat) -> EyeSide { c.eyeR == nil ? .both : .left }
}

struct CoatPage: View {
    /// 還沒套設定的貓
    let cat: Coat, mine: Bool, removable: Bool
    @ObservedObject var settings: Settings
    /// 正在拖顏色滑桿；這時候主題色和小圖先不動
    @Binding var dragging: Bool
    /// 正在畫花紋時拿的筆
    @Binding var brush: PaintBrush?
    let look: PanelLook?, see: (PanelLook) -> Void
    let undoable: Bool, paint: (PaintStep) -> Void
    /// 大貓轉到哪一面；true 是放大時要先回到整隻，不然不一定看得到
    let turn: (PanelFacing, Bool) -> Void, rename: (String) -> Void, remove: () -> Void, export: () -> Void
    var still = false
    /// 正在改哪個顏色
    @State var picked = "main"
    @State var side: EyeSide
    @StateObject private var pen = Throttle()
    @Environment(\.panelTheme) private var theme

    var body: some View {
        let now = settings.dressed(cat), swatches = brush == nil ? now.swatches : cat.inks
        let part = swatches.first { $0.id == brush?.color ?? picked } ?? swatches.first { $0.id == "main" } ?? swatches[0]
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 0) { ForEach(swatches) { patch($0, now: now, on: $0.id == part.id, count: swatches.count).frame(maxWidth: .infinity) } }
            let eyes = part.id == "eye", key = eyes ? side.rawValue : part.id
            ToneEditor(part: part, hex: now.color(key).uppercased(), same: !changed(key, now) || key == "collar" && now.wear == .off, side: eyes ? Binding { side } set: { pen.flush(); side = $0 } : nil,
                       wear: part.id == "collar" ? Binding { now.wear } set: { pen.flush(); settings.wear(cat, $0) } : nil,
                       dragging: $dragging, pen: pen, still: still) { settings.paint(cat, key, $0) }
                .id(cat.id + key).padding(.top, PanelGap.s)
            seam
            if brush != nil {
                PaintTools(brush: Binding { brush ?? PaintBrush() } set: { brush = $0 }, look: look, see: see, ink: Coat.rgb(now.color(part.id)), undoable: undoable, clearable: !settings.painted(cat).isEmpty,
                           undo: { paint(.undo) }, clear: { paint(.clear) }, done: { paint(.done) })
            } else {
                PaintIntro { pen.flush(); paint(.start) }
                // 照片描的貓和白貓沒有可以開關的花色，整區不顯示
                if !cat.groups.isEmpty { parts(now).padding(.top, PanelGap.xs) }
            }
            if mine, brush == nil {
                Spacer(minLength: 0)
                CatOwner(name: cat.name, removable: removable, still: still, rename: rename, remove: remove, export: export).id(cat.id)
            }
        }
        .onChange(of: cat.id) { pen.flush(); side = .start(settings.dressed(cat)) }
    }
    private func changed(_ id: String, _ now: Coat) -> Bool {
        (id == "eye" ? ["eyeL", "eyeR"] : [id]).contains { now.color($0).uppercased() != cat.color($0).uppercased() }
    }

    private var seam: some View {
        SeamShape().stroke(Color(theme.soft, 0.7), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [6, 6]))
            .frame(height: 2).padding(.vertical, 10).accessibilityHidden(true)
    }

    // MARK: 選要改的顏色

    private func patch(_ s: Coat.Swatch, now: Coat, on: Bool, count: Int) -> some View {
        let tight = count > 8, hex = now.color(s.id), bare = s.id == "collar" && now.collar == nil, changed = s.id == "collar" && now.wear != cat.wear || changed(s.id, now)
        let go = { pen.flush(); if brush != nil { brush?.color = s.id; return }; if s.id == "eye", picked != "eye" { side = .start(now) }; picked = s.id; if ["eye", "nose", "earInner", "smudge"].contains(s.id) { turn(.front, false) } }
        return Button(action: go) {
            VStack(spacing: PanelGap.xs) {
                // 面對面看，貓的右眼在左邊
                FabricPatch(color: Coat.rgb(s.id == "eye" ? now.color("eyeR") : hex), right: s.id == "eye" && now.eyeR != nil ? Coat.rgb(hex) : nil, bare: bare).frame(width: min(42, PanelView.pageRoom / CGFloat(count) - 8), height: 36)
                    .overlay(alignment: .topTrailing) { if changed { Circle().fill(Color(theme.ink)).stroke(Color(theme.page), lineWidth: 1.5).frame(width: 8, height: 8).padding(3) } }
                Text(s.title).font(PanelType.note.weight(on ? .semibold : .regular)).lineLimit(1).minimumScaleFactor(0.75)
            }
            .padding(.vertical, 7).padding(.horizontal, tight ? 4 : 8)
            .overlay(YarnLoop(shown: on))
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityLabel(tr("swatch.named", s.title)).accessibilityValue(tr(changed ? "swatch.changed" : "swatch.original")).accessibilityAddTraits(on ? .isSelected : [])
    }

    // MARK: 開關花色

    @ViewBuilder private func parts(_ now: Coat) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: PanelGap.s) {
            Text(tr("markings")).font(PanelType.hand(16))
            Text(tr("markings.hint")).font(PanelType.note).foregroundStyle(Color(theme.soft))
        }
        FlowRow(gap: 6) { ForEach(cat.groups, id: \.self) { chip($0, now: now) } }.padding(.top, 6)
    }
    private func chip(_ g: String, now: Coat) -> some View {
        let on = now.shows(g), go = { pen.flush(); settings.flip(cat, g); turn(cat.facing(g), true) }
        return Button(action: go) {
            HStack(spacing: 5) {
                Circle().fill(Color(Coat.rgb(now.hex(of: g)), on ? 1 : 0)).overlay(Circle().stroke(Color(theme.ink, on ? 0.7 : 0.5), lineWidth: 1)).frame(width: 12, height: 12)
                Text(Coat.marking(g)).font(PanelType.label).foregroundStyle(Color(on ? theme.ink : theme.soft))
            }
            .padding(.horizontal, 10).frame(height: 34)
            .background(Color(theme.ink, on ? 0.10 : 0), in: Capsule())
            .overlay(Capsule(style: .circular).inset(by: 0.75).stroke(Color(on ? theme.ink : theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: on ? [] : [4, 4])))
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityLabel(Coat.marking(g)).accessibilityValue(tr(on ? "on" : "off")).accessibilityAddTraits(on ? .isSelected : [])
    }
}

/// 挑一個顏色：常見毛色、色碼、三條滑桿。自成一個 View，拖曳時才不用整頁重算。
struct ToneEditor: View {
    let part: Coat.Swatch
    /// 現在的顏色、是不是原本的
    let hex: String, same: Bool
    /// 眼睛才有：改兩眼還是其中一眼
    var side: Binding<EyeSide>?
    /// 項圈才有：不戴、戴、加鈴鐺
    var wear: Binding<CollarWear>?
    @Binding var dragging: Bool
    let pen: Throttle
    var still = false
    /// nil 就是還原
    let paint: (String?) -> Void
    /// 滑桿的位置。灰色沒有色調，只存色碼的話滑桿會跳掉
    @State private var tone = HSB(0, 0, 0)
    @State private var hovered: String?
    @Environment(\.panelTheme) private var theme

    var body: some View {
        let live = dragging || tone.hex == hex ? tone : HSB(hex: hex), tones = CatPalette.tones(part.id)
        func set(_ new: HSB) { tone = new; pen.run { paint(new.hex) } }
        func edit(_ on: Bool) { if on { tone = live }; dragging = on; if !on { pen.flush() } }
        let back = { pen.flush(); paint(nil) }
        return VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: PanelGap.s) {
                if let side { pills(side, title: \.title, spoken: \.spoken) } else if let wear { pills(wear, title: \.title, spoken: \.title) } else { Text(part.title).font(PanelType.hand(16)) }
                // 貓會蓋住指標旁邊，所以顏色名稱寫在這裡
                Text(hovered ?? (same && !dragging && wear == nil ? tr("tone.original") : nil) ?? tones.first { $0.hex == live.hex }.map { tr("color.\($0.name)") } ?? tr("tone.custom")).font(PanelType.note).foregroundStyle(Color(theme.soft))
                Spacer(minLength: 0)
                HexField(value: live.hex, still: still) { pen.flush(); paint($0) }
                Button(tr("tone.reset"), action: back).buttonStyle(SeamStyle()).keyOperable(back).disabled(same)
            }
            HStack(spacing: 0) {
                ForEach(tones, id: \.hex) { t in
                    let name = tr("color.\(t.name)"), go = { pen.flush(); paint(t.hex) }
                    Button(action: go) {
                        SewingButton(fill: Coat.rgb(t.hex)).frame(width: 34, height: 34).padding(3)
                            .overlay(Circle().stroke(Color(theme.ink), lineWidth: 2.5).opacity(live.hex == t.hex ? 1 : 0))
                            .frame(maxWidth: .infinity).frame(height: 46)
                    }
                    .buttonStyle(StickerStyle()).keyOperable(go).onHover { hovered = $0 ? name : hovered == name ? nil : hovered }
                    .accessibilityLabel(name).accessibilityAddTraits(live.hex == t.hex ? .isSelected : [])
                }
            }
            .padding(.vertical, 2)
            ToneSlider(title: tr("tone.hue"), value: live.h, track: (0...6).map { HSB(Double($0) / 6, 0.75, 0.9).color }, knob: Coat.rgb(live.hex), set: { set(HSB($0, live.s, live.b)) }, editing: edit)
            ToneSlider(title: tr("tone.saturation"), value: live.s, track: [HSB(live.h, 0, live.b).color, HSB(live.h, 1, live.b).color], knob: Coat.rgb(live.hex), set: { set(HSB(live.h, $0, live.b)) }, editing: edit)
            ToneSlider(title: tr("tone.brightness"), value: live.b, track: [HSB(live.h, live.s, 0).color, HSB(live.h, live.s, 1).color], knob: Coat.rgb(live.hex), set: { set(HSB(live.h, live.s, $0)) }, editing: edit)
        }
    }

    /// 一排選項，選一個
    private func pills<T: CaseIterable & Hashable>(_ pick: Binding<T>, title: KeyPath<T, String>, spoken: KeyPath<T, String>) -> some View {
        HStack(spacing: 6) {
            ForEach(Array(T.allCases), id: \.self) { e in
                let on = pick.wrappedValue == e, go = { pick.wrappedValue = e }
                Button(action: go) {
                    Text(e[keyPath: title]).font(PanelType.label).lineLimit(1).fixedSize().padding(.horizontal, 10).frame(height: 34)
                        .background(Color(theme.ink, on ? 0.10 : 0), in: Capsule())
                        .overlay(Capsule(style: .circular).inset(by: 0.75).stroke(Color(on ? theme.ink : theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: on ? [] : [4, 4])))
                }
                .buttonStyle(StickerStyle()).keyOperable(go).accessibilityLabel(e[keyPath: spoken]).accessibilityAddTraits(on ? .isSelected : [])
            }
        }
    }
}

/// 自己新增的貓：匯出、改名、刪除。刪除前先在原地問一次。
struct CatOwner: View {
    let name: String, removable: Bool
    var still = false
    let rename: (String) -> Void, remove: () -> Void, export: () -> Void
    @State private var draft = ""
    @State var asking = false
    @Environment(\.panelTheme) private var theme

    var body: some View {
        let clean = CatLibrary.clean(draft, or: name), save = { rename(clean); draft = clean }, no = { asking = false }, ask = { asking = true }
        VStack(spacing: 2) {
            HStack(spacing: PanelGap.s) {
                Text(tr("share")).font(PanelType.hand(16))
                Text(tr("share.hint")).font(PanelType.note).foregroundStyle(Color(theme.soft)).lineLimit(2).fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 0)
                Button(tr("export"), action: export).buttonStyle(SeamStyle()).keyOperable(export).accessibilityLabel(tr("export.named", name))
            }
            .frame(height: 48)
            HStack(spacing: PanelGap.s) {
                if asking {
                    VStack(alignment: .leading, spacing: 2) {
                        Text(tr("delete.ask", name)).font(PanelType.label)
                        Text(tr("delete.note")).font(PanelType.note).foregroundStyle(Color(theme.soft))
                    }
                    Spacer(minLength: 0)
                    Button(tr("cancel"), action: no).buttonStyle(SeamStyle()).keyOperable(no)
                    Button(tr("delete"), action: remove).buttonStyle(SolidStyle()).keyOperable(remove).accessibilityLabel(tr("delete.named", name))
                } else {
                    Text(tr("name")).font(PanelType.hand(16))
                    NameField(text: $draft, prompt: name, width: 160, still: still, submit: save)
                    Button(tr("name.save"), action: save).buttonStyle(SeamStyle()).keyOperable(save).disabled(clean == name)
                    Spacer(minLength: 0)
                    if removable { Button(tr("delete.cat"), action: ask).buttonStyle(SeamStyle()).keyOperable(ask) }
                }
            }
            .frame(height: 48).lineLimit(1)
        }
        .onAppear { draft = name }
    }
}

// MARK: - 零件

/// 一小塊有縫線的布
struct FabricPatch: View {
    let color: V3
    /// 右半邊不同色（異色瞳）
    var right: V3?
    /// 沒戴項圈：只有虛線框
    var bare = false
    @Environment(\.panelTheme) private var theme
    var body: some View {
        let line = PanelTheme.lum(color) > 0.35 ? V3(0, 0, 0) : V3(1, 1, 1)
        if bare {
            RoundedRectangle(cornerRadius: 9).inset(by: 0.75).stroke(Color(theme.soft), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [4, 4]))
        } else {
            RoundedRectangle(cornerRadius: 9).fill(LinearGradient(stops: [.init(color: Color(color), location: 0.5), .init(color: Color(right ?? color), location: 0.5)], startPoint: .leading, endPoint: .trailing))
                .overlay(RoundedRectangle(cornerRadius: 6).inset(by: 4).stroke(Color(line, 0.45), style: StrokeStyle(lineWidth: 1.2, lineCap: .round, dash: [3, 3])))
                .overlay(RoundedRectangle(cornerRadius: 9).stroke(Color(theme.ink, 0.45), lineWidth: 1))
        }
    }
}

/// 顏色滑桿：軌道就是會變成的顏色
struct ToneSlider: View {
    let title: String, value: Double, track: [Color], knob: V3
    let set: (Double) -> Void, editing: (Bool) -> Void
    @State private var grip: CGFloat?
    @State private var hover = false
    @FocusState private var focused: Bool
    @EnvironmentObject private var input: PanelInput
    @Environment(\.panelTheme) private var theme
    private static let pad: CGFloat = 14, size: CGFloat = 26
    private static var side: CGFloat { PanelType.room(["hue", "saturation", "brightness"].map { tr("tone.\($0)") }, 44...90) }

    var body: some View {
        HStack(spacing: 0) {
            Text(title).font(PanelType.label).lineLimit(1).minimumScaleFactor(0.7).frame(width: Self.side, alignment: .leading)
            GeometryReader { g in
                let w = g.size.width - Self.pad * 2, x = Self.pad + w * value
                ZStack(alignment: .leading) {
                    Capsule().fill(LinearGradient(colors: track, startPoint: .leading, endPoint: .trailing)).overlay(Capsule().stroke(Color(theme.ink, 0.45), lineWidth: 1))
                        .frame(height: 12).padding(.horizontal, Self.pad - 6)
                    SewingButton(fill: knob).frame(width: Self.size, height: Self.size)
                        .shadow(color: .black.opacity(hover || grip != nil ? 0.32 : 0.2), radius: hover ? 4 : 1.5, y: 1)
                        .scaleEffect(hover || grip != nil ? 1.14 : 1).position(x: x, y: g.size.height / 2)
                }
                .contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0).onChanged { e in
                    if grip == nil { grip = abs(e.startLocation.x - x) < Self.size * 0.7 ? x - e.startLocation.x : 0; editing(true) }
                    set(Double(min(1, max(0, (e.location.x + (grip ?? 0) - Self.pad) / w))))
                }.onEnded { _ in grip = nil; editing(false) })
            }
            .onHover { hover = $0 }
            .onDisappear { if grip != nil { grip = nil; editing(false) } }
        }
        .frame(height: 34)
        .focusable(interactions: .edit).focused($focused).focusEffectDisabled()
        .onKeyPress(keys: [.leftArrow, .downArrow]) { _ in set(max(0, value - 0.02)); return .handled }
        .onKeyPress(keys: [.rightArrow, .upArrow]) { _ in set(min(1, value + 0.02)); return .handled }
        .overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(Color(theme.ink), lineWidth: 2).opacity(focused && input.keyboard ? 1 : 0).allowsHitTesting(false))
        .accessibilityElement().accessibilityLabel(title).accessibilityValue("\(Int((value * 100).rounded()))%")
        .accessibilityAdjustableAction { set(min(1, max(0, value + ($0 == .increment ? 0.04 : -0.04)))) }
    }
}

/// 紙上的輸入框。截圖工具畫不出系統輸入框，所以截圖時放文字。
struct StitchField: View {
    @Binding var text: String
    let prompt: String, width: CGFloat
    var still = false
    let submit: () -> Void
    /// 離開輸入框時要做的事
    var leave: () -> Void = {}
    @FocusState private var focused: Bool
    @Environment(\.panelTheme) private var theme
    var body: some View {
        Group {
            if still { Text(text.isEmpty ? prompt : text).foregroundStyle(Color(text.isEmpty ? theme.soft : theme.ink)).frame(maxWidth: .infinity, alignment: .leading) } else {
                TextField("", text: $text, prompt: Text(prompt).foregroundStyle(Color(theme.soft))).textFieldStyle(.plain)
                    .foregroundStyle(Color(theme.ink)).tint(Color(theme.ink)).focused($focused).onSubmit(submit)
                    .onChange(of: focused) { if !focused { leave() } }
            }
        }
        .font(PanelType.label).lineLimit(1).padding(.horizontal, 12).frame(width: width, height: 44)
        // 點框裡的空白處也能開始打字。手勢要放在底色上，直接掛在輸入框會吃掉下一次點按鈕
        .background(RoundedRectangle(cornerRadius: 10).fill(Color(theme.ink, 0.06)).contentShape(Rectangle()).onTapGesture { focused = true })
        .overlay(RoundedRectangle(cornerRadius: 10).inset(by: 1).stroke(Color(focused ? theme.ink : theme.soft), style: StrokeStyle(lineWidth: focused ? 2 : 1.5, lineCap: .round, dash: focused ? [] : [5, 4])).allowsHitTesting(false))
    }
}

/// 名字。打注音時字數會暫時變多，所以不邊打邊截，只提示。
struct NameField: View {
    @Binding var text: String
    let prompt: String
    var width: CGFloat = 180
    var still = false
    let submit: () -> Void
    @Environment(\.panelTheme) private var theme
    var body: some View {
        let n = text.count, over = n > CatLibrary.nameLimit
        HStack(spacing: PanelGap.s) {
            StitchField(text: $text, prompt: prompt, width: width, still: still, submit: submit)
            Text(over ? tr("name.over", "\(CatLibrary.nameLimit)") : "\(n)/\(CatLibrary.nameLimit)").font(PanelType.note.weight(over ? .semibold : .regular).monospacedDigit())
                .foregroundStyle(Color(over ? theme.ink : theme.soft))
        }
        .fixedSize().accessibilityElement(children: .contain).accessibilityLabel(tr("name"))
    }
}

/// 色碼，可以貼上 #RRGGBB
struct HexField: View {
    let value: String
    var still = false
    let set: (String) -> Void
    @State private var text = ""
    static func parse(_ s: String) -> String? {
        let t = "#" + s.trimmingCharacters(in: .whitespacesAndNewlines).replacingOccurrences(of: "#", with: "").uppercased()
        return Coat.isHex(t) ? t : nil
    }
    private func commit() { if let h = HexField.parse(text) { if h != value { set(h) }; text = h } else { text = value } }
    var body: some View {
        StitchField(text: still ? .constant(value) : $text, prompt: "#RRGGBB", width: 104, still: still, submit: commit, leave: commit)
        .monospacedDigit().accessibilityLabel(tr("tone.code"))
        .onAppear { text = value }.onChange(of: value) { text = value }
    }
}

/// 一個接一個排，放不下就換行
struct FlowRow: Layout {
    var gap: CGFloat = 6
    private func place(_ width: CGFloat, _ subviews: Subviews) -> (points: [CGPoint], height: CGFloat) {
        var x: CGFloat = 0, y: CGFloat = 0, row: CGFloat = 0, out: [CGPoint] = []
        for v in subviews {
            let s = v.sizeThatFits(.unspecified)
            if x > 0, x + s.width > width { x = 0; y += row + gap; row = 0 }
            out.append(CGPoint(x: x, y: y)); x += s.width + gap; row = max(row, s.height)
        }
        return (out, y + row)
    }
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let w = proposal.replacingUnspecifiedDimensions().width; return CGSize(width: w, height: place(w, subviews).height)
    }
    func placeSubviews(in r: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (v, p) in zip(subviews, place(r.width, subviews).points) { v.place(at: CGPoint(x: r.minX + p.x, y: r.minY + p.y), proposal: .unspecified) }
    }
}
