import SwiftUI

enum PanelPage: String, CaseIterable, Identifiable { case actions = "試試動作", shape = "調整體型", coat = "調整毛色"; var id: String { rawValue } }

/// 控制面板的畫面。左邊是貓（針織），右邊是紙，分成動作、體型、毛色三頁；新增貓咪時右邊換成選毛色。
struct PanelView: View {
    static let size = CGSize(width: 960, height: 720)
    private static let stageWidth: CGFloat = 392, bandTop: CGFloat = 532, pagePad: CGFloat = PanelGap.xl

    @ObservedObject var library: CatLibrary
    let art: PanelArt
    @ObservedObject var settings: Settings
    @ObservedObject var stage: PanelStage
    let play: (Mode) -> Void
    /// 截圖用：預覽改放一張靜態圖（Metal 圖層截不到）
    var still = false
    @State var page = PanelPage.actions
    /// 正在新增的貓；nil 表示沒有在新增
    @State var draft: CatDraft?
    /// 存檔失敗之類的訊息
    @State var notice: String?
    /// 正在拖體型或顏色滑桿：大貓即時變，主題色和小圖放手再換
    @State private var dragging = false
    @State private var held: Coat?
    @State private var focusedCat: Int?
    @Environment(\.colorScheme) private var scheme

    private var cats: [Coat] { library.cats }
    /// 選中的貓：原本的設定檔，以及套上使用者的體型與毛色後要畫的樣子
    private var cat: Coat { library[settings.catID] ?? cats[0] }
    private var dressed: Coat { settings.dressed(cat) }
    /// 左邊的大貓：新增時是還沒加進來的那隻
    private var shown: Coat { draft.map { $0.coat.borrowed("panel-draft") } ?? dressed }
    private var theme: PanelTheme { PanelTheme(held ?? shown, dark: scheme == .dark) }
    private var drag: Binding<Bool> {
        Binding { dragging } set: { on in
            guard on != dragging else { return }
            dragging = on; held = on ? shown : nil
        }
    }

    var body: some View {
        HStack(spacing: 0) {
            left.frame(width: Self.stageWidth).focusSection()
            right.focusSection().zIndex(1)
        }
        .frame(width: Self.size.width, height: Self.size.height)
        .background(Color(theme.page))
        .environment(\.panelTheme, theme)
        .ignoresSafeArea()
        .onChange(of: settings.catID) { draft = nil; drag.wrappedValue = false; stage.coat = shown; stage.play(.meow) }
        .onChange(of: settings.physiques) { stage.coat = shown }
        .onChange(of: settings.coatEdits) { stage.coat = shown }
        .onChange(of: draft?.template) { stage.coat = shown; if draft == nil { art.renderer.forgetCoats() } }
        .onChange(of: cats.map(\.id)) { art.keep(Set(cats.map(\.id))) }
        .onChange(of: settings.paused) { stage.asleep = settings.paused }
    }

    // MARK: 左：正在當指標的貓

    private var left: some View {
        ZStack(alignment: .topLeading) {
            if let k = art.fabric(theme, size: CGSize(width: Self.stageWidth, height: Self.size.height), bandTop: Self.bandTop) { Image(decorative: k, scale: 2) }
            preview.frame(width: Self.stageWidth, height: Self.stageWidth).offset(y: 98)
            VStack(alignment: .leading, spacing: 0) {
                HStack(alignment: .center) {
                    title
                    Spacer(minLength: PanelGap.m)
                    pauseButton
                }
                Text(draft != nil ? "還沒新增，先看看樣子" : settings.paused ? "休息中，指標已換回原本的" : "正在當你的滑鼠指標").font(PanelType.label)
                Spacer()
            }
            .foregroundStyle(Color(theme.onKnit))
            .padding(.horizontal, PanelGap.l).padding(.top, 44)
            angles.frame(width: Self.stageWidth).offset(y: 464)
            picker.offset(y: Self.bandTop + 86)
        }
        .frame(height: Self.size.height).clipped()
    }

    /// 貓名。長的分兩行、字小一點，高度跟短的一樣，下面的東西才不會移動
    @ViewBuilder private var title: some View {
        let name = draft?.title ?? cat.name
        if name.count <= 4 { Text(name).font(PanelType.name).lineLimit(1).minimumScaleFactor(0.5).accessibilityAddTraits(.isHeader) } else {
            Text("貓").font(PanelType.name).hidden().accessibilityHidden(true).frame(maxWidth: .infinity, alignment: .leading)
                .overlay(alignment: .leading) {
                    Text(name).font(PanelType.hand(name.count > 8 ? 23 : 28)).lineLimit(2).minimumScaleFactor(0.5).accessibilityAddTraits(.isHeader)
                }
        }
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
                        .background(Capsule().fill(theme.patch(on)))
                        .overlay(Capsule(style: .circular).stroke(Color(theme.onKnit, on ? 1 : 0), lineWidth: 2))
                }
                .buttonStyle(StickerStyle()).keyOperable(go)
                .accessibilityLabel("看\(f.rawValue)").accessibilityAddTraits(on ? .isSelected : [])
            }
        }
    }

    private var picker: some View {
        // 三隻以上只放臉，放不下就捲動；「＋」固定在右邊
        let roomy = cats.count <= 2, plus: CGFloat = 72, cell: CGFloat = 88, room = Self.stageWidth - plus - 16
        return HStack(spacing: 0) {
            if roomy {
                HStack(spacing: PanelGap.xs) { ForEach(Array(cats.enumerated()), id: \.element.id) { catButton($1, $0, roomy: true) } }.fixedSize()
                    .frame(width: room, alignment: .leading)
            } else {
                CatStrip(width: room, cell: cell, count: cats.count, selected: draft == nil ? cats.firstIndex { $0.id == cat.id } : nil, focused: focusedCat, still: still) {
                    HStack(spacing: 0) { ForEach(Array(cats.enumerated()), id: \.element.id) { catButton($1, $0, roomy: false).frame(width: cell) } }.fixedSize()
                }
            }
            addButton.frame(width: plus)
        }
        .padding(.leading, 12).padding(.vertical, PanelGap.xs)
        .frame(width: Self.stageWidth, alignment: .leading)
    }
    private func catButton(_ c: Coat, _ i: Int, roomy: Bool) -> some View {
        let current = c.id == cat.id, on = current && draft == nil, pick = { draft = nil; notice = nil; settings.catID = c.id }
        return Button(action: pick) {
            HStack(spacing: PanelGap.s) {
                if let f = art.face(settings.dressed(c), fresh: !dragging, current: current) { StickerImage(image: f, size: CGSize(width: 72, height: 72), tilt: -6) }
                if roomy { Text(c.name).font(PanelType.hand(16)).foregroundStyle(Color(theme.onBand)) }
            }
            .padding(.leading, roomy ? 12 : 8).padding(.trailing, roomy ? PanelGap.m : 8).frame(height: 84)
            .overlay(YarnLoop(shown: on).padding(roomy ? 0 : 2))
        }
        .buttonStyle(StickerStyle()).keyOperable(pick, onFocus: { focusedCat = i }).help(c.name)
        .accessibilityLabel("選\(c.name)").accessibilityAddTraits(on ? .isSelected : [])
    }
    private var addButton: some View {
        let go = { if draft == nil { notice = nil; draft = CatDraft() } }
        return Button(action: go) {
            Image(systemName: "plus").font(.system(size: 20, weight: .bold)).foregroundStyle(Color(theme.onBand))
                .frame(width: 48, height: 48)
                .overlay(Circle().inset(by: 1).stroke(Color(theme.onBand, 0.8), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [5, 4])))
                .padding(8).overlay(YarnLoop(shown: draft != nil)).frame(height: 84)
        }
        .buttonStyle(StickerStyle()).keyOperable(go).help("新增貓咪").accessibilityLabel("新增貓咪").accessibilityAddTraits(draft != nil ? .isSelected : [])
    }

    // MARK: 右：分頁

    private var right: some View {
        VStack(alignment: .leading, spacing: 0) {
            if draft != nil { adding } else {
                HStack(spacing: PanelGap.l) {
                    ForEach(PanelPage.allCases, content: tab)
                    Spacer(minLength: 0)
                    restore
                }
                Text(hint).font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, 2)
                switch page {
                case .actions: actions
                case .shape: ShapePage(cat: cat, art: art, settings: settings, dragging: drag).padding(.top, PanelGap.s)
                case .coat:
                    CoatPage(cat: cat, mine: library.isMine(cat.id), settings: settings, dragging: drag, turn: stage.turn(to:), rename: rename, remove: remove, still: still)
                        .padding(.top, PanelGap.xs)
                }
            }
            Spacer(minLength: 0)
        }
        .foregroundStyle(Color(theme.ink))
        .padding(.leading, Self.pagePad).padding(.trailing, PanelGap.l).padding(.top, 18).padding(.bottom, PanelGap.m)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .overlay(alignment: .bottom) { if let n = notice { failed(n) } }
    }

    private var hint: String {
        switch (page, settings.paused) {
        case (.actions, false): return "點一下，左邊和桌面上的\(cat.name)會一起做。"
        case (.actions, true): return "暫停中，只有左邊的\(cat.name)會動。"
        case (.shape, false): return "桌面上的\(cat.name)會跟著變。每隻貓各記各的，雙擊鈕扣回到標準。"
        case (.shape, true): return "暫停中，繼續後\(cat.name)就是這個體型。雙擊鈕扣回到標準。"
        case (.coat, false): return "先點要改的地方，再挑顏色。桌面上的\(cat.name)會跟著變。"
        case (.coat, true): return "先點要改的地方，再挑顏色。暫停中，繼續後\(cat.name)就是這個毛色。"
        }
    }

    // MARK: 新增、改名、刪除

    private var adding: some View {
        let cancel = { draft = nil; notice = nil }
        return VStack(alignment: .leading, spacing: 0) {
            HStack {
                Text("新增貓咪").font(PanelType.title).frame(height: 44).accessibilityAddTraits(.isHeader)
                Spacer(minLength: 0)
                Button("取消", action: cancel).buttonStyle(SeamStyle()).keyOperable(cancel)
            }
            Text("選最像的毛色。新增之後，每個顏色和每一塊花色都還能改。").font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, 2)
            NewCatPage(draft: Binding { draft ?? CatDraft() } set: { if draft != nil { draft = $0 } }, art: art, still: still, add: add).padding(.top, PanelGap.s)
        }
        .onExitCommand(perform: cancel)
    }
    private func add() {
        guard let d = draft else { return }
        do {
            let c = try library.add(d.coat, name: d.name)
            notice = nil; draft = nil; page = .coat; settings.catID = c.id
        } catch { notice = PanelNotice.text("\(d.title)沒有新增成功", error) }
    }
    private func rename(_ name: String) {
        do { try library.rename(cat.id, to: name); notice = nil } catch { notice = PanelNotice.text("名字沒有改成功", error) }
    }
    private func remove() {
        let gone = cat
        do {
            try library.remove(gone.id)
            notice = nil; settings.forget(gone.id); page = .actions; settings.catID = cats[0].id
        } catch { notice = PanelNotice.text("\(gone.name)沒有刪掉", error) }
    }
    private func failed(_ text: String) -> some View {
        let close = { notice = nil }
        return HStack(spacing: PanelGap.m) {
            Image(systemName: "exclamationmark.triangle.fill")
            Text(text).font(PanelType.label).fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
            Button(action: close) { Text("知道了").font(PanelType.label).underline().frame(height: 44).contentShape(Rectangle()) }.buttonStyle(.plain).keyOperable(close)
        }
        .foregroundStyle(Color(theme.page)).padding(.horizontal, PanelGap.m).padding(.vertical, PanelGap.xs)
        .background(Color(theme.ink), in: RoundedRectangle(cornerRadius: 14))
        .padding(.horizontal, PanelGap.m).padding(.bottom, 70)
        .accessibilityElement(children: .contain)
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

    /// 右上角：這一頁的「恢復」
    @ViewBuilder private var restore: some View {
        switch page {
        case .actions: EmptyView()
        case .shape:
            let go = { settings.reshape(cat, cat.homePhysique) }
            Button("恢復標準體型", action: go).buttonStyle(SeamStyle()).keyOperable(go).disabled(settings.physiques[cat.id] == nil)
        case .coat:
            let go = { settings.coatEdits[cat.id] = nil }
            Button("恢復原本毛色", action: go).buttonStyle(SeamStyle()).keyOperable(go).disabled(settings.coatEdits[cat.id] == nil)
        }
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
