import AppKit
import simd

/// 假的觸控板和滾輪事件
private final class Fingers: NSEvent {
    var at = CGPoint.zero, dx: CGFloat = 0, dy: CGFloat = 0, more: CGFloat = 0, fine = true, keys: NSEvent.ModifierFlags = [], step = NSEvent.Phase.changed
    override var locationInWindow: NSPoint { at }
    override var scrollingDeltaX: CGFloat { dx }
    override var scrollingDeltaY: CGFloat { dy }
    override var deltaX: CGFloat { dx }
    override var deltaY: CGFloat { dy }
    override var magnification: CGFloat { more }
    override var hasPreciseScrollingDeltas: Bool { fine }
    override var isDirectionInvertedFromDevice: Bool { false }
    override var modifierFlags: NSEvent.ModifierFlags { keys }
    override var phase: NSEvent.Phase { step }
}

/// 放大看大貓：兩指張開、滾輪、按鈕、移動、轉動，放大時畫花紋
@MainActor func zooming() {
    let library = CatLibrary(builtIn: [], folder: temp.appendingPathComponent("cats-\(getpid())"))
    var white = CoatTemplates.all.first { $0.id == "white" }!; white.name = "小白"
    let c = try! library.adopt(white, name: "小白"), other = try! library.add(calico, name: "麻糬")
    let b = Bench(library, page: .actions), s = b.settings, st = b.stage, view = find(b.host, CatStageView.self)!
    func settle(_ n: Int = 90) { for _ in 0..<n { st.step(1 / 60) }; view.frame(1 / 60) }
    /// 畫布上的一點，離中心多遠，1 是畫布的寬 → 視窗座標
    func place(_ f: V2) -> CGPoint { view.convert(CGPoint(x: view.bounds.midX + CGFloat(f.x) * view.bounds.width, y: view.bounds.midY + CGFloat(f.y) * view.bounds.width), to: nil) }
    func fingers(_ f: V2 = V2(), _ set: (Fingers) -> Void) -> Fingers { let e = Fingers(); e.at = place(f); set(e); return e }
    func pinch(_ k: CGFloat, _ f: V2 = V2()) { view.magnify(with: fingers(f) { $0.more = k - 1 }) }
    func under(_ f: V2) -> V2 { st.center + f * st.span }
    func head() -> V2 { Rig(pose: st.pose, yaw: st.yaw, coat: st.shown, pixels: V2(1, 1), unitsPerPixel: 1, ink: 0, border: 0, time: 0).headScreen }
    /// 頭離畫面中心多遠，1 是畫布的寬
    func off() -> Float { let d = (head() - st.center) / st.span; return max(abs(d.x), abs(d.y)) }
    func close(_ a: V2, _ b: V2, _ e: Float = 0.002) -> Bool { simd_distance(a, b) < e }
    let whole = (st.span, st.center)

    // 最小就是整隻
    settle(); ok(st.look == .whole && st.span == whole.0 && st.center == whole.1 && !b.has("全身"), "一開始是整隻，跟以前一樣大"); b.straight("動作頁有放大按鈕")
    pinch(0.6); settle(); ok(st.span == whole.0 && st.center == whole.1, "再縮也不會比整隻小")

    view.mouseDown(with: fingers { _ in }); view.mouseDragged(with: fingers { $0.dy = 40 }); view.mouseUp(with: fingers { _ in }); settle(); ok(st.look == .whole && st.center == whole.1, "整隻的時候上下拖不會動")

    // 兩指張開：指著的地方不動
    let f = V2(0.06, 0.10), at = under(f); pinch(1.6, f); pinch(1.5, f)
    ok(abs(whole.0 / st.span - 2.4) < 0.01 && close(under(f), at), "兩指張開放大到 2.4 倍，指著的地方不動 \(under(f) - at)")
    view.frame(1 / 60); ok(st.look == nil && b.has("全身"), "放大後多一顆回到整隻"); b.straight("放大")
    for _ in 0..<12 { pinch(1.6, f) }; ok(abs(whole.0 / st.span - PanelLens.most) < 0.01 && close(under(f), at) && st.closest, "最多放大 8 倍，指著的地方還是不動")
    pinch(0.05, f); pinch(0.05, f); pinch(0.05, f); view.magnify(with: fingers { $0.step = .ended }); settle(); ok(st.look == .whole && st.span == whole.0 && st.center == whole.1, "捏合回到整隻，位置跟原本一樣")
    pinch(1.04); view.magnify(with: fingers { $0.step = .ended }); settle(); ok(st.look == .whole && st.span == whole.0, "放開時幾乎是整隻，就回到整隻")

    // 滾輪、按鈕、快速鍵
    view.scrollWheel(with: fingers(f) { $0.fine = false; $0.dy = 3 }); let first = st.span; settle()
    ok(first == whole.0 && st.span < whole.0 * 0.7 && close(under(f), at, 0.004), "滑鼠滾輪往前是放大，慢慢變過去，指著的地方不動"); view.scrollWheel(with: fingers(f) { $0.fine = false; $0.dy = -4 }); settle(); ok(st.look == .whole, "往後是縮小")
    view.scrollWheel(with: fingers(f) { $0.keys = .command; $0.dy = 60 }); ok(st.span < whole.0 * 0.8, "⌘ 加兩指滑也是放大"); view.smartMagnify(with: fingers { _ in }); settle(); ok(st.look == .whole, "兩指點兩下回到整隻")
    view.smartMagnify(with: fingers(f) { _ in }); settle(); ok(abs(whole.0 / st.span - 3) < 0.02, "再點兩下放大 3 倍"); b.tap("全身"); settle(); ok(st.look == .whole && st.span == whole.0, "按「全身」回到整隻")
    b.tap("放大"); settle(); let one = st.span; b.tap("放大"); settle(); let two = st.span; b.tap("縮小"); settle()
    ok(abs(whole.0 / one - 1.5) < 0.01 && abs(whole.0 / two - 2.25) < 0.01 && abs(st.span - one) < 0.001, "按鈕一次 1.5 倍"); b.tap("縮小"); settle(); ok(st.look == .whole, "縮到整隻為止")
    b.w.makeKey(); for (k, name, good) in [("=", "⌘＋", { st.look == nil }), ("-", "⌘－", { st.look == .whole }), ("=", "⌘＋", { st.look == nil }), ("0", "⌘0", { st.look == .whole })] as [(String, String, () -> Bool)] {
        ok(b.w.performKeyEquivalent(with: NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: .command, timestamp: 0, windowNumber: b.w.windowNumber, context: nil, characters: k, charactersIgnoringModifiers: k, isARepeat: false, keyCode: 0)!), "收得到 \(name)"); settle(); ok(good(), name); pump(0.05)
    }

    // 移動：不會跑到貓的外面
    pinch(4); let mid = st.center; view.scrollWheel(with: fingers { $0.dx = -40; $0.dy = 25 }); let u = Float(view.bounds.width) / st.span
    ok(close(st.center, mid + V2(40, 25) / u), "放大後兩指滑是移動"); let here = st.center; view.rightMouseDragged(with: fingers { $0.dx = 30 }); ok(close(st.center, here - V2(30, 0) / u), "按住右鍵拖也是移動")
    // 按住左鍵拖：上下是移動，左右是轉動，一開始往哪邊就到放開為止
    func drag(_ steps: [(CGFloat, CGFloat)]) -> (V2, Float) { let c = st.center, y = st.yaw; view.mouseDown(with: fingers { _ in }); for (x, y) in steps { view.mouseDragged(with: fingers { $0.dx = x; $0.dy = y }) }; view.mouseUp(with: fingers { _ in }); return (st.center - c, st.yaw - y) }
    let up = drag([(1, 2), (0, 2), (3, 20), (-2, 6)]); ok(close(up.0, V2(0, 30) / u) && up.1 == 0, "放大後按住左鍵上下拖是移動，貓不會轉 \(up)")
    let side = drag([(2, 1), (3, 0), (20, 9)]); ok(abs(side.1 - 25 * 0.012) < 0.001, "左右拖還是轉動，手歪一點也不會移動 \(side)"); st.settle(); settle()
    for (x, y) in [(9999, 0), (-9999, 0), (0, 9999), (0, -9999)] as [(CGFloat, CGFloat)] {
        view.scrollWheel(with: fingers { $0.dx = x; $0.dy = y }); let d = abs(st.center - whole.1) + V2(st.span, st.span) / 2
        ok(max(d.x, d.y - PanelLens.trim * st.span / Framing.side) <= whole.0 / 2 + 0.001, "一直往旁邊滑，停在畫面的邊緣")
    }

    // 看著頭轉一圈、做每個動作，頭都還在畫面裡
    st.see(.head); settle(); ok(st.span < 1 && off() < 0.1, "看頭"); let near = st.span
    for p in PanelFacing.allCases { b.tap("看\(p.title)"); settle(); ok(off() < 0.12 && st.span == near, "放大看頭時轉到\(p.title)，頭還在中間 \(off())") }
    b.move(.leftMouseDown, CGPoint(x: 220, y: 300)); b.move(.leftMouseDragged, CGPoint(x: 300, y: 300)); b.move(.leftMouseUp, CGPoint(x: 300, y: 300)); settle(); ok(off() < 0.12, "拖曳轉動也是")
    var lost: [String] = []; for a in PanelMotion.rows.flatMap(\.actions) { st.play(a.mode); for _ in 0..<Int(a.length * 60) { st.step(1 / 60); if off() > 0.5 { lost.append(a.mode.rawValue); break } } }; ok(lost.isEmpty, "放大看頭時做每個動作，頭都在畫面裡 \(lost)")
    // 鏡頭還在移動時就轉動，也要看著頭；縮回整隻的路上，框線要留到縮完
    st.see(.whole); b.tap("看右側"); settle(); st.see(.head); settle(); let still = st.center; b.tap("看左側"); st.see(.whole); settle()
    st.see(.head); for _ in 0..<4 { st.step(1 / 60) }; st.turn(to: .right); settle(); ok(st.look == .head && close(st.center, still, 0.01), "還沒拉近完就轉動，看的還是頭 \(st.center - still)")
    let state = tr("stage.working"); ok(!b.says(state), "放大時不顯示狀態文字"); st.see(.whole); for _ in 0..<4 { st.step(1 / 60) }; pump(0.02)
    ok(st.span < whole.0 && !b.says(state), "還沒縮完，框線還在 \(whole.0 / st.span)"); settle(); wait { b.says(state) }; ok(st.span == whole.0 && b.says(state), "縮完才拿掉框線"); st.see(.head)
    settle(); b.tap("調整毛色"); settle(); ok(st.look == .head, "換頁不會跳回整隻"); b.tap("選\(other.name)"); settle(); ok(st.look == .whole, "換一隻貓就回到整隻"); b.tap("選\(c.name)"); settle()

    // 放大畫花紋
    b.tap("看左側"); b.tap("開始畫"); settle(); st.see(.body); settle(); ok(st.brush != nil && st.look == .body, "畫花紋時也能看身體")
    let to = V2(0, 0.05); for _ in 0..<8 { pinch(1.5, to) }; st.brush!.size = CoatPaint.sizes.lowerBound; settle(5); ok(abs(st.span * PanelLens.most / whole.0 - 1) < 0.01, "畫花紋時放到最大")
    func line(_ p: [V2]) { func go(_ t: NSEvent.EventType, _ f: V2) { let q = place(f); b.move(t, CGPoint(x: q.x, y: PanelView.size.height - q.y)) }; go(.leftMouseDown, p[0]); p.dropFirst().forEach { go(.leftMouseDragged, $0) }; go(.leftMouseUp, p.last!); pump(0.05) }
    func orange(_ f: V2) -> Bool {
        let n = 400, g = Preview.context(n, n, .clear); g.draw(PanelArt.shot(renderer, st.shown, st.pose, yaw: st.yaw, center: st.center, span: st.span, px: n)!, in: CGRect(x: 0, y: 0, width: n, height: n))
        let p = g.data!.assumingMemoryBound(to: UInt8.self) + Int((0.5 - f.y) * Float(n)) * g.bytesPerRow + Int((0.5 + f.x) * Float(n)) * 4; return Int(p[0]) - Int(p[2]) > 60
    }
    let a = V2(-0.1, 0.05), z = V2(0.1, 0.05); line([a, to, z]); wait { s.painted(c).count == 1 && st.coat.shapes.count == c.shapes.count + 1 }
    ok(s.painted(c).count == 1 && [a, to, z].allSatisfy(orange) && !orange(V2(0, 0.12)) && !orange(V2(0, -0.02)), "放到最大時用最細的筆畫，畫在滑鼠指的地方，不會變粗 \(s.painted(c).map(\.part)) \([a, to, z, V2(0, 0.12), V2(0, -0.02)].map(orange))")
    let yaw = st.yaw, n = s.painted(c).count; line([V2(0, -0.46), V2(0.1, -0.46), V2(0.2, -0.46)]); ok(s.painted(c).count == n && abs(st.yaw - yaw) > 0.1, "框外看不到，拖了是轉動，不會畫到")
    st.turn(to: .left); settle(); let old = st.span; view.mouseDown(with: fingers(to) { _ in }); pinch(0.5); ok(st.span == old || st.canvas!.busy == false, "正在畫的時候不會縮放"); st.canvas!.up()
    b.tap("畫好了"); settle(); ok(st.look == .whole && st.span == whole.0, "畫好了就回到整隻")

    // 體型不同，最小還是整隻；放大一樣看得到細節
    for (name, p) in [("最小", smallest), ("最大", largest)] {
        st.settle(); s.reshape(c, p); pump(0.1); settle(180); let all = (st.span, st.center)
        st.see(.head); settle(); ok(off() < 0.12 && st.span < all.0 * 0.75, "體型\(name)：看頭 \(st.span)"); st.see(.whole); settle(); ok(st.span == all.0 && st.center == all.1, "體型\(name)：回到整隻")
    }
    b.close()
}
