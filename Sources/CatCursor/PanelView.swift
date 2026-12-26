import SwiftUI

enum PanelPage: String, CaseIterable, Identifiable { case actions = "試試動作", shape = "調整體型"; var id: String { rawValue } }

/// 控制面板的畫面。左邊是貓（針織），右邊是紙，分成動作和體型兩頁。
struct PanelView: View {
    static let size = CGSize(width: 960, height: 720)
    private static let stageWidth: CGFloat = 392, bandTop: CGFloat = 532, pagePad: CGFloat = PanelGap.xl

    let cats: [Coat], art: PanelArt
    @ObservedObject var settings: Settings
    @ObservedObject var stage: PanelStage
    let play: (Mode) -> Void
    /// 截圖用：預覽改放一張靜態圖（Metal 圖層截不到）
    var still = false
    @State var page = PanelPage.actions
    /// 正在拖體型滑桿：大貓即時變，小圖放手再重畫
    @State private var dragging = false
    @Environment(\.colorScheme) private var scheme

    /// 選中的貓：原本的設定檔，以及套上使用者體型後要畫的樣子
    private var cat: Coat { cats.first { $0.id == settings.catID } ?? cats[0] }
    private var dressed: Coat { settings.dressed(cat) }
    private var theme: PanelTheme { PanelTheme(cat, dark: scheme == .dark) }

    var body: some View {
        HStack(spacing: 0) {
            left.frame(width: Self.stageWidth).focusSection()
            right.focusSection().zIndex(1)
        }
        .frame(width: Self.size.width, height: Self.size.height)
        .background(Color(theme.page))
        .environment(\.panelTheme, theme)
        .ignoresSafeArea()
        .onChange(of: settings.catID) { stage.coat = dressed; stage.play(.meow) }
        .onChange(of: settings.physiques) { stage.coat = dressed }
        .onChange(of: settings.paused) { stage.asleep = settings.paused }
    }

    // MARK: 左：正在當指標的貓

    private var left: some View {
        ZStack(alignment: .topLeading) {
            if let k = art.fabric(theme, size: CGSize(width: Self.stageWidth, height: Self.size.height), bandTop: Self.bandTop) { Image(decorative: k, scale: 2) }
            preview.frame(width: Self.stageWidth, height: Self.stageWidth).offset(y: 98)
            VStack(alignment: .leading, spacing: 0) {
                HStack(alignment: .center) {
                    Text(cat.name).font(PanelType.name).lineLimit(1).minimumScaleFactor(0.5).accessibilityAddTraits(.isHeader)
                    Spacer(minLength: PanelGap.m)
                    pauseButton
                }
                Text(settings.paused ? "休息中，指標已換回原本的" : "正在當你的滑鼠指標").font(PanelType.label)
                Spacer()
            }
            .foregroundStyle(Color(theme.onKnit))
            .padding(.horizontal, PanelGap.l).padding(.top, 44)
            angles.frame(width: Self.stageWidth).offset(y: 464)
            picker.offset(y: Self.bandTop + 86)
        }
        .frame(height: Self.size.height).clipped()
    }

    @ViewBuilder private var preview: some View {
        if still {
            let im = PanelArt.shot(art.renderer, stage.shown, stage.pose, yaw: stage.yaw, center: stage.center, span: stage.span,
                                   px: Int(Self.stageWidth * 2), ink: 0.011, border: 0.026)
            if let im { Image(decorative: im, scale: 2) }
        } else {
            CatStage(renderer: art.renderer, stage: stage, theme: theme, effects: settings.effects)
                .help("拖曳可以轉方向")
        }
    }

    private var pauseButton: some View {
        let flip = { settings.paused.toggle() }
        return Button(action: flip) {
            HStack(spacing: PanelGap.s) {
                Image(systemName: settings.paused ? "play.fill" : "pause.fill")
                Text(settings.paused ? "繼續" : "暫停")
            }
        }
        .buttonStyle(SolidStyle()).keyOperable(flip)
        .accessibilityHint(settings.paused ? "讓\(cat.name)回來當指標" : "換回原本的滑鼠指標")
    }

    private var angles: some View {
        HStack(spacing: PanelGap.xs) {
            ForEach(PanelFacing.allCases) { f in
                let on = stage.facing == f, go = { stage.turn(to: f) }
                Button(action: go) {
                    Text(f.rawValue).font(PanelType.label).foregroundStyle(Color(theme.onKnit))
                        .frame(width: 72, height: 44)
                        .background(Capsule().fill(Color(theme.dark ? theme.page : V3(1, 1, 1), on ? 0.62 : 0.28)))
                        .overlay(Capsule().stroke(Color(theme.onKnit, on ? 1 : 0), lineWidth: 2))
                }
                .buttonStyle(StickerStyle()).keyOperable(go)
                .accessibilityLabel("看\(f.rawValue)").accessibilityAddTraits(on ? .isSelected : [])
            }
        }
    }

    private var picker: some View {
        // 貓多了就只放臉，一排放得下四隻，再多就橫向捲動
        let roomy = cats.count <= 2
        let row = HStack(spacing: roomy ? PanelGap.m : 0) {
            ForEach(cats, id: \.id) { c in
                let on = c.id == cat.id, pick = { settings.catID = c.id }
                Button(action: pick) {
                    HStack(spacing: PanelGap.s) {
                        if let f = art.face(settings.dressed(c), fresh: !dragging) { StickerImage(image: f, size: CGSize(width: 72, height: 72), tilt: -6) }
                        if roomy { Text(c.name).font(PanelType.hand(16)).foregroundStyle(Color(theme.onBand)) }
                    }
                    .padding(.leading, roomy ? 12 : 8).padding(.trailing, roomy ? PanelGap.m : 8).frame(height: 84)
                    .overlay(YarnLoop(shown: on).padding(roomy ? 0 : 2))
                }
                .buttonStyle(StickerStyle()).keyOperable(pick).help(c.name).id(c.id)
                .accessibilityLabel("選\(c.name)").accessibilityAddTraits(on ? .isSelected : [])
            }
        }
        .padding(.horizontal, roomy ? PanelGap.l : 20).padding(.vertical, PanelGap.xs)
        return Group {
            // 截圖工具畫不出 ScrollView，所以截圖時直接放
            if cats.count > 4 && !still {
                ScrollViewReader { r in
                    ScrollView(.horizontal, showsIndicators: false) { row }.onAppear { r.scrollTo(cat.id, anchor: .center) }
                }
            } else { row.fixedSize() }
        }
        .frame(width: Self.stageWidth, alignment: .leading).clipped()
    }

    // MARK: 右：兩個分頁

    private var right: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: PanelGap.l) {
                ForEach(PanelPage.allCases, content: tab)
                Spacer(minLength: 0)
                if page == .shape { restore }
            }
            Text(hint).font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, 2)
            switch page {
            case .actions: actions
            case .shape: ShapePage(cat: cat, art: art, settings: settings, dragging: $dragging).padding(.top, PanelGap.s)
            }
            Spacer(minLength: 0)
        }
        .foregroundStyle(Color(theme.ink))
        .padding(.leading, Self.pagePad).padding(.trailing, PanelGap.l).padding(.top, 18)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }

    private var hint: String {
        switch (page, settings.paused) {
        case (.actions, false): return "點一下，左邊和桌面上的\(cat.name)會一起做。"
        case (.actions, true): return "暫停中，只有左邊的\(cat.name)會動。"
        case (.shape, false): return "桌面上的\(cat.name)會跟著變。每隻貓各記各的，雙擊鈕扣回到標準。"
        case (.shape, true): return "暫停中，繼續後\(cat.name)就是這個體型。雙擊鈕扣回到標準。"
        }
    }

    private func tab(_ p: PanelPage) -> some View {
        let on = page == p, go = { page = p }
        return Button(action: go) {
            Text(p.rawValue).font(PanelType.title).foregroundStyle(Color(on ? theme.ink : theme.soft)).frame(height: 44)
                .overlay(alignment: .bottom) {
                    YarnThread(shape: WaveShape(progress: on ? 1 : 0), width: 3).frame(height: 8).opacity(on ? 1 : 0)
                        .animation(.easeOut(duration: 0.25), value: on)
                }
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityHint("分頁").accessibilityAddTraits(on ? [.isSelected, .isHeader] : [])
    }

    private var restore: some View {
        let go = { settings.reshape(cat, cat.homePhysique) }, off = settings.physiques[cat.id] == nil
        return Button("恢復標準體型", action: go).buttonStyle(SeamStyle()).keyOperable(go).disabled(off)
    }

    private var actions: some View {
        VStack(alignment: .leading, spacing: 0) {
            VStack(spacing: 6) {
                ForEach(PanelMotion.rows) { r in
                    HStack(spacing: 0) {
                        Text(r.title).font(PanelType.hand(16)).frame(width: 68, alignment: .leading)
                        ForEach(r.actions) { sticker($0, tall: r.actions.count < 5).frame(maxWidth: .infinity) }
                    }
                }
            }
            .padding(.top, PanelGap.s)
            SeamShape().stroke(Color(theme.soft, 0.7), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [6, 6]))
                .frame(height: 2).padding(.vertical, PanelGap.m).accessibilityHidden(true)
            tuning
        }
    }

    private func act(_ m: Mode) {
        stage.play(m)
        if !settings.paused { play(m) }
    }

    private func sticker(_ a: PanelAction, tall: Bool) -> some View {
        let go = { act(a.mode) }
        let fit = CGSize(width: tall ? 108 : 86, height: tall ? 88 : 74)
        return Button(action: go) {
            VStack(spacing: 2) {
                if let s = art.sticker(dressed, a, unit: tall ? 78 : 68, fit: fit) {
                    StickerImage(image: s.image, size: s.size).frame(width: fit.width, height: fit.height, alignment: .bottom)
                }
                Text(a.title).font(PanelType.label)
                Text(a.trigger).font(PanelType.note).foregroundStyle(Color(theme.soft))
            }
            .lineLimit(1).fixedSize().padding(.vertical, PanelGap.xs)
            .overlay(YarnLoop(shown: stage.playing == a.mode).padding(.horizontal, -2))
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityLabel("\(a.title)，\(a.trigger)").accessibilityHint("播放這個動作")
    }

    private var tuning: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(alignment: .firstTextBaseline, spacing: PanelGap.s) {
                Text("大小").font(PanelType.label)
                Text("\(Int((settings.scale / Settings.defaultScale * 100).rounded()))%").font(PanelType.note.monospacedDigit()).foregroundStyle(Color(theme.soft))
            }
            YarnSlider(value: $settings.scale, range: Settings.scaleRange, home: Settings.defaultScale, lead: Self.pagePad)
            HStack(alignment: .top, spacing: PanelGap.xl) {
                VStack(alignment: .leading, spacing: PanelGap.xs) {
                    Text("點擊位置的記號").font(PanelType.label)
                    HStack(spacing: PanelGap.xs) { ForEach(MarkerStyle.allCases, id: \.self, content: markerButton) }
                }
                VStack(spacing: PanelGap.xs) {
                    toggle("特效", "愛心、Zzz、星星", $settings.effects)
                    toggle("休息", "不動時坐下、理毛、睡著", $settings.rest)
                }
            }
            .padding(.top, PanelGap.s)
        }
    }

    private func markerButton(_ m: MarkerStyle) -> some View {
        let on = settings.marker == m, pick = { settings.marker = m }
        return Button(action: pick) {
            VStack(spacing: 2) { MarkerIcon(style: m); Text(m.title).font(PanelType.note.weight(on ? .semibold : .regular)) }
                .frame(width: 76, height: 72).overlay(YarnLoop(shown: on).padding(2))
        }
        .buttonStyle(StickerStyle()).keyOperable(pick)
        .accessibilityLabel("點擊記號：\(m.title)").accessibilityAddTraits(on ? .isSelected : [])
    }

    private func toggle(_ title: String, _ note: String, _ on: Binding<Bool>) -> some View {
        Toggle(isOn: on) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title).font(PanelType.label)
                Text(note).font(PanelType.note).foregroundStyle(Color(theme.soft))
            }
        }
        .toggleStyle(YarnToggleStyle())
    }
}
