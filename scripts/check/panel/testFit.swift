import AppKit
import simd

private let px = 160
/// 實際畫出來，量貓在預覽區裡佔了哪些範圍（pt）。先收集最極端的一次
private struct Edges {
    var top: Float = 999, bottom: Float = 0, left: Float = 999, right: Float = 0, at = ["", "", "", ""]
    mutating func add(_ c: Coat, _ pose: Pose, _ yaw: Float, _ f: Framing, _ t: Float, _ name: @autoclosure () -> String) {
        var g = PanelArt.rig(c, pose, yaw: yaw, center: f.center, span: f.span, px: Float(px), ink: 0.011, border: 0.026, time: t); g.uniforms[4].w = 0
        guard let im = renderer.image(g, coat: c, size: px), let b = PanelArt.bounds(im, margin: 0) else { ok(false, "\(name()) 畫不出來"); return }
        let k = Framing.side / Float(px), v = [Float(b.minY), Float(b.maxY), Float(b.minX), Float(b.maxX)].map { $0 * k }
        if v[0] < top { top = v[0]; at[0] = name() }; if v[1] > bottom { bottom = v[1]; at[1] = name() }
        if v[2] < left { left = v[2]; at[2] = name() }; if v[3] > right { right = v[3]; at[3] = name() }
    }
    /// 一個像素是 2.45 pt，容許差一個像素
    func judge(_ name: String) {
        let good = top >= Framing.top - 2.5 && bottom <= Framing.bottom + 2.5 && left >= 1 && right <= Framing.side - 1
        ok(good, String(format: "%@，大貓都在預覽區裡：上 %.0f 下 %.0f 左 %.0f 右 %.0f", name, top, bottom, left, right) + (good ? "" : " \(at)"))
    }
}

/// 算好的取景放不放得下：每種體型 × 每個動作 × 四個方向
@MainActor func framing() {
    func sweep(_ name: String, _ shapes: [(String, Physique)], _ acts: [PanelAction], times: Int, turns: Int) {
        var e = Edges()
        for (n, p) in shapes { var c = cats[0]; c.physique = p
            for a in acts { let f = Framing.fit(PanelStage.reach(c, a))
                for i in 0..<times { for y in 0..<turns { let t = a.length * (Float(i) + 0.5) / Float(times); e.add(c, PanelMotion.pose(a.mode, t: t, time: t), Float(y) * tau / Float(turns), f, t, "\(n) \(a.title) \(i)-\(y)") } }
            }
        }
        e.judge(name)
    }
    let single = Physique.fields.flatMap { f in [f.range.lowerBound, f.range.upperBound].map { v in var p = Physique(); p[keyPath: f.path] = v; return ("\(f.title)\(Int(v * 100))", p) } }
    let whole = [("標準", Physique()), ("全部最小", smallest), ("全部最大", largest)] + PanelPreset.all.map { ($0.title, $0.physique(on: Physique())) }
    sweep("\(single.count + whole.count) 種體型站著", single + whole, [PanelMotion.idle], times: 1, turns: 8)
    sweep("\(whole.count) 種體型做 \(actions.count) 個動作", whole, actions, times: 5, turns: 8)
    sweep("單一部位最小或最大，做 \(actions.count) 個動作", single, actions, times: 3, turns: 4)
}

/// 真的播放：站著 → 動作 → 回到站著，連鏡頭移動的過程一起量
@MainActor func playback() {
    for (name, p) in [("標準", Physique()), ("全部最大", largest), ("長尾巴", PanelPreset.all[3].physique(on: Physique()))] {
        var e = Edges(), c = cats[1]; c.physique = p
        for a in actions { for f in PanelFacing.allCases {
            let st = PanelStage(coat: c); st.turn(to: f); for _ in 0..<90 { st.step(1 / 60) }; st.play(a.mode); var i = 0, after = 0
            // 剛開始和剛結束變化最快，量密一點
            while after < 24, i < 900 { st.step(1 / 60); i += 1; if st.playing == nil { after += 1 }
                if after > 0 ? after % 4 == 1 : i < 24 ? i % 3 == 0 : i % 15 == 0 { e.add(st.shown, st.pose, st.yaw, st.frame, st.time, "\(a.title) \(f.rawValue) \(i)") } }
        } }
        e.judge("\(name)體型播放全部動作")
    }
    var e = Edges()
    for f in PanelFacing.allCases {
        let st = PanelStage(coat: cats[1]); st.turn(to: f); for _ in 0..<90 { st.step(1 / 60) }; st.coat.physique = largest
        for i in 0..<40 { st.step(1 / 60); e.add(st.shown, st.pose, st.yaw, st.frame, st.time, "\(f.rawValue) \(i)") }
    }
    e.judge("從標準一次變成全部最大")
    let st = PanelStage(coat: cats[1]); for _ in 0..<30 { st.step(1 / 60) }; let f = st.frame; var moved = false
    for _ in 0..<900 { st.step(1 / 60); if st.frame != f { moved = true } }; ok(!moved, "站著 15 秒，鏡頭不會晃")
}
