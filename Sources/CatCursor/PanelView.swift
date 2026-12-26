import SwiftUI

enum PanelPage: String, CaseIterable, Identifiable { case actions, shape, coat; var id: String { rawValue }; var title: String { tr("tab.\(rawValue)") } }

/// 控制面板的畫面。左邊是貓（針織），右邊是紙，分成動作、體型、毛色三頁；新增貓咪時右邊換成選毛色。
struct PanelView: View {
    static let size = CGSize(width: 960, height: 720)
    private static let stageWidth: CGFloat = 392, bandTop: CGFloat = 496, pagePad: CGFloat = PanelGap.xl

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
    /// 正拖著檔案經過
    @State private var dropping = false
    @EnvironmentObject private var input: PanelInput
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
            right.id(L10n.language).focusSection().zIndex(1)   // 換語言時整頁重建，裡面的字才會全部換掉
        }
        .frame(width: Self.size.width, height: Self.size.height)
        .background(Color(theme.page))
        .overlay { if dropping { landing } }
        .dropDestination(for: URL.self) { f, _ in let files = f.filter(\.isFileURL); bring(files); return !files.isEmpty } isTargeted: { dropping = $0 }
        .environment(\.panelTheme, theme)
        .environment(\.locale, Locale(identifier: L10n.language.rawValue))
        .typesettingLanguage(Locale.Language(identifier: L10n.language.rawValue))   // 日文漢字才會用日文的字形
        .ignoresSafeArea()
        .onChange(of: settings.catID) { draft = nil; drag.wrappedValue = false; stage.coat = shown; stage.play(.meow) }
        .onChange(of: settings.physiques) { stage.coat = shown }
        .onChange(of: settings.coatEdits) { stage.coat = shown }
        .onChange(of: draft?.template) { stage.coat = shown; if draft == nil { library.endWelcome(); art.renderer.forgetCoats() } }
        .onChange(of: cats.map(\.id)) { art.keep(Set(cats.map(\.id))) }
        .onReceive(input.$files) { f in if !f.isEmpty { bring(f); DispatchQueue.main.async { input.files = [] } } }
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
                Text(tr(draft != nil ? "stage.draft" : settings.paused ? "stage.resting" : "stage.working")).font(PanelType.label)
                Spacer()
            }
            .foregroundStyle(Color(theme.onKnit))
            .padding(.horizontal, PanelGap.l).padding(.top, 44)
            angles.frame(width: Self.stageWidth).offset(y: 440)
            picker.offset(y: Self.bandTop + 77)
            files.offset(y: 667)
        }
        .frame(height: Self.size.height).clipped()
    }

    /// 貓名。長的分兩行、字小一點，高度跟短的一樣，下面的東西才不會移動
    private var title: some View {
        let name = draft?.title ?? cat.name
        func fits(_ size: CGFloat, _ room: CGFloat) -> Bool { PanelType.width(name, PanelType.handFont(size, name)) <= room }
        let big = fits(48, 200)
        return Text(name).font(PanelType.hand(big ? 48 : fits(28, 230) ? 28 : 23, name)).lineLimit(big ? 1 : 2).minimumScaleFactor(0.5)
            .frame(height: 68).accessibilityAddTraits(.isHeader)
    }

    @ViewBuilder private var preview: some View {
        if still {
            let im = PanelArt.shot(art.renderer, stage.shown, stage.pose, yaw: stage.yaw, center: stage.center, span: stage.span,
                                   px: Int(Self.stageWidth * 2), ink: 0.011, border: 0.026)
            if let im { Image(decorative: im, scale: 2) }
        } else {
            CatStage(renderer: art.renderer, stage: stage, theme: theme, effects: settings.effects)
                .help(tr("stage.drag"))
        }
    }

    private var pauseButton: some View {
        let flip = { settings.paused.toggle() }
        return Button(action: flip) {
            HStack(spacing: PanelGap.s) {
                Image(systemName: settings.paused ? "play.fill" : "pause.fill")
                Text(tr(settings.paused ? "resume" : "pause"))
            }
        }
        .buttonStyle(SolidStyle()).keyOperable(flip)
        .accessibilityHint(settings.paused ? tr("resume.hint", cat.name) : tr("pause.hint"))
    }

    private var angles: some View {
        let room = PanelType.room(PanelFacing.allCases.map(\.title), 56...74) + 16
        return HStack(spacing: PanelGap.xs) {
            ForEach(PanelFacing.allCases) { f in
                let on = stage.facing == f, go = { stage.turn(to: f) }
                Button(action: go) {
                    Text(f.title).font(PanelType.label).foregroundStyle(Color(theme.onKnit))
                        .lineLimit(1).minimumScaleFactor(0.8).frame(width: room, height: 44)
                        .background(Capsule().fill(theme.patch(on)))
                        .overlay(Capsule(style: .circular).stroke(Color(theme.onKnit, on ? 1 : 0), lineWidth: 2))
                }
                .buttonStyle(StickerStyle()).keyOperable(go)
                .accessibilityLabel(tr("facing.see", f.title)).accessibilityAddTraits(on ? .isSelected : [])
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
                if roomy { Text(c.name).font(PanelType.hand(16, c.name)).foregroundStyle(Color(theme.onBand)) }
            }
            .padding(.leading, roomy ? 12 : 8).padding(.trailing, roomy ? PanelGap.m : 8).frame(height: 84)
            .overlay(YarnLoop(shown: on).padding(roomy ? 0 : 2))
        }
        .buttonStyle(StickerStyle()).keyOperable(pick, onFocus: { focusedCat = i }).help(c.name)
        .accessibilityLabel(tr("cat.pick", c.name)).accessibilityAddTraits(on ? .isSelected : [])
    }
    private var addButton: some View {
        let go = { if draft == nil { notice = nil; draft = CatDraft() } }
        return Button(action: go) {
            Image(systemName: "plus").font(.system(size: 20, weight: .bold)).foregroundStyle(Color(theme.onBand))
                .frame(width: 48, height: 48)
                .overlay(Circle().inset(by: 1).stroke(Color(theme.onBand, 0.8), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [5, 4])))
                .padding(8).overlay(YarnLoop(shown: draft != nil)).frame(height: 84)
        }
        .buttonStyle(StickerStyle()).keyOperable(go).help(tr("cat.add")).accessibilityLabel(tr("cat.add")).accessibilityAddTraits(draft != nil ? .isSelected : [])
    }

    /// 匯入、匯出放在貓的下面，每一頁都看得到。新增到一半時還沒有貓可以匯出
    private var files: some View {
        HStack(spacing: PanelGap.s) {
            fileButton("import", "square.and.arrow.down", pick).help(tr("import.hint"))
            fileButton("export", "square.and.arrow.up", export).help(tr("export.hint")).disabled(draft != nil).accessibilityLabel(tr("export.named", cat.name))
        }
        .padding(.horizontal, PanelGap.l).frame(width: Self.stageWidth)
    }
    private func fileButton(_ key: String, _ icon: String, _ go: @escaping () -> Void) -> some View {
        Button(action: go) { HStack(spacing: 6) { Image(systemName: icon).accessibilityHidden(true); Text(key == "import" ? tr("import") : tr("export")) }.frame(maxWidth: .infinity) }
            .buttonStyle(BandStyle()).keyOperable(go)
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
                    CoatPage(cat: cat, mine: library.isMine(cat.id), removable: library.canRemove(cat.id), settings: settings, dragging: drag, turn: stage.turn(to:), rename: rename, remove: remove, still: still)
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
        tr("hint.\(page.rawValue)\(settings.paused ? ".paused" : "")", cat.name)
    }

    // MARK: 新增、改名、刪除

    private var adding: some View {
        let cancel = { draft = nil; notice = nil }, first = library.starter != nil
        return VStack(alignment: .leading, spacing: 0) {
            HStack {
                Text(tr(first ? "welcome" : "cat.add")).font(PanelType.title).frame(height: 44).accessibilityAddTraits(.isHeader)
                Spacer(minLength: 0)
                if first { languageButton } else { Button(tr("cancel"), action: cancel).buttonStyle(SeamStyle()).keyOperable(cancel) }
            }
            Text(tr(first ? "welcome.hint" : "new.hint")).font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, 2)
            NewCatPage(draft: Binding { draft ?? CatDraft() } set: { if draft != nil { draft = $0 } }, art: art, still: still, first: first, add: add).padding(.top, PanelGap.s)
        }
        .onExitCommand(perform: cancel)
    }
    private func add() {
        guard let d = draft else { return }
        do {
            // 第一隻做好先去玩動作；之後新增的多半要接著調毛色
            let first = library.starter != nil, c = try first ? library.adopt(d.coat, name: d.name) : library.add(d.coat, name: d.name)
            notice = nil; draft = nil; page = first ? .actions : .coat; settings.catID = c.id
        } catch { notice = PanelNotice.text(tr("notice.add", d.title), error) }
    }
    private func pick() { CatDialog.open(bring) }
    /// 匯入貓咪檔。檔案可能在網路硬碟上，讀的時候不能卡住主執行緒，滑鼠指標會跟著停
    private func bring(_ files: [URL]) {
        DispatchQueue.global(qos: .userInitiated).async {
            let got = files.prefix(50).map { f in (name: String(f.lastPathComponent.prefix(40)), cat: Result { try CatFile.read(f) }) }
            DispatchQueue.main.async { land(got) }
        }
    }
    private func land(_ got: [(name: String, cat: Result<Coat, Error>)]) {
        var came: Coat?, trouble: String?
        for g in got {
            do { let c = try library.bring(g.cat.get()); came = came ?? c } catch { trouble = trouble ?? PanelNotice.text(tr("notice.add", g.name), error) }
        }
        notice = trouble
        if let c = came { draft = nil; page = .actions; settings.catID = c.id }
    }
    /// 匯出現在看到的樣子，包含調過的毛色和體型
    private func export() {
        let c = dressed
        CatDialog.save(c.name) { f in
            do { try CatFile.data(c).write(to: f, options: .atomic); notice = nil } catch { notice = PanelNotice.text(tr("notice.export", c.name), error) }
        }
    }
    private var landing: some View {
        RoundedRectangle(cornerRadius: 24).inset(by: PanelGap.m).fill(Color(theme.page, 0.88))
            .overlay(RoundedRectangle(cornerRadius: 24).inset(by: PanelGap.m).stroke(Color(theme.ink), style: StrokeStyle(lineWidth: 2.5, lineCap: .round, dash: [9, 7])))
            .overlay(Text(tr("import.drop")).font(PanelType.hand(34)).foregroundStyle(Color(theme.ink)))
            .allowsHitTesting(false)
    }
    private func rename(_ name: String) {
        do { try library.rename(cat.id, to: name); notice = nil } catch { notice = PanelNotice.text(tr("notice.rename"), error) }
    }
    private func remove() {
        let gone = cat
        do {
            try library.remove(gone.id)
            notice = nil; settings.forget(gone.id); page = .actions; settings.catID = cats[0].id
        } catch { notice = PanelNotice.text(tr("notice.remove", gone.name), error) }
    }
    private func failed(_ text: String) -> some View {
        let close = { notice = nil }
        return HStack(spacing: PanelGap.m) {
            Image(systemName: "exclamationmark.triangle.fill")
            Text(text).font(PanelType.label).fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
            Button(action: close) { Text(tr("notice.close")).font(PanelType.label).underline().frame(height: 44).contentShape(Rectangle()) }.buttonStyle(.plain).keyOperable(close)
        }
        .foregroundStyle(Color(theme.page)).padding(.horizontal, PanelGap.m).padding(.vertical, PanelGap.xs)
        .background(Color(theme.ink), in: RoundedRectangle(cornerRadius: 14))
        .padding(.horizontal, PanelGap.m).padding(.bottom, 70)
        .accessibilityElement(children: .contain)
    }

    private func tab(_ p: PanelPage) -> some View {
        let on = page == p, go = { page = p }
        return Button(action: go) {
            Text(p.title).font(PanelType.title).foregroundStyle(Color(on ? theme.ink : theme.soft)).frame(height: 44)
                .overlay(alignment: .bottom) {
                    YarnThread(shape: WaveShape(progress: on ? 1 : 0), width: 3).frame(height: 8).opacity(on ? 1 : 0)
                        .animation(.easeOut(duration: 0.25), value: on)
                }
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityHint(tr("tab")).accessibilityAddTraits(on ? [.isSelected, .isHeader] : [])
    }

    private var languageButton: some View {
        // 選單接在按鈕下面、靠右對齊，用鍵盤按的時候位置才會對
        let go = {
            let m = LanguageMenu(settings), v = NSApp.keyWindow?.contentView
            m.popUp(positioning: nil, at: v == nil ? NSEvent.mouseLocation : CGPoint(x: Self.size.width - PanelGap.l - m.size.width, y: 18 + 44 + PanelGap.xs), in: v)
        }
        return Button(action: go) { HStack(spacing: 6) { Image(systemName: "globe"); Text(L10n.language.name) } }.buttonStyle(SeamStyle()).keyOperable(go)
            .help(tr("language")).accessibilityLabel(tr("language")).accessibilityValue(L10n.language.name)
    }

    /// 右上角：動作頁是語言，其他兩頁是「恢復」
    @ViewBuilder private var restore: some View {
        switch page {
        case .actions: languageButton
        case .shape:
            let go = { settings.reshape(cat, cat.homePhysique) }
            Button(tr("shape.reset"), action: go).buttonStyle(SeamStyle()).keyOperable(go).disabled(settings.physiques[cat.id] == nil)
        case .coat:
            let go = { settings.coatEdits[cat.id] = nil }
            Button(tr("coat.reset"), action: go).buttonStyle(SeamStyle()).keyOperable(go).disabled(settings.coatEdits[cat.id] == nil)
        }
    }

    private var actions: some View {
        let side = PanelType.room(PanelMotion.rows.map(\.title), hand: 16, 68...80)
        return VStack(alignment: .leading, spacing: 0) {
            VStack(spacing: 6) {
                ForEach(PanelMotion.rows) { r in
                    HStack(spacing: 0) {
                        Text(r.title).font(PanelType.hand(16)).lineLimit(1).fixedSize().frame(width: side, alignment: .leading)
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
            .lineLimit(1).minimumScaleFactor(0.75).fixedSize(horizontal: false, vertical: true).padding(.vertical, PanelGap.xs)
            .overlay(YarnLoop(shown: stage.playing == a.mode).padding(.horizontal, -2))
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityLabel(tr("pair", a.title, a.trigger)).accessibilityHint(tr("action.play"))
    }

    private var tuning: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(alignment: .firstTextBaseline, spacing: PanelGap.s) {
                Text(tr("size")).font(PanelType.label)
                Text("\(Int((settings.scale / Settings.defaultScale * 100).rounded()))%").font(PanelType.note.monospacedDigit()).foregroundStyle(Color(theme.soft))
            }
            YarnSlider(value: $settings.scale, range: Settings.scaleRange, home: Settings.defaultScale, lead: Self.pagePad)
            HStack(alignment: .top, spacing: PanelGap.xl) {
                VStack(alignment: .leading, spacing: PanelGap.xs) {
                    Text(tr("marker")).font(PanelType.label)
                    HStack(spacing: PanelGap.xs) { ForEach(MarkerStyle.allCases, id: \.self, content: markerButton) }
                }
                VStack(spacing: PanelGap.xs) {
                    toggle(tr("effects"), tr("effects.note"), $settings.effects)
                    toggle(tr("rest"), tr("rest.note"), $settings.rest)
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
        .accessibilityLabel(tr("marker.named", m.title)).accessibilityAddTraits(on ? .isSelected : [])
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
