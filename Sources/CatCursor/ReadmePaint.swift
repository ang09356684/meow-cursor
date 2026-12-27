import AppKit

/// README「畫花紋」的動畫：在真的控制面板上，把白貓一筆一筆畫成三花貓。每種語言一張，輸出 frames/<語言>/*.png，由 scripts/readme.sh 做成 GIF。
/// 面板、筆畫、指標都用 app 的程式：滑鼠在面板上是貓，在畫布上是圓圈，在貓旁邊是手。
enum ReadmePaint {
    private static let fps = 15.0, span = Framing.home.span, center = Framing.home.center, brush: Float = 0.05, turn: (from: Float, to: Float) = (-0.75, -2.4)

    // MARK: 花紋

    /// 一筆。位置從畫布中心算，1 是貓的站高。closed 是一塊：先描一圈邊，再一路往中間塗滿
    private struct Mark { let color: String, seconds: Double, closed: Bool, path: [V2] }
    private static func oval(_ x: Float, _ y: Float, _ w: Float, _ h: Float, tilt: Float) -> [V2] {
        (0..<8).map { let a = Float($0) / 8 * 2 * .pi + 1.6, p = V2(cos(a) * w, sin(a) * h); return V2(x + p.x * cos(tilt) - p.y * sin(tilt), y + p.x * sin(tilt) + p.y * cos(tilt)) }
    }
    /// 尾尖、肚子、臉、尾巴、屁股
    private static let front = [
        Mark(color: "orange", seconds: 0.4, closed: false, path: [V2(-0.61, 0.53), V2(-0.56, 0.42), V2(-0.50, 0.31)]),
        Mark(color: "orange", seconds: 0.5, closed: true, path: oval(-0.10, -0.145, 0.042, 0.05, tilt: 0.3)),
        Mark(color: "main", seconds: 0.9, closed: true, path: [V2(0.065, 0.235), V2(0.14, 0.195), V2(0.21, 0.145), V2(0.26, 0.08), V2(0.255, 0.0), V2(0.20, -0.04), V2(0.13, 0.0), V2(0.075, 0.06), V2(0.06, 0.15)]),
        Mark(color: "main", seconds: 0.4, closed: false, path: [V2(-0.46, 0.245), V2(-0.40, 0.15), V2(-0.33, 0.06), V2(-0.27, -0.01)]),
        Mark(color: "main", seconds: 0.5, closed: true, path: [V2(-0.29, 0.02), V2(-0.22, 0.01), V2(-0.17, -0.02), V2(-0.21, -0.055), V2(-0.28, -0.05)])]
    /// 轉到另一面：屁股、臉、肩膀
    private static let back = [
        Mark(color: "main", seconds: 0.75, closed: true, path: [V2(0.13, -0.005), V2(0.20, 0.02), V2(0.285, 0.0), V2(0.315, -0.09), V2(0.29, -0.185), V2(0.215, -0.15), V2(0.165, -0.08)]),
        Mark(color: "orange", seconds: 0.9, closed: true, path: [V2(-0.105, 0.235), V2(-0.17, 0.19), V2(-0.25, 0.145), V2(-0.30, 0.08), V2(-0.295, 0.0), V2(-0.24, -0.04), V2(-0.17, 0.0), V2(-0.115, 0.06), V2(-0.10, 0.15)]),
        Mark(color: "orange", seconds: 0.5, closed: true, path: oval(0.0, -0.13, 0.04, 0.05, tilt: -0.3))]

    /// 這一筆畫到 t（0–1）時筆在哪
    private static func point(_ m: Mark, _ t: Float) -> V2 {
        let n = m.path.count
        /// 經過每一點的平滑曲線
        func curve(_ x: Float) -> V2 {
            let i = Int(floor(x)), f = x - Float(i)
            func at(_ k: Int) -> V2 { m.path[m.closed ? ((k % n) + n) % n : min(n - 1, max(0, k))] }
            let a = at(i - 1), b = at(i), c = at(i + 1), d = at(i + 2), u = (c - a) * f, v = (a * 2 - b * 5 + c * 4 - d) * (f * f), w = (b * 3 - a - c * 3 + d) * (f * f * f)
            return (b * 2 + u + v + w) * 0.5
        }
        guard m.closed else { return curve(t * Float(n - 1)) }
        let mid = m.path.reduce(V2(), +) / Float(n), turns: Float = 2.7, x = t * turns, p = curve(x.truncatingRemainder(dividingBy: 1) * Float(n))
        return mid + (p - mid) * (1 - 0.88 * clamp01((x - 1.05) / (turns - 1.05)))
    }

    // MARK: 演一遍

    @MainActor static func write(_ r: Renderer, _ l: Language, to dir: String) {
        _ = NSApplication.shared; L10n.choice = l
        let size = PanelView.size, all = CGRect(origin: .zero, size: size)
        func at(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: size.height - y) }
        // 按鈕在面板上的位置，每種語言都一樣（文字長短只會往左邊長）
        let start = at(947, 400), done = at(943, 542), inks = ["main": at(625, 108), "orange": at(728, 108)], middle = at(220, 294), canvas = CGRect(x: 24, y: size.height - 490, width: 392, height: 392), unit = canvas.width / CGFloat(span)

        let lib = CatLibrary(builtIn: [], folder: nil), s = Settings(store: nil), art = PanelArt(renderer: r)
        var blank = CoatTemplates.all.first { $0.id == "calico" }!; blank.shapes = []
        let me = try! lib.adopt(blank, name: ReadmeArt.names[l]![0]); s.catID = me.id
        let stage = PanelStage(coat: s.dressed(me)); stage.drag(turn.from - stage.yaw, dt: 0); for _ in 0..<60 { stage.step(1 / 60) }

        let brain = Brain(); brain.scale = 80
        var f = InputFrame(), o = CatFrame(), tick = 0; f.dt = 1 / 60; f.pointer = at(770, 470)
        func think() { f.time = Double(tick) / 60; o = brain.update(f); tick += 1 }
        for _ in 0..<90 { think() }

        var pen = f.pointer, down = false, turning = false, painted: [Coat.Shape] = [], seen: CGFloat = 1, shot = 0, kept: (key: String, im: CGImage)?, first: CGImage?, last: CGImage?
        func save(_ im: CGImage) { Preview.write(im, String(format: "%@/%03d.png", dir, shot)); shot += 1; last = im; if first == nil { first = im } }
        func frame() {
            let from = f.pointer; f.left = down
            for j in 1...4 { let k = CGFloat(j) / 4; f.pointer = CGPoint(x: from.x + (pen.x - from.x) * k, y: from.y + (pen.y - from.y) * k); think(); stage.step(1 / 60) }
            // 畫花紋時大貓站著不動，只有滑鼠在動的那幾格不用重畫面板
            let key = stage.brush.map { "\($0.color) \(stage.yaw) \(painted.count) \(down && !turning ? shot : 0) \(stage.pose.v)" }
            if key == nil || kept?.key != key { kept = ControlPanel.image(library: lib, art: art, settings: s, stage: stage, dark: false, page: .coat).map { (key ?? "", $0) } }
            guard let panel = kept?.im else { return }
            let c = Preview.context(Int(size.width), Int(size.height), .white), over = stage.brush != nil && canvas.contains(pen)
            c.interpolationQuality = .high; c.draw(panel, in: all)
            seen = max(0, min(1, seen + (over ? -0.34 : 0.34))); if seen > 0 { cat(c) }
            if over { cursor(c) }
            save(c.makeImage()!)
        }
        /// 當指標的貓，花紋跟著畫好的變
        func cat(_ c: CGContext) {
            let z = CGFloat(brain.scale), side = CGFloat(Rig.canvasSpan) * z, m = Rig.canvasCenter, coat = s.dressed(me)
            let rig = PanelArt.rig(coat, o.pose, yaw: o.yaw, center: m, span: Rig.canvasSpan, px: Float(side * 2), ink: 1.1 / Float(z), border: 2.4 / Float(z), time: 0)
            c.saveGState(); c.setAlpha(seen); c.beginTransparencyLayer(auxiliaryInfo: nil)
            if let im = r.image(rig, coat: coat, size: Int(side * 2)) { c.draw(im, in: CGRect(x: o.root.x + CGFloat(m.x) * z - side / 2, y: o.root.y + CGFloat(m.y) * z - side / 2, width: side, height: side)) }
            c.translateBy(x: pen.x, y: pen.y); o.yarn = false; Marker.draw(in: c, frame: o, style: .laser, yarn: PanelKnit.cg(Coat.rgb(blank.yarn)), scale: z)
            c.endTransparencyLayer(); c.restoreGState()
        }
        /// 畫布上的滑鼠：貓身上是筆的圓圈（樣子同 PaintCanvas），旁邊是手
        func cursor(_ c: CGContext) {
            if !turning, skin().hit(V2(Float((pen.x - middle.x) / unit), Float((pen.y - middle.y) / unit))) != nil {
                let q = CGFloat(brush) * unit
                for (g, w) in [(CGColor.white, 3.5), (CGColor(srgbRed: 0.13, green: 0.10, blue: 0.10, alpha: 1), 1.6)] {
                    c.setStrokeColor(g); c.setLineWidth(w); c.setLineCap(.round); c.addEllipse(in: CGRect(x: pen.x - q, y: pen.y - q, width: q * 2, height: q * 2))
                    c.move(to: CGPoint(x: pen.x - 5, y: pen.y)); c.addLine(to: CGPoint(x: pen.x + 5, y: pen.y)); c.move(to: CGPoint(x: pen.x, y: pen.y - 5)); c.addLine(to: CGPoint(x: pen.x, y: pen.y + 5)); c.strokePath()
                }
            } else {
                let hand = turning ? NSCursor.closedHand : .openHand, z = hand.image.size, k = 1.25
                guard let im = hand.image.cgImage(forProposedRect: nil, context: nil, hints: nil) else { return }
                c.draw(im, in: CGRect(x: pen.x - hand.hotSpot.x * k, y: pen.y - (z.height - hand.hotSpot.y) * k, width: z.width * k, height: z.height * k))
            }
        }
        func skin() -> CoatSkin { CoatSkin(PanelArt.rig(stage.shown, stage.pose, yaw: stage.yaw, center: center, span: span, px: 400, ink: 0, border: 0, time: 0)) }

        func ease(_ t: Double) -> Double { t * t * (3 - 2 * t) }
        func run(_ seconds: Double, _ act: (Double) -> Void = { _ in }) { let k = max(1, Int((seconds * fps).rounded())); for i in 1...k { act(Double(i) / Double(k)); frame() } }
        func go(_ to: CGPoint, _ seconds: Double) { let a = pen; run(seconds) { t in let e = CGFloat(ease(t)); pen = CGPoint(x: a.x + (to.x - a.x) * e, y: a.y + (to.y - a.y) * e + sin(e * .pi) * 10) } }
        func click(_ to: CGPoint, _ seconds: Double, _ act: () -> Void) { go(to, seconds); down = true; act(); run(0.14); down = false }
        func paint(_ marks: [Mark]) {
            func px(_ v: V2) -> CGPoint { CGPoint(x: middle.x + CGFloat(v.x) * unit, y: middle.y + CGFloat(v.y) * unit) }
            for m in marks {
                let far = stage.brush?.color != m.color || pen.x > canvas.maxX
                if stage.brush?.color != m.color { click(inks[m.color]!, 0.5) { stage.brush = PaintBrush(color: m.color, size: brush) } }
                go(px(point(m, 0)), far ? 0.4 : 0.25); down = true
                let skin = skin(); var k = CoatPaint.Stroke(color: m.color), at: V2?, so: Float = 0
                run(m.seconds) { t in
                    let to = Float(t); for j in 1...8 { let q = point(m, so + (to - so) * Float(j) / 8); k.drag(skin, from: at, to: q, radius: brush); at = q }
                    so = to; stage.wet = k.shapes; pen = px(at!)
                }
                down = false; stage.past.append(painted); painted = CoatPaint.add(k, to: painted); s.draw(me, painted); stage.coat = s.dressed(me).forPainting
            }
        }

        run(0.3)
        click(start, 0.5) { stage.brush = PaintBrush(color: "main", size: brush); stage.coat = s.dressed(me).forPainting }
        paint(front)
        // 拖貓旁邊的空白處，轉到另一面
        go(at(385, 420), 0.3); turning = true; down = true
        let grab = pen, wide = turn.to - turn.from
        run(0.7) { t in let e = Float(ease(t)); stage.drag(PanelStage.wrap(turn.from + wide * e - stage.yaw), dt: 0); pen.x = grab.x + CGFloat(wide * e / 0.012) }
        turning = false; down = false
        paint(back)
        click(done, 0.55) { stage.brush = nil; stage.coat = s.dressed(me) }
        go(at(600, 520), 1.3); run(0.8)
        // 淡回白貓，重播才接得起來
        let end = last!, begin = first!
        for i in 1...7 { let c = Preview.context(Int(size.width), Int(size.height), .white); c.draw(end, in: all); c.setAlpha(CGFloat(i) / 7); c.draw(begin, in: all); save(c.makeImage()!) }
    }
}
