import AppKit
import simd

/// 用畫筆畫花紋：真的送滑鼠事件去畫，再看設定、畫面和匯出的檔案
@MainActor func painting() {
    let library = CatLibrary(builtIn: [], folder: temp.appendingPathComponent("cats-\(getpid())"))
    var white = CoatTemplates.all.first { $0.id == "white" }!; white.name = "小白"
    let c = try! library.adopt(white, name: "小白"), other = try! library.add(calico, name: "麻糬")
    let b = Bench(library, page: .coat), s = b.settings, st = b.stage, view = find(b.host, CatStageView.self)!
    /// 畫布上的一點換成視窗座標。x、y 是離畫布中心幾單位
    func at(_ x: Float, _ y: Float) -> CGPoint {
        let u = view.bounds.width / CGFloat(st.span), p = view.convert(CGPoint(x: view.bounds.midX + CGFloat(x) * u, y: view.bounds.midY + CGFloat(y) * u), to: nil)
        return CGPoint(x: p.x, y: PanelView.size.height - p.y)
    }
    /// 站好、鏡頭停好，再畫一幀讓畫布知道貓在哪
    func settle() { for _ in 0..<90 { st.step(1 / 60) }; view.frame(1 / 60) }
    func line(_ p: [CGPoint]) { b.move(.leftMouseDown, p[0]); for q in p.dropFirst() { b.move(.leftMouseDragged, q) }; b.move(.leftMouseUp, p.last!); pump(0.05) }
    func painted() -> [Coat.Shape] { s.painted(c) }

    b.straight("毛色頁有畫花紋"); b.tap("開始畫"); settle()
    ok(st.brush != nil && st.coat.id == "panel-paint" && b.says("直接畫在左邊的貓身上"), "按開始畫，大貓變成畫布"); b.straight("畫花紋")
    ok(b.has("底色的顏色") && b.has("橘色的顏色") && !b.has("眼睛的顏色") && !b.has("改名"), "只列畫筆能用的顏色")
    ok(!b.has("主色的顏色") && st.brush?.color == "orange", "白貓的主色也是白的，不列；一開始拿的筆畫下去看得見")
    ok(cats.allSatisfy { $0.inks.contains { $0.id == "main" } }, "其他貓的主色有列")
    let still = "\(st.pose)"; st.step(1); ok("\(st.pose)" == still, "畫的時候貓不會動")

    // 畫、換顏色、轉動
    b.tap("看左側"); settle(); let side = [at(-0.05, -0.05), at(0, -0.05), at(0.05, -0.05)]
    line(side); ok(painted().map(\.part) == ["torso"] && painted()[0].color == "orange", "在左側身體畫一筆，存成軀幹的花紋 \(painted().map(\.part))")
    ok(wait { st.coat.shapes.count == c.shapes.count + 1 } && st.wet.isEmpty && s.dressed(c).shapes == st.coat.shapes, "大貓和桌面的貓都有這一筆")
    b.tap("深色花紋的顏色"); ok(st.brush?.color == "dark" && s.coatEdits[c.id]?.colors.isEmpty == true, "點顏色只是換筆，不會改到毛色")
    line([at(0, -0.05)]); ok(painted().count == 2 && s.dressed(c).colors["dark"] == CoatPaint.spare["dark"], "白貓原本沒有深色，畫下去就有")
    b.tap("深橘"); ok(s.dressed(c).colors["dark"] == "#B4682B", "換掉這個顏色，畫過的跟著變")
    let yaw = st.yaw, before = painted(); line([at(-0.7, 0.35), at(-0.6, 0.35), at(-0.5, 0.35)])
    ok(abs(st.yaw - yaw) > 0.1 && painted() == before, "拖曳旁邊的空白處是轉動，不會畫到")

    // 復原、清掉
    b.tap("復原"); ok(painted().count == 1, "復原一筆"); b.w.makeKey()
    ok(b.w.performKeyEquivalent(with: NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: .command, timestamp: 0, windowNumber: b.w.windowNumber, context: nil, characters: "z", charactersIgnoringModifiers: "z", isARepeat: false, keyCode: 6)!) && wait { painted().isEmpty }, "⌘Z 也能復原，全部復原後不留紀錄")
    settle(); b.tap("看左側"); settle(); line(side); b.tap("清掉畫的"); ok(painted().isEmpty, "清掉畫的"); b.tap("復原"); ok(painted().count == 1, "清掉之後還能復原")

    // 滑鼠在畫布上時桌面的貓要讓開，離開就回來
    func hover(_ p: CGPoint) -> CGPoint {
        let e = NSEvent.mouseEvent(with: .mouseMoved, location: CGPoint(x: p.x, y: PanelView.size.height - p.y), modifierFlags: [], timestamp: 0, windowNumber: b.w.windowNumber, context: nil, eventNumber: 0, clickCount: 0, pressure: 0)!
        view.mouseMoved(with: e); return b.w.convertPoint(toScreen: e.locationInWindow)
    }
    let on = hover(at(0, 0)), off = b.w.convertPoint(toScreen: CGPoint(x: 900, y: 300))
    ok(st.canvas!.covers(on) && !st.canvas!.covers(off), "滑鼠在畫布上，桌面的貓讓開；到右邊就回來"); let ink = st.brush; st.brush = nil
    ok(!st.canvas!.covers(on), "沒有在畫就不用讓開"); st.brush = ink; pump(0.1); settle()

    // 粗細、拉近
    let knob = st.brush!.size; b.tap(at: b.spot("粗細", 0.95)); ok(st.brush!.size > knob * 2 && st.sample > 0, "粗細滑桿")
    b.tap("頭"); settle(); ok(st.span < 1.2, "拉近看頭"); b.straight("拉近看頭"); b.tap("看正面"); settle()
    b.tap(at: b.spot("粗細", 0.2)); let n = painted().count; line([at(0, 0.10), at(0, 0.04)])
    ok(painted().count > n && painted().last!.part == "head" && painted().last!.pts!.allSatisfy { abs($0[0]) < 25 }, "拉近時畫在額頭正中間，位置沒有跑掉")

    // 畫滿了
    let much = Array(repeating: painted()[0], count: 290), was = painted(); s.draw(c, much); pump(0.1); line([at(0, 0.10), at(0, 0.04)])
    ok(painted().count == 290 && b.says("已經畫得很滿了"), "畫滿了會說明，不會再加"); b.tap("知道了"); s.draw(c, was); pump(0.1)

    // 匯出再匯入
    let baked = s.dressed(c), file = temp.appendingPathComponent("p.meowcat"); try! CatFile.data(baked).write(to: file)
    let back = try? CatFile.read(file); ok(back?.shapes == baked.shapes && back?.colors["orange"] == baked.colors["orange"], "匯出的檔案有畫的花紋，讀回來一樣")
    let saved = try! JSONEncoder().encode(s.coatEdits); ok((try? JSONDecoder().decode([String: CoatEdit].self, from: saved)) == s.coatEdits, "存進設定再讀回來一樣")
    ok((try? JSONDecoder().decode(CoatEdit.self, from: Data(##"{"colors":{"main":"#000000"}}"##.utf8)))?.painted == nil, "讀得了舊版的設定")

    // 離開
    b.tap("畫好了"); ok(st.brush == nil && wait { st.coat.id == c.id } && painted().count > 1 && b.has("開始畫"), "按畫好了，花紋留著，大貓變回來")
    b.tap("恢復原本毛色"); ok(s.coatEdits[c.id] == nil && st.coat.look == c.look, "恢復原本毛色，畫的也拿掉")
    b.tap("開始畫"); b.tap("調整體型"); ok(st.brush == nil, "切到別頁就結束"); b.tap("調整毛色"); b.tap("開始畫"); b.tap("選\(other.name)")
    ok(st.brush == nil && wait { st.coat.id == other.id }, "換一隻貓就結束"); b.close()
}

/// 每種基本毛色，拿每一支筆畫一筆：正在畫和畫完，大貓上看到的都是那支筆的顏色
@MainActor func inking() {
    var wrong: [String] = []
    for t in CoatTemplates.all {
        let s = Settings(store: nil), c = t, st = PanelStage(coat: s.dressed(c).forPainting), yaw = PanelFacing.left.yaw; st.drag(yaw - st.yaw, dt: 0)
        for ink in c.inks {
            s.draw(c, []); st.coat = s.dressed(c).forPainting; st.brush = PaintBrush(color: ink.id); st.settle(); for _ in 0..<30 { st.step(1 / 60) }
            let g = PanelArt.rig(st.shown, st.pose, yaw: st.yaw, center: st.center, span: st.span, px: 300, ink: 0.011, border: 0.026, time: 0), at = g.screen(7) + V2(-0.04, -0.02)
            func look() -> [Float] {
                let c = Preview.context(300, 300, .clear); c.draw(renderer.image(g, coat: st.shown, size: 300)!, in: CGRect(x: 0, y: 0, width: 300, height: 300)); let q = (at - st.center) / st.span
                let p = c.data!.assumingMemoryBound(to: UInt8.self) + Int((0.5 - q.y) * 300) * c.bytesPerRow + Int((0.5 + q.x) * 300) * 4; return (0..<3).map { Float(p[$0]) / 255 }
            }
            var k = CoatPaint.Stroke(color: ink.id); k.drag(CoatSkin(g), from: nil, to: at - st.center, radius: 0.05); st.wet = k.shapes; let during = look()
            s.draw(c, CoatPaint.add(k, to: [])); st.coat = s.dressed(c).forPainting; let after = look(), want = Coat.rgb(s.dressed(c).colors[ink.id] ?? CoatPaint.spare[ink.id]!)
            // 有光影，亮度會差一點，看三個顏色的比例
            func far(_ p: [Float]) -> Float { let m = max(0.05, p.max()!), n = max(0.05, max(want.x, want.y, want.z)); return max(abs(p[0] / m - want.x / n), abs(p[1] / m - want.y / n), abs(p[2] / m - want.z / n)) }
            if far(during) > 0.14 || far(after) > 0.14 { wrong.append("\(t.id) \(ink.id) 畫的時候 \(during) 畫完 \(after)") }
        }
    }
    renderer.forgetCoats(); ok(wrong.isEmpty, "每種毛色拿每支筆畫，正在畫和畫完都是那支筆的顏色 \(wrong.count) \(wrong.prefix(3))")
}

/// 不開面板，只看筆畫：點哪裡畫哪裡、怎麼合併、要多久
@MainActor func brushwork() { inking(); aim(); spill(); strokes(); speed() }

private let views: [Float] = [-.pi / 2, .pi, .pi / 2, 0, -0.8, 2.3]
private let pixels = 400, span: Float = 1.9
private func rig(_ yaw: Float, _ c: Coat) -> Rig {
    PanelArt.rig(c, PanelMotion.posing(yaw: yaw), yaw: yaw, center: V2(0.02, 0.5), span: span, px: Float(pixels), ink: 0.011, border: 0.026, time: 0)
}
private func bitmap(_ c: Coat, _ yaw: Float) -> (Int, Int) -> [Int] {
    let g = Preview.context(pixels, pixels, .clear); g.draw(renderer.image(rig(yaw, c), coat: c, size: pixels)!, in: CGRect(x: 0, y: 0, width: pixels, height: pixels))
    return { x, y in let p = g.data!.assumingMemoryBound(to: UInt8.self) + y * g.bytesPerRow + x * 4; return [Int(p[0]), Int(p[1]), Int(p[2]), Int(p[3])] }
}
private func unit(_ x: Int, _ y: Int) -> V2 { V2(Float(x) + 0.5 - Float(pixels) / 2, Float(pixels) / 2 - Float(y) - 0.5) * span / Float(pixels) }
private var blank: Coat = { var c = CoatTemplates.all.first { $0.id == "white" }!; c.id = "paint-check"; c.shapes = []; c.colors["base"] = "#FFFFFF"; c.colors["main"] = "#FF0000"; return c }()
/// 畫布上紅的地方
private func red(_ p: [Int]) -> Bool { p[3] > 200 && p[0] - p[1] > 70 && p[0] - p[2] > 70 }

/// 畫面上點哪裡，就要畫在那裡：CoatSkin 的算法和 Shader 要一致
private func aim() {
    for (name, body) in [("標準", Physique()), ("最小", smallest), ("最大", largest)] {
        var tried = 0, missed: [String] = [], parts = Set<Int>(); blank.physique = body
        for yaw in views {
            let skin = CoatSkin(rig(yaw, blank)), clean = bitmap(blank, yaw)
            var wrong = 0, edge = 0
            for y in stride(from: 20, to: pixels - 20, by: 9) { for x in stride(from: 20, to: pixels - 20, by: 9) {
                let p = clean(x, y), fur = p[3] == 255 && min(p[0], p[1], p[2]) > 150 && max(p[0], p[1], p[2]) - min(p[0], p[1], p[2]) < 40, hit = skin.hit(unit(x, y))
                // 白邊也是白的，只看「畫面上有深色或有顏色，卻說沒打到」和「畫面上是空的，卻說打到」
                if hit != nil && p[3] < 200 { wrong += 1 }
                edge += 1
                guard fur, let hit, (x + y * 3) % 7 == 0 else { continue }
                var s = CoatPaint.Stroke(color: "main"); let dab = skin.dab(hit, x % 2 == 0 ? 0.012 : 0.035); s.add(dab); if s.isEmpty { continue }
                var c = blank; c.shapes = CoatPaint.add(s, to: []); tried += 1; dab.forEach { parts.insert($0.part) }
                let got = bitmap(c, yaw); if ![(0, 0), (2, 0), (-2, 0), (0, 2), (0, -2)].contains(where: { red(got(x + $0.0, y + $0.1)) }) { missed.append("\(Int(yaw * 57)) 度 \(x),\(y)") }
            } }
            ok(wrong == 0, "體型\(name)、\(Int(yaw * 57)) 度：沒有把空白處當成貓（\(edge) 點）")
        }
        ok(tried > 60 && Float(missed.count) <= Float(tried) * 0.03, "體型\(name)：點 \(tried) 個地方，\(missed.count) 個沒畫在點的位置 \(missed.prefix(4))")
        ok(parts.count == 9, "體型\(name)：九個部位都畫得到 \(parts.sorted().map { Coat.parts[$0] })")
    }
    blank.physique = nil; renderer.forgetCoats()
}

/// 點一下只畫到圓點那麼大，不會染到旁邊。尾巴一筆就是一整圈，另外看
private func spill() {
    let r: Float = 0.04, full = Float.pi * pow(r / span * Float(pixels), 2); var all: [Float] = [], worst = (Float(0), "")
    for yaw in views {
        let skin = CoatSkin(rig(yaw, blank))
        for y in stride(from: 14, to: pixels, by: 22) { for x in stride(from: 14, to: pixels, by: 22) {
            guard let hit = skin.hit(unit(x, y)) else { continue }
            let dab = skin.dab(hit, r); if dab.isEmpty || dab.contains(where: { $0.part == 6 }) { continue }
            var s = CoatPaint.Stroke(color: "main"); s.add(dab); var c = blank; c.shapes = s.shapes; let got = bitmap(c, yaw); var out: Float = 0
            for j in 0..<pixels { for i in 0..<pixels where simd_length(unit(i, j) - unit(x, y)) > r * 1.4 && red(got(i, j)) { out += 1 } }
            all.append(out / full); if out / full > worst.0 { worst = (out / full, "\(Int(yaw * 57)) 度 \(x),\(y)") }
        } }
    }
    let mean = all.reduce(0, +) / Float(max(1, all.count))
    ok(all.count > 100 && mean < 0.08 && worst.0 < 1.2, String(format: "點 %d 個地方，平均多塗 %.0f%%，最多 %.0f%%（%@）", all.count, mean * 100, worst.0 * 100, worst.1))
}

/// 筆畫的合併：洞、同色相連、壓在上面的顏色
private func strokes() {
    let skin = CoatSkin(rig(.pi, blank))
    func draw(_ color: String, _ r: Float, _ p: [(Int, Int)], on old: [Coat.Shape] = []) -> [Coat.Shape] {
        var s = CoatPaint.Stroke(color: color), last: V2?; for q in p { let u = unit(q.0, q.1); s.drag(skin, from: last, to: u, radius: r); last = u }
        return CoatPaint.add(s, to: old)
    }
    func look(_ shapes: [Coat.Shape]) -> (Int, Int) -> [Int] { var c = blank; c.shapes = shapes; return bitmap(c, .pi) }
    let ring = draw("main", 0.015, [(175, 205), (215, 205), (215, 240), (175, 240), (175, 205)]), a = look(ring)
    ok(red(a(175, 222)) && red(a(195, 205)) && !red(a(195, 222)), "畫一個圈，中間會留空"); ok(ring.count > 1, "有洞的切成 \(ring.count) 塊")
    let one = draw("main", 0.03, [(180, 220), (200, 220)]), two = draw("main", 0.03, [(195, 220), (220, 220)], on: one)
    ok(one.count == 1 && two.count == 1, "同色又相連的合成一塊")
    let dot = draw("base", 0.012, [(200, 220)], on: two), b = look(dot); ok(red(b(188, 220)) && !red(b(200, 220)), "用底色蓋過去就是拿掉")
    let more = draw("main", 0.03, [(200, 236)], on: dot), c = look(more); ok(red(c(200, 236)), "旁邊再畫紅的")
    let far = draw("main", 0.012, [(180, 218)], on: dot); ok(!red(look(far)(200, 220)), "再畫同色，不會把上面的底色點蓋掉")
    ok(draw("main", 0.12, [(180, 220), (220, 220)], on: more).allSatisfy { $0.color == "main" }, "整片蓋過去，底下的別的顏色就不留")
    // 同樣的 100 個地方輪流換顏色畫四輪，花紋不會越積越多
    var many = one, sizes: [Int] = []
    var slow = 0.0
    for i in 0..<400 {
        let t0 = CACurrentMediaTime(); many = draw(["main", "base", "dark"][i % 3], 0.02, [(170 + i % 100 * 7 % 55, 205 + i % 100 * 11 % 40)], on: many); slow = max(slow, (CACurrentMediaTime() - t0) * 1000)
        if i % 100 == 99 { sizes.append(many.count) }
    }
    ok(slow < 60, String(format: "放開滑鼠時的合併，最久 %.1f ms", slow))
    let n = many.reduce(0) { $0 + ($1.pts?.count ?? 0) }; ok(sizes.last! <= sizes[0] + 10 && n < 6000, "同一塊來回畫 400 筆，塊數 \(sizes)、\(n) 點，沒有一直變多")
    var full = blank; full.shapes = Array(repeating: one[0], count: 290); ok(CoatPaint.full(full) && !CoatPaint.full(blank), "快到檔案上限就不讓畫")
}

/// 畫的時候每動一下要多久：算位置、合併、重畫貼圖
private func speed() {
    guard let q = renderer.device.makeCommandQueue(), let t = blank.texture(renderer.device, q) else { return ok(false, "貼圖") }
    let skin = CoatSkin(rig(.pi, blank)); var s = CoatPaint.Stroke(color: "main"), last: V2?, times: [Double] = []
    for i in 0..<300 {
        let k = Float(i) / 20, u = unit(Int(200 + 45 * cos(k)), Int(222 + 22 * sin(k * 1.7))), t0 = CACurrentMediaTime()
        s.drag(skin, from: last, to: u, radius: 0.02); var c = blank; c.shapes = s.shapes; _ = c.repaint(t, c.look.parts(since: blank.look), renderer.device, q)
        times.append((CACurrentMediaTime() - t0) * 1000); last = u
    }
    let mid = times.sorted()[150]; ok(mid < 10, String(format: "畫一筆長的，每動一下 %.1f ms", mid))
}
