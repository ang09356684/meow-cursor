import AppKit
import simd
// 產生 Windows 版比對用的標準答案，由 scripts/golden.sh 編譯執行：<輸出資料夾>。格式說明在 windows/golden/README.md
L10n.choice = .zh
let out = CommandLine.arguments[1], r = try! Renderer(); try! FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
func folder(_ s: String) { try! FileManager.default.createDirectory(atPath: "\(out)/\(s)", withIntermediateDirectories: true) }
/// 固定小數位數，去掉尾端的 0，檔案小而且每次產生都一樣
func n(_ x: Double, _ digits: Int = 5) -> String {
    var s = String(format: "%.\(digits)f", x)
    while s.last == "0" { s.removeLast() }
    if s.last == "." { s.removeLast() }
    return s == "-0" ? "0" : s
}
func n(_ x: Float) -> String { n(Double(x)) }
func list(_ a: [String]) -> String { "[" + a.joined(separator: ",") + "]" }
func numbers(_ p: Pose) -> String { list((0..<43).map { n(p.v[$0]) }) }
func text(_ s: String) -> String { "\"\(s)\"" }
func save(_ s: String, _ name: String) { try! s.write(toFile: "\(out)/\(name)", atomically: true, encoding: .utf8) }
func body(_ p: Physique) -> String { "{" + Physique.fields.map { "\(text($0.id)):\(n(p[keyPath: $0.path]))" }.joined(separator: ",") + "}" }

// ---- 動作：假滑鼠跑一遍，每一格的輸入和輸出 ----
let shapes: [(String, Physique)] = ["std", "max", "min"].map { k in
    var p = Physique(); if k != "std" { for f in Physique.fields { p[keyPath: f.path] = k == "max" ? f.range.upperBound : f.range.lowerBound } }
    return (k, p)
}
var rigs: [String] = [], first: [Mode: (from: Int, to: Int)] = [:], std: [CatFrame] = []
for (name, shape) in shapes {
    let brain = Brain(); brain.physique = shape
    var coat = CatLibrary.firstPick; coat.physique = shape
    var f = InputFrame(), tick = 0, steps: [String] = [], rows: [String] = []
    f.dt = Float(1 / 60.0); f.pointer = CGPoint(x: 180, y: 190)
    for step in Sim.script {
        let p0 = f.pointer, count = Int(step.length * 60)
        steps.append("{\"name\":\(text(step.name)),\"first\":\(tick),\"count\":\(count)}")
        for i in 0..<count {
            f.time = Double(tick) / 60; f.left = false; f.right = false; f.middle = false; f.scroll = 0; f.volumeChanged = false; f.busy = false
            step.act(Double(i) / 60, p0, &f)
            // 先四捨五入再餵進去，檔案裡寫的就是真正用到的輸入
            f.pointer = CGPoint(x: Double(n(f.pointer.x, 9))!, y: Double(n(f.pointer.y, 9))!)
            let o = brain.update(f), flag = { (b: Bool) in b ? "1" : "0" }
            let input = list([n(f.pointer.x, 9), n(f.pointer.y, 9), flag(f.left), flag(f.right), flag(f.middle), n(f.scroll), flag(f.volumeChanged), flag(f.busy)])
            let effects = list(o.effects.map { list([text("\($0.kind)"), n($0.t)]) })
            rows.append(list([input, text(o.mode.rawValue), n(o.yaw), n(o.root.x), n(o.root.y), flag(o.yarn), n(o.yarnAngle), n(o.clickAge), flag(o.active), effects, numbers(o.pose)]))
            if name == "std" {
                std.append(o)
                if let a = first[o.mode] { if a.to == tick - 1 { first[o.mode]!.to = tick } } else { first[o.mode] = (tick, tick) }
            }
            if tick % 45 == 0 {
                let rig = Rig(pose: o.pose, yaw: o.yaw, coat: coat, pixels: V2(320, 320), unitsPerPixel: Rig.canvasSpan / 320, ink: 0.0164, border: 0.0328, time: Float(f.time))
                rigs.append("{\"body\":\(text(name)),\"frame\":\(tick),\"yaw\":\(n(o.yaw)),\"time\":\(n(f.time)),\"pose\":\(numbers(o.pose)),\"head\":\(list([n(rig.headScreen.x), n(rig.headScreen.y)])),\"uniforms\":\(list(rig.uniforms.map { list([n($0.x), n($0.y), n($0.z), n($0.w)]) }))}")
            }
            tick += 1
        }
    }
    save("{\"scale\":\(n(brain.scale)),\"hz\":60,\"body\":\(body(shape)),\n\"steps\":\(list(steps)),\n\"frames\":[\n" + rows.joined(separator: ",\n") + "\n]}\n", "brain-\(name).json")
    print("brain-\(name)", tick, "格")
}
save("[\n" + rigs.joined(separator: ",\n") + "\n]\n", "rig.json"); print("rig", rigs.count, "組")

// ---- 毛色資料：13 種基本毛色寫在 Swift 裡，轉成 JSON 給 Windows 直接讀 ----
folder("templates"); let json = JSONEncoder(); json.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
for c in CoatTemplates.all { try! json.encode(c).write(to: URL(fileURLWithPath: "\(out)/templates/\(c.id).json")) }

// ---- 參考圖 ----
let own = ["黑糖", "粉圓"].enumerated().map { i, k in var c = try! CatFile.read(URL(fileURLWithPath: "my-cats/\(k).meowcat")); c.id = ["heitang", "fenyuan"][i]; return c }
let size = 320, clear = CGColor(gray: 0, alpha: 0)
func shot(_ c: Coat, _ p: Pose, _ yaw: Float) -> CGImage {
    r.image(Rig(pose: p, yaw: yaw, coat: c, pixels: V2(Float(size), Float(size)), unitsPerPixel: Rig.canvasSpan / Float(size), ink: 0.0164, border: 0.0328, time: 0), coat: c, size: size)!
}
func strip(_ all: [CGImage], _ cols: Int, _ side: Int, _ name: String) {
    let rows = (all.count + cols - 1) / cols, c = Preview.context(side * cols, side * rows, clear)
    for (i, im) in all.enumerated() { c.draw(im, in: CGRect(x: i % cols * side, y: (rows - 1 - i / cols) * side, width: side, height: side)) }
    Preview.write(c.makeImage()!, "\(out)/\(name)")
}
folder("coats"); let stand = Anim.stand(AnimContext())
// 異色瞳加上畫筆畫的花紋：（顏色、角度、粗細、Rig 的哪一點，從離它多遠畫到多遠）。屁股、胸口、腳掌這些圓頭都畫到
var sample = CoatTemplates.all.first { $0.id == "white" }!; sample.id = "sample"; sample.name = "樣本"; sample.eyeR = "#E2B53C"
let strokes: [(String, Float, Float, Int, V2, V2)] = [("dark", 0, 0.05, 7, V2(-0.16, 0.04), V2(0.04, 0.05)), ("orange", 90, 0.035, 6, V2(0.06, -0.03), V2(0.07, -0.05)), ("dark", -90, 0.03, 8, V2(-0.03, -0.10), V2(0.03, -0.10)),
                                                      ("orange", -45, 0.025, 16, V2(0, 0), V2(0.02, 0)), ("orange", -45, 0.04, 9, V2(0.04, 0.13), V2(0.08, 0.10))]
for (color, yaw, size, bone, a, b) in strokes {
    let g = Rig(pose: stand, yaw: yaw * .pi / 180, coat: sample, pixels: V2(320, 320), unitsPerPixel: Rig.canvasSpan / 320, ink: 0.0164, border: 0.0328, time: 0), at = g.screen(bone) - Rig.canvasCenter
    var s = CoatPaint.Stroke(color: color); s.drag(CoatSkin(g), from: at + a, to: at + b, radius: size)
    guard !s.isEmpty else { fatalError("樣本的筆畫沒有碰到貓：\(color) \(yaw)") }
    sample = sample.applying(CoatEdit(painted: CoatPaint.add(s, to: [])))
}
print("樣本", sample.shapes.map { "\($0.part) \($0.color)" })
try! json.encode(sample).write(to: URL(fileURLWithPath: "\(out)/templates/sample.json"))
for c in CoatTemplates.all + own + [sample] { strip([-45, 45, 135, -135].map { shot(c, stand, Float($0) * .pi / 180) }, 4, size, "coats/\(c.id).png") }
save("{\"size\":\(size),\"ink\":0.0164,\"border\":0.0328,\"time\":0,\"yawDegrees\":[-45,45,135,-135],\"pose\":\(numbers(stand))}\n", "coats/pose.json")
folder("textures")
for id in ["calico", "heitang", "fenyuan", "sample"] { let c = (CoatTemplates.all + own + [sample]).first { $0.id == id }!; strip(Coat.parts.indices.map { c.paint($0).makeImage()! }, 3, 512, "textures/\(id).png") }
let modes = Mode.allCases.filter { first[$0] != nil }, picks = modes.map { (first[$0]!.from + first[$0]!.to) / 2 }
strip(picks.map { shot(CatLibrary.firstPick, std[$0].pose, std[$0].yaw) }, 5, size, "modes.png")
save("{\"columns\":5,\"coat\":\(text(CatLibrary.firstPick.id)),\"modes\":\(list(zip(modes, picks).map { "{\"mode\":\(text($0.rawValue)),\"frame\":\($1)}" }))}\n", "modes.json")
print("毛色圖", CoatTemplates.all.count + own.count, "動作圖", modes.count, "／", Mode.allCases.count, "花紋部位", Coat.parts)

// ---- 項圈和鈴鐺：每一格的毛色都是三花，只差項圈。沒有鈴鐺、滾成球一半這些過程都有 ----
var held = AnimContext(); held.side = -1
let ball = Anim.roll(held); var half = stand; half.v += (ball.v - stand.v) * 0.31
let worn: [(String, Pose, Float, String?, String?, Physique)] = [   // 名稱、姿勢、角度、有沒有鈴鐺（空字串是金色）、項圈顏色、體型
    ("只有項圈", stand, -45, nil, "#E2574C", shapes[0].1), ("加鈴鐺", stand, -45, "", "#E2574C", shapes[0].1), ("銀色鈴鐺，正面", stand, -80, "#CDD2DA", "#5B8DD6", shapes[0].1),
    ("坐", Anim.sit(held), -45, "", "#E2574C", shapes[0].1), ("趴，鈴鐺往旁邊滑", Anim.lie(held), -45, "", "#E2574C", shapes[0].1), ("睡著，沒有鈴鐺", Anim.sleep(held), -45, "", "#E2574C", shapes[0].1),
    ("滾成球一半，項圈變小", half, -45, "", "#E2574C", shapes[0].1), ("滾成球，沒有項圈", ball, -45, "", "#E2574C", shapes[0].1),
    ("全部最大", stand, -45, "", "#E2574C", shapes[1].1), ("全部最小", stand, -45, "", "#E2574C", shapes[2].1)]
var lines: [String] = [], cells: [CGImage] = []
for (name, pose, yaw, bell, color, shape) in worn {
    var c = CatLibrary.firstPick; c.physique = shape; c.collar = color; c.bell = bell == nil ? nil : true; c.bellColor = bell == "" ? nil : bell
    let y = yaw * .pi / 180, g = Rig(pose: pose, yaw: y, coat: c, pixels: V2(Float(size), Float(size)), unitsPerPixel: Rig.canvasSpan / Float(size), ink: 0.0164, border: 0.0328, time: 0)
    cells.append(shot(c, pose, y))
    lines.append("{\"name\":\(text(name)),\"yawDegrees\":\(n(yaw)),\"collar\":\(text(color!)),\"bell\":\(c.bell == true),\"bellColor\":\(c.bellColor.map(text) ?? "null"),\"body\":\(body(shape)),\"pose\":\(numbers(pose)),\"uniforms\":\(list(g.uniforms.map { list([n($0.x), n($0.y), n($0.z), n($0.w)]) }))}")
}
strip(cells, 5, size, "collar.png"); save("[\n" + lines.joined(separator: ",\n") + "\n]\n", "collar.json"); print("項圈", cells.count, "張")
