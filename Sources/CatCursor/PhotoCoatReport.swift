import AppKit
import simd

/// 終端機的說明與檢查圖
struct PhotoReport {
    let name: String
    var skipped: [(String, String)] = []

    static let howTo = "請準備 6 張以上、光線充足、整隻入鏡的照片：左側身、右側身、正面臉、背面或俯視各至少 1 張，畫面裡只有這一隻貓。"
    private static let legTip = "腿沒拍清楚：貓站著時，蹲低從側面拍，四條腿都要露出來"
    /// 各部位：名稱、部位、範圍、沒拍到時的建議
    private static let areas: [(name: String, part: Int, on: (Float, Float) -> Bool, tip: String?)] = [
        ("臉", 1, { abs($0) < 55 && $1 > -32 && $1 < 55 && !CatFuse.features($0, $1) }, "缺正面臉：蹲低到貓的高度，臉正對鏡頭、眼睛張開，臉至少佔畫面三分之一"),
        ("後腦", 1, { abs($0) > 120 && $1 > -20 && $1 < 60 }, "缺後腦與耳背：貓背對你坐著時，從後上方拍一張"),
        ("左側身", 0, { $0 > 0.1 && $0 < 0.95 && $1 > 25 && $1 < 125 }, "缺左側身：貓頭朝畫面左邊、站著或走路時，從側面拍全身"),
        ("右側身", 0, { $0 > 0.1 && $0 < 0.95 && $1 < -25 && $1 > -125 }, "缺右側身：貓頭朝畫面右邊、站著或走路時，從側面拍全身"),
        ("背", 0, { $0 > 0.1 && $0 < 0.95 && abs($1) < 28 }, "缺背部：貓站著或趴著時，從正上方拍一張"),
        ("肚子", 0, { $0 > 0.1 && $0 < 0.95 && abs($1) > 140 }, nil),
        ("脖子", 0, { u, _ in u > 1.0 && u < 1.3 }, nil),
        ("左前腿", 2, { u, _ in u > 0.1 }, PhotoReport.legTip), ("右前腿", 3, { u, _ in u > 0.1 }, PhotoReport.legTip), ("左後腿", 4, { u, _ in u > 0.1 }, PhotoReport.legTip), ("右後腿", 5, { u, _ in u > 0.1 }, PhotoReport.legTip),
        ("尾巴", 6, { _, _ in true }, "缺尾巴：拍一張尾巴完整伸出來的"), ("左耳背", 7, { _, _ in true }, nil), ("右耳背", 8, { _, _ in true }, nil)]

    static func earColor(_ views: [PhotoView]) -> V3? {
        var x: [V3] = []
        for v in views where v.headQuality > 0.3 && v.tone.hasWhite { for i in stride(from: 0, to: v.hits.count, by: 7) { let h = v.hits[i]; if h.part >= 7, h.inner, h.u > 0.12, h.u < 0.6, abs(h.v) < 0.6, h.face > 0.4 {
            let l = Lab.from(simd_min(Lab.linear(v.photo.img.px[i]) / v.tone.white, V3(1, 1, 1))); if l.x > 25, l.y > 5 { x.append(l) } } } }
        guard x.count > 60 else { return nil }
        let a = percentile(x.map(\.y), 0.6), b = percentile(x.map(\.z), 0.5), ch = simd_length(V2(a, b)), k = max(0.8, min(2, 23 / max(1, ch)))
        return Lab.srgb(Lab.rgb(V3(max(70, min(82, percentile(x.map(\.x), 0.75) + 12)), a * k, min(b * k, a * k * 0.75)))) // 耳朵裡一定是偏粉紅的膚色
    }
    static func side(_ v: PhotoView) -> String {
        let a = v.fit.view(head: !v.fit.hasBody), t = v.fit.hasBody ? "" : "只有頭，"
        if a.el > 55 { return t + "俯視" }; if a.el < -60 { return t + "肚子朝鏡頭" }
        let d = abs(a.az); return t + (d < 30 ? "正面" : d > 150 ? "背面" : (d < 65 ? "斜前方" : d > 115 ? "斜後方" : "側面") + (a.az > 0 ? "，看到左側" : "，看到右側"))
    }

    /// 印出結果並輸出檢查圖
    func finish(_ views: [PhotoView], _ pal: FurPalette, _ paint: [V3], _ raw: [PartMap], _ maps: [PartMap], _ coat: Coat, _ face: FacePlate, marks: Int, folder: URL) throws {
        let fm = FileManager.default; try fm.createDirectory(at: folder, withIntermediateDirectories: true)
        // 只清掉自己以前產生的檢查圖
        for f in (try? fm.contentsOfDirectory(atPath: folder.path)) ?? [] where f.wholeMatch(of: #/\d\d-.*\.png/#) != nil { try? fm.removeItem(at: folder.appendingPathComponent(f)) }
        let tex = CoatPixels(coat), renderer = try? Renderer()

        print("\n毛色：" + pal.furs.indices.map { "\(pal.furs[$0].name) \(Int((pal.furs[$0].share * 100).rounded()))%（\(pal.name($0))）" }.joined(separator: "、") + (marks > 0 ? "，鼻子嘴巴旁的小斑 \(marks) 塊" : ""))
        // ---- 各部位 ----
        let score = CoatCompare.areas(views, tex, pal, paint, PhotoReport.areas.map { ($0.part, $0.on) })
        var rows: [(String, String, Bool)] = [], tips: [String] = []
        for (k, a) in PhotoReport.areas.enumerated() {
            let m = raw[a.part]; var n = 0, s = 0
            for y in 0..<m.h { for x in 0..<m.w { let (u, v) = CatAtlas.coord(a.part, x, y); if a.on(u, v) { n += 1; if !m.guess[y * m.w + x] { s += 1 } } } }
            let see = n > 0 ? Float(s) / Float(n) : 0, bad = see < 0.35
            rows.append((a.name, "看到 \(Int(see * 100))%" + (score[k].map { "，和照片同色 \(Int($0 * 100))%" } ?? "") + (bad ? "，其餘是推測" : ""), bad))
            if bad, let t = a.tip, !tips.contains(t) { tips.append(t) }
        }
        print("各部位：")
        for r in rows { print("  \(r.2 ? "!" : " ") \(r.0)：\(r.1)") }
        // ---- 各照片 ----
        print("照片：")
        for (i, v) in views.enumerated() {
            let share = (0..<9).reduce(0) { $0 + raw[$1].source.filter { $0 == i }.count }
            let odd = v.trust[0] < 0.3 && v.fit.hasBody ? "，身體和其他照片對不起來，已降低比重" : v.photo.sharp < 0.13 ? "，偏模糊，已降低比重" : ""
            let note = "\(PhotoReport.side(v))\(share == 0 ? "，沒有用到（其他照片更清楚）" : "")\(odd)"
            print("    \(v.title)：\(note)")
            if let im = CoatCompare.image(v, tex, pal, paint, renderer, note: note) { Preview.write(im, folder.appendingPathComponent(String(format: "%02d-%@.png", min(99, i + 2), (v.title as NSString).deletingPathExtension.replacingOccurrences(of: "/", with: "_"))).path) }
        }
        for s in skipped { print("  略過 \(s.0)：\(s.1)") }
        if !tips.isEmpty { print("補拍這些角度會更準（沒拍到的地方目前是推測）："); for t in tips { print("  - \(t)") } }
        if views.count < 4 { print("  - 照片只有 \(views.count) 張能用。\(PhotoReport.howTo)") }
        guard let r = renderer else { return }
        overview(r, coat, rows, tips, folder.appendingPathComponent("00-overview.png").path)
        faceSheet(r, coat, face, folder.appendingPathComponent("01-face.png").path)
    }

    private func overview(_ r: Renderer, _ coat: Coat, _ rows: [(String, String, Bool)], _ tips: [String], _ path: String) {
        let cell = 400, W = cell * 4, line = 24, list = max(rows.count, tips.count + skipped.count + 4) * line + 60
        let c = Preview.context(W, cell * 2 + list, CGColor(gray: 0.93, alpha: 1)), names = ["右側", "右前", "正面", "左前", "左側", "左後", "背面", "右後"]
        for i in 0..<8 {
            guard let im = Preview.cat(r, coat, Anim.stand(AnimContext()), yaw: -Float(i) * .pi / 4, cell: cell, scale: 3) else { continue }
            let x = CGFloat(i % 4 * cell), y = CGFloat((1 - i / 4) * cell + list); c.draw(im, in: CGRect(x: x, y: y, width: CGFloat(cell), height: CGFloat(cell))); Preview.label(names[i], c, x + 14, y + 14)
        }
        Preview.label("\(name)（\(coat.id)）各部位", c, 14, CGFloat(list - 26), size: 17)
        for (i, q) in rows.enumerated() { Preview.label("\(q.2 ? "!" : "　") \(q.0)：\(q.1)", c, 14, CGFloat(list - 52 - i * line)) }
        var x: CGFloat = 430; for (i, k) in coat.colors.sorted(by: { $0.key < $1.key }).enumerated() {
            let y = CGFloat(list - 58 - i * line); c.setFillColor(coat.cg(k.key)); c.fill(CGRect(x: x, y: y, width: 34, height: 18)); Preview.label("\(k.key) \(k.value)", c, x + 44, y + 4)
        }
        x = 700; var y = list - 26
        Preview.label(tips.isEmpty ? "角度足夠" : "補拍這些角度會更準", c, x, CGFloat(y), size: 17); y -= 26
        for t in tips { Preview.label("・\(t)", c, x, CGFloat(y)); y -= line }
        if !skipped.isEmpty { y -= 10; Preview.label("沒有用的檔案", c, x, CGFloat(y), size: 17); y -= 26; for s in skipped { Preview.label("・\(s.0)：\(s.1)", c, x, CGFloat(y)); y -= line } }
        if let im = c.makeImage() { Preview.write(im, path) }
    }

    /// 照片疊出來的臉、花紋攤平的臉、大頭貓的臉
    private func faceSheet(_ r: Renderer, _ coat: Coat, _ face: FacePlate, _ path: String) {
        typealias P = FacePlate
        guard !face.used.isEmpty else { return }
        let n = 560, c = Preview.context(n * 4, n + 34, CGColor(gray: 0.93, alpha: 1)), tex = CoatPixels(coat)
        var flat = PhotoImage(w: P.w, h: P.h, px: [V3](repeating: V3(repeating: 0.93), count: P.w * P.h))
        for j in 0..<P.h { for i in 0..<P.w {
            let q = P.at(i, j), k = 0.196 * 0.196 - simd_length_squared(q); guard k > 0 else { continue }
            let a = atan2(q.x, sqrt(k)) * 180 / .pi, b = asin(q.y / 0.196) * 180 / .pi
            flat.px[(P.h - 1 - j) * P.w + i] = CatFuse.features(a, b) ? V3(repeating: 0.6) : tex.at(1, a, b)
        } }
        for (k, im) in [P.image(face.c, face.n), flat.cgImage()].enumerated() { if let im { c.interpolationQuality = .high; let h = CGFloat(n - 20) * CGFloat(P.h) / CGFloat(P.w); c.draw(im, in: CGRect(x: CGFloat(k * n) + 10, y: (CGFloat(n) - h) / 2, width: CGFloat(n - 20), height: h)) } }
        for (k, yaw) in [Float(-90), -125].enumerated() {
            guard let big = Preview.cat(r, coat, Anim.stand(AnimContext()), yaw: yaw * .pi / 180, cell: 2000, scale: 14) else { continue }
            let x = k == 0 ? 1000 - n / 2 : 430; if let im = big.cropping(to: CGRect(x: x, y: 640, width: n, height: n)) { c.draw(im, in: CGRect(x: (k + 2) * n, y: 0, width: n, height: n)) }
        }
        for (k, t) in ["照片疊出來的臉（\(face.used.count) 張）", "花紋（灰色是眼睛鼻子，不算花紋）", "大頭貓正面", "大頭貓左前方"].enumerated() { Preview.label(t, c, CGFloat(k * n) + 12, CGFloat(n) + 11) }
        if let im = c.makeImage() { Preview.write(im, path) }
    }
}
