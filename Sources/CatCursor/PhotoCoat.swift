import AppKit
import CryptoKit
import simd

/// 一隻貓的照片資料夾 → cats/<id>.json。全部在本機用 Vision 判讀，不連網。
/// 流程：讀照片 → 擬合骨架 → 找毛色 → 各照片互相對齊 → 合併成花紋貼圖 → 補看不到的地方 → 描邊 → 寫檔與檢查圖
enum PhotoCoat {
    struct Stop: Error { let text: String; init(_ t: String) { text = t } }
    static let formats: Set<String> = ["jpg", "jpeg", "png", "heic", "heif", "webp", "tif", "tiff", "bmp", "gif", "avif"]

    /// --force 覆蓋已有的檔案；--check 不重新產生，只用現有的 JSON 重做檢查圖（手動微調後用）
    static func run(id: String, name: String, photos: String, outDir: String) -> Int32 {
        let args = CommandLine.arguments
        do { try make(id: id, name: name, photos: photos, outDir: outDir, force: args.contains("--force"), checkOnly: args.contains("--check")); return 0 }
        catch let e as Stop { print("\n停止：\(e.text)"); return 1 }
        catch { print("\n停止：\(error.localizedDescription)"); return 1 }
    }

    private static func make(id: String, name: String, photos: String, outDir: String, force: Bool, checkOnly: Bool) throws {
        guard !id.isEmpty, !id.hasPrefix("-"), id.allSatisfy({ $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_") }) else { throw Stop("<id> 只能用英文、數字、- 與 _，例如 --new-cat mimi") }
        let fm = FileManager.default, json = URL(fileURLWithPath: outDir).appendingPathComponent("\(id).json"), check = URL(fileURLWithPath: outDir).appendingPathComponent("\(id)-check")
        let exists = fm.fileExists(atPath: json.path)
        if checkOnly && !exists { throw Stop("找不到 \(json.path)，還沒有產生過，請先不加 --check 執行") }
        if exists && !force && !checkOnly { throw Stop("\(json.path) 已經存在，沒有動它。要重新產生請加 --force（手動改過的內容會不見，請先備份）；只想重做檢查圖請加 --check") }

        // ---- 讀照片 ----
        let (files, ignored) = try list(photos); var out = PhotoReport(name: name)
        out.skipped = ignored
        print("\(name)：找到 \(files.count) 張照片，判讀中（每張約 0.3 秒）")
        var views: [PhotoView] = [], seen: [SHA256Digest: String] = [:]
        for f in files { autoreleasepool {
            guard let d = try? Data(contentsOf: f.url) else { out.skipped.append((f.title, "讀不到檔案")); return }
            let h = SHA256.hash(data: d); if let s = seen[h] { out.skipped.append((f.title, "和 \(s) 是同一張")); return }; seen[h] = f.title
            do { let v = PhotoView(try Photo(f.url)); v.title = f.title
                if !v.fit.headOK && !v.fit.hasBody { out.skipped.append((f.title, "看不出姿勢")) } else { views.append(v) } }
            catch Photo.LoadError.unreadable { out.skipped.append((f.title, "檔案打不開或格式不支援")) }
            catch Photo.LoadError.otherCat { out.skipped.append((f.title, "有兩隻以上的貓，主角判斷不出來")) }
            catch { out.skipped.append((f.title, "找不到貓，或太模糊、被擋住")) }
        } }
        guard !views.isEmpty else {
            for s in out.skipped { print("  略過 \(s.0)：\(s.1)") }
            throw Stop("沒有一張照片看得出貓。\(PhotoReport.howTo)")
        }

        // ---- 毛色與姿勢 ----
        let pal = FurPalette(views.flatMap { $0.furSamples() })
        for v in views {
            let clear = 0.35 + 0.65 * smooth(0.10, 0.22, v.photo.sharp)
            v.classify(pal); v.quality = max(0.05, 1 - v.fit.jointError * 5) * v.fit.cover * clear; v.headQuality = v.fit.headError < 1 ? exp(-v.fit.headError * 9) * clear : 0
        }
        CatAlign.run(views, pal)
        if let z = FacePlate(views, pal).noseHeight() { CatAtlas.noseAt = max(-0.98, min(-0.52, CatAtlas.realFront(0, z).y)) }
        CatFuse.judge(views, pal)
        let face = FacePlate(views, pal), marks = face.marks(pal)

        // ---- 合併、補洞 ----
        var maps = (0..<9).map { CatFuse.merge(views, pal, part: $0) }
        face.clean(&maps[1], pal, marks)
        CatFuse.spots(views, &maps[0], pal.base)
        let raw = maps
        for p in 0..<9 {
            let mirror: PartMap? = p <= 1 ? raw[p] : p == 6 ? nil : p >= 7 ? raw[15 - p] : raw[(p - 2) ^ 1 + 2], trunk = maps[0], skull = maps[1]
            CatFuse.fill(&maps[p], mirror: mirror) { x, y in
                let (u, v) = CatAtlas.coord(p, x, y), side: Float = p % 2 == 0 ? 1 : -1
                if p == 1 && v > 50 && abs(u) > 90 { return CatFuse.around(raw[1], 0, 72, 20, 10) }                // 頭頂後面：接著頭頂的顏色
                if p >= 7 { return CatFuse.around(skull, (p == 7 ? 1 : -1) * 75, 55, 25, 12) }                       // 耳背：看耳根後面的頭
                if p >= 2 && p <= 5 && u < 0.2 {                                                                     // 腿根：看相連的軀幹
                    let a = v * .pi / 180; return CatFuse.around(trunk, (p < 4 ? 0.92 : 0.10) + 0.14 * sin(a), side * (105 + 30 * (1 - cos(a))), 0.04, 12)
                }
                return nil
            }
        }
        CatFuse.chest(&maps[0], [maps[2], maps[3]])
        for p in 0..<9 { CatFuse.settle(&maps[p], sigma: p == 1 ? 1.6 : 1.4, minArea: 45) }

        // ---- 顏色 ----
        let tones = pal.furs.indices.map { k in views.flatMap { $0.tones(k) } }, paint = pal.furs.indices.map { pal.paint($0, tones[$0]) }
        var colors: [String: String] = [:]
        for i in pal.furs.indices { colors[pal.name(i)] = Lab.hex(paint[i]) }
        let first = pal.furs.indices.first { $0 != pal.base } ?? pal.base; colors["main"] = Lab.hex(paint[first])
        func darker(_ i: Int, _ k: Float) -> String { let l = Lab.from(Lab.linear(paint[i])); let s = min(1, k + 0.28); return Lab.hex(Lab.srgb(Lab.rgb(V3(l.x * k, l.y * s, l.z * s)))) }

        // ---- 描邊 ----
        var shapes: [Coat.Shape] = []
        func round4(_ p: V2) -> [Float] { [(p.x * 10000).rounded() / 10000, (p.y * 10000).rounded() / 10000] }
        func onPart(_ p: Int, _ q: V2) -> [Float] {
            // 沒有接起來的邊要畫超過一點，不然毛邊會在盡頭露出底色
            var q = q; let W = Float(maps[p].w), H = Float(maps[p].h)
            if p != 1 { if q.x < 0.6 { q.x = -0.06 * W }; if q.x > W - 1.6 { q.x = 1.06 * W } }
            if p == 1 || p >= 6 { if q.y < 0.6 { q.y = -0.06 * H }; if q.y > H - 1.6 { q.y = 1.06 * H } }
            let r = Coat.range(p), a = lerp(r.0, r.1, (q.x + 0.5) / W), b = lerp(r.2, r.3, (q.y + 0.5) / H)
            return [p == 1 ? (a * 10).rounded() / 10 : (a * 1000).rounded() / 1000, p >= 7 ? (b * 1000).rounded() / 1000 : (b * 10).rounded() / 10]
        }
        for p in 0..<9 { for q in CatTrace.patches(maps[p], base: pal.base, tolerance: p == 1 ? 0.7 : 0.45) {
            let from = q.sources.map { views[$0].title }.joined(separator: "、")
            shapes.append(Coat.Shape(part: Coat.parts[p], color: pal.name(q.fur), pts: q.pts.map { onPart(p, $0) }, fur: 0.5,
                                     note: "\(pal.furs[q.fur].name)毛" + (q.guess > 0.5 || from.isEmpty ? "（推測，照片看不到）" : q.guess > 0.2 ? "，部分是推測。照片：\(from)" : "。照片：\(from)")))
        } }
        // 虎斑（黑毛裡看不出深色條紋，不找）
        for k in pal.furs.indices where k != pal.base || pal.furs.count == 1 {
            guard pal.furs[k].name != "黑", pal.furs[k].name != "白" else { continue }
            let con = views.map { CatStripe.contrast($0, k) }, clip: Bool? = pal.name(k) == "main" ? true : nil, key = pal.name(k) == "main" || pal.name(k) == "base" ? "dark" : "dark\(k)"
            let bands = CatStripe.best(views, con, maps, k), rings = [6, 2, 3, 4, 5].filter { p in maps[p].label.filter { $0 == k }.count > maps[p].label.count * 2 / 3 }.map { ($0, CatStripe.rings(views, con, $0)) }
            let depth = bands.map(\.band.depth) + rings.flatMap { $0.1.rings.map(\.2) }; guard !depth.isEmpty else { continue }
            colors[key] = darker(k, max(0.32, min(0.76, exp(-0.95 * percentile(depth, 0.85)))))
            func alpha(_ d: Float) -> Float { max(0.4, min(0.9, (d * 30).rounded() / 10)) }
            for (p, b) in bands {
                shapes.append(Coat.Shape(part: Coat.parts[p], color: key, pts: b.pts.map { onPart(p, $0) }, fur: 0.3, clip: clip, alpha: alpha(b.depth), note: "虎斑。照片：\(views[b.source].title)"))
            }
            for (p, g) in rings { for q in g.rings {
                shapes.append(Coat.Shape(part: Coat.parts[p], color: key, pts: [[q.0, -200], [q.1, -200], [q.1, 200], [q.0, 200]], fur: 0.3, clip: clip, alpha: alpha(q.2), note: "\(p == 6 ? "尾巴" : "腿的")環紋。照片：\(views[g.source].title)"))
            } }
        }
        for m in marks {
            var c = pal.name(m.fur)
            if pal.furs[m.fur].name != "黑", m.tone < 0.96 { c = "smudge"; colors[c] = darker(m.fur, max(0.75, m.tone)) }
            shapes.append(Coat.Shape(part: "head", color: c, pts: m.pts.map(round4), space: "front", fur: 0.2, note: "鼻子嘴巴旁的小斑（\(face.used.count) 張正臉合起來看）"))
        }
        var coat = Coat(id: id, name: name, order: nil, colors: colors, eye: FacePlate.eyeColor(views).map(Lab.hex) ?? "#B58B45", nose: face.noseColor().map(Lab.hex) ?? "#EFA5A2",
                        earInner: PhotoReport.earColor(views).map(Lab.hex) ?? "#EBB1A8", yarn: ["黑", "灰", "白"].contains(pal.furs[first].name) ? "#F08DB3" : "#8CC8EE", shapes: shapes)

        // ---- 寫檔 ----
        if checkOnly { coat = try JSONDecoder().decode(Coat.self, from: Data(contentsOf: json)) } else {
            try fm.createDirectory(atPath: outDir, withIntermediateDirectories: true)
            try write(coat, to: json)
        }
        try out.finish(views, pal, paint, raw, maps, coat, face, marks: marks.count, folder: check)
        print("\n\(checkOnly ? "用現有的設定檔重做檢查圖" : "設定檔")：\(json.path)\n檢查圖：\(check.path)/00-overview.png")
    }

    /// 找出照片。可以用逗號分隔多個資料夾，也可以直接給檔案
    private static func list(_ text: String) throws -> (files: [(url: URL, title: String)], ignored: [(String, String)]) {
        let fm = FileManager.default; var all: [URL] = [], ignored: [(String, String)] = []
        for part in text.split(separator: ",").map({ $0.trimmingCharacters(in: .whitespaces) }) where !part.isEmpty {
            let path = (part as NSString).expandingTildeInPath; var dir: ObjCBool = false
            guard fm.fileExists(atPath: path, isDirectory: &dir) else { throw Stop("找不到資料夾 \(path)") }
            let items = dir.boolValue ? ((try? fm.contentsOfDirectory(atPath: path)) ?? []).filter { !$0.hasPrefix(".") }.sorted().map { URL(fileURLWithPath: path).appendingPathComponent($0) } : [URL(fileURLWithPath: path)]
            for u in items {
                let e = u.pathExtension.lowercased()
                if formats.contains(e) { all.append(u) } else if ["mp4", "mov", "m4v"].contains(e) { ignored.append((u.lastPathComponent, "影片不支援，請截圖成照片")) }
            }
        }
        guard !all.isEmpty else { throw Stop("資料夾裡沒有照片（支援 jpg、png、heic、webp、tiff）：\(text)") }
        let same = Dictionary(grouping: all, by: \.lastPathComponent)
        return (all.map { u in (u, same[u.lastPathComponent]!.count > 1 ? "\(u.deletingLastPathComponent().lastPathComponent)/\(u.lastPathComponent)" : u.lastPathComponent) }, ignored)
    }

    /// 每塊花紋一行，方便手動微調
    private static func write(_ c: Coat, to url: URL) throws {
        let e = JSONEncoder(); e.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        func text<T: Encodable>(_ v: T) throws -> String { String(decoding: try e.encode(v), as: UTF8.self) }
        // JSONEncoder 會把 0.1 寫成 0.10000000149，重新整理成短的小數
        func short(_ s: String) -> String { s.replacing(#/-?\d+\.\d{5,}(e-?\d+)?/#) { m in let d = (Double(m.output.0) ?? 0); let r = (d * 10000).rounded() / 10000; return r == r.rounded() ? String(Int(r)) : String(r) } }
        var s = "{\n  \"id\": \(try text(c.id)), \"name\": \(try text(c.name)),\n  \"colors\": \(try text(c.colors)),\n  \"eye\": \(try text(c.eye)), \"nose\": \(try text(c.nose)), \"earInner\": \(try text(c.earInner)), \"yarn\": \(try text(c.yarn)),\n  \"shapes\": [\n"
        s += try c.shapes.map { "    " + short(try text($0)) }.joined(separator: ",\n") + "\n  ]\n}\n"
        _ = try JSONDecoder().decode(Coat.self, from: Data(s.utf8)) // 寫之前先確定讀得回來
        try Data(s.utf8).write(to: url, options: .atomic)
    }
}
