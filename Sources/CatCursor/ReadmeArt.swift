import AppKit
import SwiftUI

/// README 的圖，由 scripts/readme.sh 執行。用基本毛色的貓，不用任何人自己的貓。
/// 輸出：coats/<毛色>.png、panel/<語言>-<頁>.png、frames/<動作>/*.png 與 frames/hero/*.png（再由 readme.sh 做成 GIF）。
enum ReadmeArt {
    static let fps = 16.0
    private static let paper = CGColor(srgbRed: 0.957, green: 0.925, blue: 0.878, alpha: 1)
    private static func template(_ id: String) -> Coat { CoatTemplates.all.first { $0.id == id }! }
    private static let names: [Language: [String]] = [.zh: ["麻糬", "橘子", "墨墨"], .hans: ["麻薯", "橘子", "墨墨"], .en: ["Mochi", "Ginger", "Domino"], .ja: ["もち", "みかん", "すみ"],
                                                      .th: ["โมจิ", "ส้มจี๊ด", "ถ่าน"], .ko: ["모찌", "귤이", "까미"], .es: ["Mochi", "Canela", "Dominó"]]

    @MainActor static func write(_ r: Renderer, to dir: String) {
        _ = NSApplication.shared
        func folder(_ s: String) -> String { let d = "\(dir)/\(s)"; try! FileManager.default.createDirectory(atPath: d, withIntermediateDirectories: true); return d }
        let art = PanelArt(renderer: r), coats = folder("coats"), panel = folder("panel")
        for t in CoatTemplates.all { if let s = art.template(t, size: CGSize(width: 400, height: 400)) { Preview.write(s.image, "\(coats)/\(t.id).png") } }
        for (l, n) in names { L10n.choice = l; pages(art, l, n, panel) }
        L10n.choice = .en
        for a in PanelMotion.rows.flatMap(\.actions) { action(r, a, folder("frames/\(a.mode.rawValue)")) }
        hero(r, folder("frames/hero"))
    }

    @MainActor private static func pages(_ art: PanelArt, _ l: Language, _ n: [String], _ dir: String) {
        let lib = CatLibrary(builtIn: [], folder: nil), s = Settings(store: nil)
        let c = try! lib.adopt(template("calico"), name: n[0]); _ = try! lib.add(template("orange"), name: n[1]); let tux = try! lib.add(template("tuxedo"), name: n[2])
        func save(_ page: PanelPage, _ cat: Coat, _ name: String, draft: CatDraft? = nil) {
            s.catID = cat.id
            let stage = PanelStage(coat: draft?.coat.borrowed("panel-draft") ?? s.dressed(cat))
            if let im = ControlPanel.image(library: lib, art: art, settings: s, stage: stage, dark: false, page: page, draft: draft) { Preview.write(im, "\(dir)/\(l.rawValue)-\(name).png") }
        }
        save(.actions, c, "actions"); save(.coat, c, "coat"); save(.actions, c, "new", draft: CatDraft(template: "siamese"))
        s.reshape(tux, PanelPreset.all[0].physique(on: tux.homePhysique)); save(.shape, tux, "shape")
    }

    /// 一個動作：站著 → 演完 → 站著，頭尾接得起來
    private static func action(_ r: Renderer, _ a: PanelAction, _ dir: String) {
        let stage = PanelStage(coat: template("calico")), n = 300, s = CGFloat(n)
        stage.drag(a.yaw - stage.yaw, dt: 0); stage.play(a.mode)
        let unit = s / 1.86, center = V2(a.mode == .meow ? 0.2 : 0, 0.58)   // 喵的對話框在右邊，要留位置
        for i in 0..<Int((Double(a.length) + 0.3) * fps) {
            stage.step(Float(1 / fps))
            let c = Preview.context(n, n, paper), foot = CGPoint(x: s / 2 - CGFloat(center.x) * unit, y: s / 2 - CGFloat(center.y) * unit)
            let rig = PanelArt.rig(stage.shown, stage.pose, yaw: stage.yaw, center: center, span: 1.86, px: Float(n), ink: 0.015, border: 0.034, time: stage.time)
            guard let cat = r.image(rig, coat: stage.shown, size: n) else { continue }
            let body = { c.draw(cat, in: CGRect(x: 0, y: 0, width: n, height: n)) }, front = PanelStage.ballInFront(yaw: stage.yaw)
            if front { body() }
            if let b = stage.ball { PanelYarn.ball(c, center: CGPoint(x: foot.x + CGFloat(b.at.x) * unit, y: foot.y + CGFloat(b.at.y) * unit), radius: CGFloat(PanelStage.ballRadius) * unit, angle: CGFloat(b.angle), theme: PanelTheme(stage.coat, dark: false)) }
            if !front { body() }
            if let e = stage.effect {
                c.saveGState(); c.translateBy(x: foot.x, y: foot.y)
                Effects.draw([e], in: c, head: CGPoint(x: CGFloat(rig.headScreen.x) * unit, y: CGFloat(rig.headScreen.y) * unit), scale: unit); c.restoreGState()
            }
            Preview.write(c.makeImage()!, String(format: "%@/%03d.png", dir, i))
        }
    }

    // MARK: 開頭的動畫：在一個假桌面上走、點按鈕、拖東西、晃到暈

    private static let size = CGSize(width: 760, height: 380), button = CGRect(x: 118, y: 112, width: 132, height: 44), card = CGSize(width: 104, height: 76)
    private static func hero(_ r: Renderer, _ dir: String) {
        let brain = Brain(), coat = template("calico"), hz = 60.0, every = Int(hz / 15)
        brain.scale = 104
        var f = InputFrame(), tick = 0, shot = 0, pressed = 0, cardAt = CGPoint(x: 400, y: 150)
        f.dt = Float(1 / hz); f.pointer = CGPoint(x: 690, y: 210)
        func play(_ seconds: Double, _ act: (Double) -> Void) {
            for i in 0..<Int(seconds * hz) {
                f.time = Double(tick) / hz; f.left = false; f.right = false; f.middle = false
                act(Double(i) / hz); let o = brain.update(f); tick += 1
                guard i % every == 0, let im = scene(r, coat, brain, f, o, pressed, cardAt) else { continue }
                Preview.write(im, String(format: "%@/%03d.png", dir, shot)); shot += 1
            }
        }
        func go(to: CGPoint, _ seconds: Double, hold: Bool = false) {
            let from = f.pointer, grab = CGPoint(x: cardAt.x - from.x, y: cardAt.y - from.y)
            play(seconds) { t in
                let k = min(1, t / (seconds * 0.92)), e = k * k * (3 - 2 * k)
                f.pointer = CGPoint(x: from.x + (to.x - from.x) * e, y: from.y + (to.y - from.y) * e); f.left = hold
                if hold { cardAt = CGPoint(x: f.pointer.x + grab.x, y: f.pointer.y + grab.y) }
            }
        }
        go(to: CGPoint(x: button.midX + 22, y: button.midY), 2.6)
        for _ in 0..<2 { play(0.5) { t in f.left = t > 0.1 && t < 0.26; pressed = f.left ? 1 : 0 } }
        go(to: CGPoint(x: 452, y: 188), 1.3); play(0.25) { _ in f.left = true }
        go(to: CGPoint(x: 640, y: 214), 1.7, hold: true); play(0.35) { _ in }
        let p = f.pointer
        play(1.4) { t in f.pointer = CGPoint(x: p.x - 90 + cos(t * 4.2 * 2 * .pi) * 90, y: p.y + sin(t * 9) * 3) }
        play(3.2) { _ in }
    }
    private static func scene(_ r: Renderer, _ coat: Coat, _ brain: Brain, _ f: InputFrame, _ o: CatFrame, _ pressed: Int, _ cardAt: CGPoint) -> CGImage? {
        let c = Preview.context(Int(size.width), Int(size.height), CGColor(srgbRed: 0.965, green: 0.80, blue: 0.86, alpha: 1))
        func box(_ b: CGRect, _ radius: CGFloat, _ g: CGColor) { c.addPath(CGPath(roundedRect: b, cornerWidth: radius, cornerHeight: radius, transform: nil)); c.setFillColor(g); c.fillPath() }
        func hex(_ h: String) -> CGColor { let v = Coat.rgb(h); return CGColor(srgbRed: CGFloat(v.x), green: CGFloat(v.y), blue: CGFloat(v.z), alpha: 1) }
        // 視窗：標題列、幾行字、一顆按鈕
        let win = CGRect(x: 44, y: 44, width: 672, height: 296)
        c.saveGState(); c.setShadow(offset: CGSize(width: 0, height: -6), blur: 18, color: CGColor(gray: 0, alpha: 0.18)); box(win, 14, hex("#FFFDFA")); c.restoreGState()
        for (i, h) in ["#F2766B", "#F3BE4F", "#62C454"].enumerated() { c.setFillColor(hex(h)); c.fillEllipse(in: CGRect(x: win.minX + 18 + CGFloat(i) * 20, y: win.maxY - 28, width: 12, height: 12)) }
        for (i, w) in [250.0, 210, 236].enumerated() { box(CGRect(x: 76, y: 268 - CGFloat(i) * 24, width: w, height: 10), 5, hex("#E7DED3")) }
        box(button.offsetBy(dx: 0, dy: pressed > 0 ? -2 : 0), 22, hex(pressed > 0 ? "#C95B8A" : "#E57FAA"))
        box(CGRect(x: button.midX - 30, y: button.midY - 4 - (pressed > 0 ? 2 : 0), width: 60, height: 8), 4, hex("#FFFFFF"))
        let k = CGRect(origin: cardAt, size: card); box(k, 10, hex("#BFD9E8")); box(CGRect(x: k.minX + 14, y: k.minY + 16, width: 52, height: 8), 4, hex("#FFFFFF")); box(CGRect(x: k.minX + 14, y: k.minY + 32, width: 76, height: 8), 4, hex("#FFFFFF"))

        let s = brain.scale, side = CGFloat(Rig.canvasSpan * s), n = Int(side * 2)
        let rig = Rig(pose: o.pose, yaw: o.yaw, coat: coat, pixels: V2(Float(n), Float(n)), unitsPerPixel: Rig.canvasSpan / Float(n), ink: 1.1 / s, border: 2.4 / s, time: Float(f.time))
        guard let cat = r.image(rig, coat: coat, size: n) else { return nil }
        c.interpolationQuality = .high
        c.draw(cat, in: CGRect(x: o.root.x - side / 2, y: o.root.y + CGFloat(Rig.canvasCenter.y * s) - side / 2, width: side, height: side))
        c.saveGState(); c.translateBy(x: f.pointer.x, y: f.pointer.y); Marker.draw(in: c, frame: o, style: .laser, yarn: hex(coat.yarn), scale: CGFloat(s)); c.restoreGState()
        c.saveGState(); c.translateBy(x: o.root.x, y: o.root.y)
        Effects.draw(o.effects, in: c, head: CGPoint(x: CGFloat(rig.headScreen.x * s), y: CGFloat(rig.headScreen.y * s)), scale: CGFloat(s)); c.restoreGState()
        return c.makeImage()
    }
}
