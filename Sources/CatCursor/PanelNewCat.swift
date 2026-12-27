import AppKit
import SwiftUI
import UniformTypeIdentifiers

// 新增貓咪：挑一種基本毛色、取名字。左邊的大貓會先變成那種毛色。

/// 還沒新增的貓
struct CatDraft: Equatable {
    var template = CoatTemplates.all[0].id, name = ""
    var coat: Coat { CoatTemplates.all.first { $0.id == template } ?? CoatTemplates.all[0] }
    var title: String { CatLibrary.clean(name, or: coat.kind) }
}

struct NewCatPage: View {
    @Binding var draft: CatDraft
    let art: PanelArt
    var still = false
    /// 第一次打開的引導
    var first = false
    /// 已經登記開機自動啟動
    var startup = false
    let add: () -> Void
    /// 縮圖一張一張畫，畫好一張就更新一次
    @State private var drawn = 0
    @Environment(\.panelTheme) private var theme
    /// 右頁內寬 512，一欄最多 102
    private static let columns = 5, fit = CGSize(width: 94, height: 98)

    var body: some View {
        let all = CoatTemplates.all
        VStack(alignment: .leading, spacing: 0) {
            VStack(spacing: 2) {
                ForEach(Array(stride(from: 0, to: all.count, by: Self.columns)), id: \.self) { i in
                    HStack(spacing: 0) {
                        ForEach(0..<Self.columns, id: \.self) { k in
                            Group { if i + k < all.count { cell(all[i + k]) } else { Color.clear.frame(height: 1) } }.frame(maxWidth: .infinity)
                        }
                    }
                }
            }
            SeamShape().stroke(Color(theme.soft, 0.7), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [6, 6]))
                .frame(height: 2).padding(.vertical, PanelGap.m).accessibilityHidden(true)
            HStack(spacing: PanelGap.s) {
                Text(tr("name")).font(PanelType.hand(16))
                NameField(text: $draft.name, prompt: draft.coat.kind, still: still, submit: add)
                Spacer(minLength: 0)
                Button(action: add) { Text(tr(first ? "welcome.start" : "new.add")) }.buttonStyle(SolidStyle()).keyOperable(add).accessibilityLabel(tr("new.add.named", draft.title))
            }
            HStack(spacing: 6) { Image(systemName: "square.and.arrow.down"); Text(tr("import.hint")) }
                .font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, PanelGap.m)
            if first {
                // 這個 app 沒有 Dock 圖示，一開始就要講清楚之後從哪裡回來
                HStack(spacing: 6) { Image(systemName: "menubar.arrow.up.rectangle"); Text(tr("welcome.menu")) }
                    .font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, PanelGap.s)
                if startup {
                    HStack(alignment: .firstTextBaseline, spacing: 6) { Image(systemName: "power"); Text(tr("startup.hint")).fixedSize(horizontal: false, vertical: true) }
                        .font(PanelType.note).foregroundStyle(Color(theme.soft)).padding(.top, PanelGap.s)
                }
            }
        }
        .task {
            guard !still else { return }
            for t in all where art.template(t, size: Self.fit, draw: false) == nil {
                _ = art.template(t, size: Self.fit); drawn += 1
                try? await Task.sleep(for: .milliseconds(4))
                if Task.isCancelled { return }
            }
        }
    }

    private func cell(_ t: Coat) -> some View {
        let on = draft.template == t.id, go = { draft.template = t.id }
        return Button(action: go) {
            VStack(spacing: 2) {
                ZStack(alignment: .bottom) {
                    Color.clear
                    if let s = art.template(t, size: Self.fit, draw: still) { StickerImage(image: s.image, size: s.size) }
                }
                .frame(width: Self.fit.width, height: Self.fit.height)
                Text(t.kind).font(PanelType.label).lineLimit(1).minimumScaleFactor(0.7)
            }
            .padding(.top, 10).padding(.bottom, 8).padding(.horizontal, PanelGap.xs)
            .overlay(YarnLoop(shown: on))
        }
        .buttonStyle(StickerStyle()).keyOperable(go)
        .accessibilityLabel(t.kind).accessibilityAddTraits(on ? .isSelected : [])
    }
}

/// 檔案存不進去時，用看得懂的話說原因
/// 選檔案、存檔案的視窗，接在面板上
enum CatDialog {
    static var kind: UTType { UTType(filenameExtension: CatFile.ext, conformingTo: .json) ?? .json }
    /// 問使用者要哪些檔案；取消就是空的。測試時換掉，不會真的跳出視窗
    static var ask: (NSSavePanel, @escaping ([URL]) -> Void) -> Void = { p, done in
        let end = { (r: NSApplication.ModalResponse) in done(r != .OK ? [] : (p as? NSOpenPanel)?.urls ?? [p.url].compactMap { $0 }) }
        if let w = NSApp.keyWindow { p.beginSheetModal(for: w, completionHandler: end) } else { p.begin(completionHandler: end) }
    }
    static func open(_ go: @escaping ([URL]) -> Void) {
        let p = NSOpenPanel(); p.allowedContentTypes = [kind, .json]; p.allowsMultipleSelection = true
        ask(p, go)
    }
    static func save(_ name: String, _ go: @escaping (URL) -> Void) {
        let p = NSSavePanel(); p.allowedContentTypes = [kind]; p.isExtensionHidden = false; p.message = tr("share.hint")
        p.nameFieldStringValue = name.replacing(#/[\/:]/#, with: "-") + "." + CatFile.ext
        ask(p) { if let f = $0.first { go(f) } }
    }
}

enum PanelNotice {
    static func text(_ what: String, _ error: Error) -> String {
        let e = error as NSError, inner = e.userInfo[NSUnderlyingErrorKey] as? NSError
        let posix = [e, inner].compactMap { $0 }.first { $0.domain == NSPOSIXErrorDomain }?.code
        let why: String
        switch error as? CatFile.Problem {
        case .unreadable: return tr("notice", what, tr("why.unreadable"))
        case .notCat: return tr("notice", what, tr("why.notcat"))
        case .newer: return tr("notice", what, tr("why.newer"))
        case nil: break
        }
        switch (e.domain, e.code, posix.map(Int32.init)) {
        case (_, _, ENOSPC?), (NSCocoaErrorDomain, NSFileWriteOutOfSpaceError, _): why = tr("why.full")
        case (_, _, EROFS?), (NSCocoaErrorDomain, NSFileWriteVolumeReadOnlyError, _): why = tr("why.readonly")
        case (_, _, EACCES?), (_, _, EPERM?), (NSCocoaErrorDomain, NSFileWriteNoPermissionError, _): why = tr("why.denied")
        default: why = tr("why.other", "\(e.domain) \(e.code)")
        }
        return tr("notice", what, why)
    }
}

/// 貓排：放不下就捲動。滾輪、左右箭頭都能捲，選中的那隻一定看得到。
struct CatStrip<Content: View>: View {
    let width: CGFloat, cell: CGFloat, count: Int, selected: Int?
    /// 用鍵盤走到第幾隻
    var focused: Int?
    /// 截圖工具畫不出 AppKit 元件
    var still = false
    @ViewBuilder let row: () -> Content
    @State private var moved: CGFloat?
    @Environment(\.panelTheme) private var theme
    @Environment(\.accessibilityReduceMotion) private var calm
    private static var arrow: CGFloat { 26 }

    private var view: CGFloat { width - Self.arrow * 2 }
    private var most: CGFloat { max(0, CGFloat(count) * cell - view) }
    private func clamp(_ x: CGFloat) -> CGFloat { min(most, max(0, x)) }
    /// 捲到看得到第 i 隻
    private func reveal(_ i: Int, from x: CGFloat) -> CGFloat {
        let a = CGFloat(i) * cell; return clamp(a < x ? a : a + cell > x + view ? a + cell - view : x)
    }
    private var offset: CGFloat { clamp(moved ?? selected.map { reveal($0, from: 0) } ?? 0) }

    var body: some View {
        if CGFloat(count) * cell <= width { row().frame(width: width, alignment: .leading) } else {
            HStack(spacing: 0) {
                arrow("chevron.left", tr("strip.back"), offset > 0.5) { moved = clamp(offset - cell * 2) }
                row().offset(x: -offset).frame(width: view, alignment: .leading).clipped().contentShape(Rectangle())
                    .background { if !still { WheelCatcher { moved = clamp(offset - $0) } } }
                arrow("chevron.right", tr("strip.forward"), offset < most - 0.5) { moved = clamp(offset + cell * 2) }
            }
            .animation(calm ? nil : .easeOut(duration: 0.2), value: moved)
            .onChange(of: selected) { if let i = selected { moved = reveal(i, from: offset) } }
            .onChange(of: focused) { if let i = focused { moved = reveal(i, from: offset) } }
        }
    }
    private func arrow(_ icon: String, _ label: String, _ on: Bool, _ go: @escaping () -> Void) -> some View {
        Button(action: go) {
            Image(systemName: icon).font(.system(size: 15, weight: .bold)).foregroundStyle(Color(theme.onBand)).frame(width: Self.arrow, height: 84).contentShape(Rectangle())
        }
        .buttonStyle(StickerStyle()).opacity(on ? 1 : 0.25).disabled(!on).accessibilityLabel(label)
    }
}

/// 滑鼠停在這一區時接住滾輪。一般滑鼠只有上下滾，也當成左右捲。
private struct WheelCatcher: NSViewRepresentable {
    let move: (CGFloat) -> Void
    final class Catcher: NSView {
        var move: (CGFloat) -> Void = { _ in }
        private var monitor: Any?
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            if let m = monitor { NSEvent.removeMonitor(m); monitor = nil }
            guard window != nil else { return }
            monitor = NSEvent.addLocalMonitorForEvents(matching: .scrollWheel) { [weak self] e in
                guard let self, let w = self.window, e.window === w, self.bounds.contains(self.convert(e.locationInWindow, from: nil)) else { return e }
                let d = abs(e.scrollingDeltaX) > abs(e.scrollingDeltaY) ? e.scrollingDeltaX : e.scrollingDeltaY
                self.move(d * (e.hasPreciseScrollingDeltas ? 1 : 24)); return nil
            }
        }
        deinit { if let m = monitor { NSEvent.removeMonitor(m) } }
    }
    func makeNSView(context: Context) -> Catcher { Catcher() }
    func updateNSView(_ v: Catcher, context: Context) { v.move = move }
}
