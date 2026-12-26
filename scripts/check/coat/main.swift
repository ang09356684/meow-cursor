// 新增貓與改毛色的檢查，由 scripts/check.sh 編譯執行：--cats <內建貓資料夾> <空的暫存資料夾>
// 重點是「一定還原得回來」：改色、關部位之後還原，畫面要逐點相同。
import Foundation
L10n.choice = .zh   // 下面比對的是中文名稱，不管系統是什麼語言
func ok(_ b: Bool, _ s: String) { print(b ? "OK" : "NG", s) }
let dir = URL(fileURLWithPath: CommandLine.arguments[3]), base = Coat.loadAll(), lib = CatLibrary(builtIn: base, folder: dir), s = Settings(store: nil), r = try! Renderer()
func shot(_ c: Coat) -> Data { let g = Rig(pose: Anim.stand(AnimContext()), yaw: -0.9, coat: c, pixels: V2(200, 200), unitsPerPixel: 2.5 / 200, ink: 0.013, border: 0.026, time: 0); return r.image(g, coat: c, size: 200)!.dataProvider!.data! as Data }
ok(s.marker == .laser && MarkerStyle.allCases.first == .laser, "點擊標記預設是雷射點")
ok(Set(CoatTemplates.all.map(\.id)).count == CoatTemplates.all.count, "\(CoatTemplates.all.count) 種基本毛色、id 不重複")
let t = CoatTemplates.all.first { $0.id == "calico" }!, c = try! lib.add(t, name: "  花花\n ")
ok(c.name == "花花" && lib.isMine(c.id) && !lib.isMine("heitang"), "新增三花並清理名字：\(c.name)")
ok(shot(c) == shot(t), "新增的貓跟範本畫面相同")
try! lib.rename(c.id, to: "小花"); let again = CatLibrary(builtIn: base, folder: dir)
ok(again[c.id]?.name == "小花" && again.cats.count == base.count + 1 && shot(again[c.id]!) == shot(t), "重新載入後還在、改名有存、畫面相同")
for k in base + [again[c.id]!] {
    let before = shot(s.dressed(k)); s.coatEdits[k.id] = CoatEdit(colors: ["base": "#88CCFF", "eye": "#FF0000", "main": "不是顏色"], hidden: k.groups)
    let mid = shot(s.dressed(k)); s.forget(k.id); ok(before != mid && shot(s.dressed(k)) == before && s.dressed(k).colors == k.colors, "\(k.name)：改色後畫面有變，還原後逐點相同")
}
ok(c.groups.count >= 7, "三花可以個別開關的部位：\(c.groups.joined(separator: "、"))"); print("可調顏色：", c.swatches.map(\.title).joined(separator: "、"), "／黑糖：", base[0].swatches.map(\.title).joined(separator: "、"))
let mem = CatLibrary(builtIn: base, folder: nil), m = try! mem.add(t, name: ""); ok(m.name == t.name, "沒取名字就用毛色名"); try! mem.remove(m.id); try! mem.remove("heitang"); ok(mem.cats.count == base.count, "可刪自己新增的，內建的刪不掉")
try! "{壞掉".write(to: dir.appendingPathComponent("bad.json"), atomically: true, encoding: .utf8); ok(CatLibrary(builtIn: base, folder: dir).cats.count == base.count + 1, "壞檔不影響其他貓")

// 面板上的每個開關，至少要有一個方向看得出差別，不能按了沒反應
func turn(_ c: Coat) -> [[UInt8]] { [-90, -50, 0, 50, 90, 125, 180, -125].map { d in
    let g = Rig(pose: Anim.stand(AnimContext()), yaw: Float(d) * .pi / 180, coat: c, pixels: V2(120, 120), unitsPerPixel: 2.5 / 120, ink: 0.013, border: 0.026, time: 0)
    return [UInt8](r.image(g, coat: c, size: 120)!.dataProvider!.data! as Data) } }
for t in CoatTemplates.all {
    let now = turn(t); var dead: [String] = []
    for g in t.groups {
        var k = t; let h = t.hidden ?? []; k.hidden = h.contains(g) ? h.filter { $0 != g } : h + [g]
        let most = zip(now, turn(k)).map { a, b in stride(from: 0, to: a.count, by: 4).filter { i in (0..<3).contains { abs(Int(a[i + $0]) - Int(b[i + $0])) > 24 } }.count }.max()!
        if most < 12 { dead.append("\(g)(\(most))") }
    }
    ok(dead.isEmpty, "\(t.name)：\(t.groups.count) 個開關都看得出差別" + (dead.isEmpty ? "" : "，除了 " + dead.joined(separator: "、")))
}
ok(r.cachedCoats <= 4, "畫過 \(CoatTemplates.all.count + base.count + 1) 隻貓之後，貼圖只留 \(r.cachedCoats) 隻")
