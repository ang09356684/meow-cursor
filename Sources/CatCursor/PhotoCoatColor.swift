import Foundation
import simd

enum Lab {
    static func linear(_ c: V3) -> V3 {
        func f(_ v: Float) -> Float { v <= 0.04045 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4) }
        return V3(f(c.x), f(c.y), f(c.z))
    }
    static func srgb(_ c: V3) -> V3 {
        func f(_ v: Float) -> Float { let x = clamp01(v); return x <= 0.0031308 ? x * 12.92 : 1.055 * pow(x, 1 / 2.4) - 0.055 }
        return V3(f(c.x), f(c.y), f(c.z))
    }
    /// 線性 RGB → Lab（白點就是 RGB 1,1,1）
    static func from(_ c: V3) -> V3 {
        let x = simd_dot(c, V3(0.4339, 0.3762, 0.1899)), y = simd_dot(c, V3(0.2126, 0.7152, 0.0722)), z = simd_dot(c, V3(0.0178, 0.1095, 0.8727))
        func f(_ t: Float) -> Float { t > 0.008856 ? cbrt(t) : 7.787 * t + 16 / 116 }
        let a = f(x), b = f(y), d = f(z)
        return V3(116 * b - 16, 500 * (a - b), 200 * (b - d))
    }
    /// Lab → 線性 RGB
    static func rgb(_ l: V3) -> V3 {
        let b = (l.x + 16) / 116, a = b + l.y / 500, d = b - l.z / 200
        func f(_ t: Float) -> Float { t > 0.2069 ? t * t * t : (t - 16 / 116) / 7.787 }
        let v = V3(f(a), f(b), f(d))
        return M3(rows: [V3(0.4339, 0.3762, 0.1899), V3(0.2126, 0.7152, 0.0722), V3(0.0178, 0.1095, 0.8727)]).inverse * v
    }
    static func hex(_ srgb: V3) -> String {
        let v = simd_clamp(srgb, V3(repeating: 0), V3(repeating: 1)) * 255
        return String(format: "#%02X%02X%02X", Int(v.x.rounded()), Int(v.y.rounded()), Int(v.z.rounded()))
    }
}

func percentile(_ v: [Float], _ p: Float) -> Float {
    guard !v.isEmpty else { return 0 }
    let s = v.sorted(); return s[max(0, min(s.count - 1, Int(Float(s.count - 1) * p)))]
}

/// 一張照片的校色與取樣
struct PhotoTone {
    var white: V3                    // 這張照片裡「白色」看起來的顏色（線性）
    var hasWhite: Bool

    init(_ p: Photo, _ hits: [SkinHit]) {
        var fur: [V3] = [], all: [Float] = []
        let n = p.img.w * p.img.h
        for i in stride(from: 0, to: n, by: 7) {
            let c = Lab.linear(p.img.px[i]); all.append(c.y)
            if p.mask[i] > 0.9, hits[i].part >= 0, !hits[i].inner { fur.append(c) }
        }
        // 白毛：亮、而且三色接近（室內黃光下會偏暖，放寬一點）
        let scene = max(0.05, percentile(all, 0.97))
        let light = fur.filter { let hi = $0.max(), lo = $0.min(); return hi > 0.02 && lo / hi > 0.55 }
        let l = light.map { $0.y }, p60 = percentile(l, 0.70), p95 = percentile(l, 0.95)
        let pick = light.filter { $0.y >= p60 && $0.y <= p95 }
        let m = pick.isEmpty ? V3(repeating: scene) : pick.reduce(V3(0, 0, 0), +) / Float(pick.count)
        hasWhite = !pick.isEmpty && m.y > scene * 0.38 && Float(light.filter { $0.y > m.y * 0.6 }.count) > Float(fur.count) * 0.05
        white = hasWhite ? m : V3(repeating: scene * 0.9)
    }
}

/// 這隻貓有哪幾種毛色。在 Lab 的密度圖上找山峰：陰影只會讓同一座山變長，不會變成另一種顏色
struct FurPalette {
    struct Fur { var lab: V3; var share: Float; var name: String }
    var furs: [Fur] = []
    private var table: [Int8] = []
    private static let nL = 21, nA = 26, nB = 28, sL: Float = 6, sC: Float = 4
    private static func cell(_ c: V3) -> (Int, Int, Int) {
        (max(1, min(nL - 2, Int(c.x / sL) + 1)), max(1, min(nA - 2, Int((c.y + 40) / sC) + 1)), max(1, min(nB - 2, Int((c.z + 40) / sC) + 1)))
    }
    private static func at(_ l: Int, _ a: Int, _ b: Int) -> Int { (l * nA + a) * nB + b }

    /// 對齊時用的顏色：把毛色之間的差距放大到同樣的尺度（橘白的差距比黑白小很多）
    func feature(_ i: Int) -> V3 { (furs[i].lab - furs[0].lab) / spread * 0.8 }
    private var spread: Float = 100

    /// 哪一種毛當底色（最淺的那種；只有一種毛就是它）
    var base: Int { furs.indices.max { furs[$0].lab.x - simd_length(V2(furs[$0].lab.y, furs[$0].lab.z)) < furs[$1].lab.x - simd_length(V2(furs[$1].lab.y, furs[$1].lab.z)) } ?? 0 }
    /// 介於兩種毛色之間的位置：0 是 i、1 是 j。彩度差很多時少看亮度，陰影才不會影響
    func between(_ c: V3, _ i: Int, _ j: Int) -> Float {
        let d = furs[j].lab - furs[i].lab, w = V3(simd_length(V2(d.y, d.z)) > 14 ? 0.08 : 1, 1, 1)
        return simd_dot((c - furs[i].lab) * w, d) / max(1, simd_dot(d * w, d))
    }
    /// 分色。cut 是底色與其他毛色的分界（每張照片不同）
    func pick(_ c: V3, base b: Int, cut: Float) -> Int {
        guard furs.count > 1 else { return 0 }
        var best = 0, most = -1
        for i in furs.indices {
            var win = 0
            for j in furs.indices where j != i { let t = between(c, i, j), k = i == b ? cut : j == b ? 1 - cut : 0.5; if t < k { win += 1 } }
            if win > most { most = win; best = i }
        }
        return best
    }
    /// JSON 裡的顏色名稱：底色 base、最多的花色 main，其他依序編號
    func name(_ i: Int) -> String {
        if i == base { return "base" }
        let rest = furs.indices.filter { $0 != base }, k = rest.firstIndex(of: i) ?? 0; return k == 0 ? "main" : "color\(k + 1)"
    }
    func skin(_ lab: V3) -> Bool { index(lab) < 0 }

    /// 最接近的毛色；-1 是皮膚、舌頭這類不算花紋的顏色
    func index(_ lab: V3) -> Int { let c = FurPalette.cell(lab); return Int(table[FurPalette.at(c.0, c.1, c.2)]) }

    /// 畫在貓身上的顏色。照片裡的毛有陰影、偏暗，取比較亮的那一段；白與黑拉到乾淨的白與黑
    func paint(_ i: Int, _ x: [V3]) -> V3 {
        let f = furs[i].lab, l = x.map(\.x), a = x.isEmpty ? f.y : percentile(x.map(\.y), 0.5), b = x.isEmpty ? f.z : percentile(x.map(\.z), 0.5)
        let c = simd_length(V2(a, b)), L = x.isEmpty ? f.x : percentile(l, 0.72)
        if furs[i].name == "白" { return Lab.srgb(Lab.rgb(V3(97.6, max(-0.5, min(1, a * 0.2)), max(0.5, min(5, b * 0.45))))) }
        if furs[i].name == "黑" { return Lab.srgb(Lab.rgb(V3(12.5, 2, c > 6 ? 1.5 : -2))) }
        let k = lerp(1, max(1, min(1.6, 54 / max(1, c))), smooth(21, 30, c)) // 橘毛在室內燈下會偏淡，補回來；棕、灰照原樣
        return Lab.srgb(Lab.rgb(V3(min(92, L), a * k, b * k)))
    }

    init(_ x: [V3]) {
        typealias F = FurPalette
        let N = F.nL * F.nA * F.nB
        var d = [Float](repeating: 0, count: N)
        for q in x { let c = F.cell(q); d[F.at(c.0, c.1, c.2)] += 1 }
        for (step, times) in [(F.nA * F.nB, 3), (F.nB, 1), (1, 1)] { for _ in 0..<times {
            let s = d; for i in 0..<N { d[i] = s[i] * 0.5 + (i >= step ? s[i - step] : 0) * 0.25 + (i + step < N ? s[i + step] : 0) * 0.25 }
        } }
        // 由高往低長大；兩座山之間的鞍部夠深才算兩種顏色
        var root = [Int](repeating: -1, count: N)
        func find(_ i: Int) -> Int { var j = i; while root[j] != j { j = root[j] }; return j }
        let order = (0..<N).filter { d[$0] > Float(x.count) * 2e-5 }.sorted { d[$0] > d[$1] }
        for i in order {
            var near: [Int] = []
            for dl in [-1, 0, 1] { for da in [-1, 0, 1] { for db in [-1, 0, 1] {
                let j = i + F.at(dl, da, db); if j >= 0, j < N, root[j] >= 0 { let r = find(j); if !near.contains(r) { near.append(r) } }
            } } }
            guard let top = near.max(by: { d[$0] < d[$1] }) else { root[i] = i; continue }
            root[i] = top
            for r in near where r != top && d[i] > d[r] * 0.55 { root[r] = top }
        }
        var sum: [Int: (V3, Float)] = [:]
        for q in x { let c = F.cell(q), i = F.at(c.0, c.1, c.2); if root[i] >= 0 { let r = find(i); let s = sum[r] ?? (.zero, 0); sum[r] = (s.0 + q, s.1 + 1) } }
        let total = max(1, sum.values.reduce(0) { $0 + $1.1 })
        var keep: [(Int, Fur)] = [], skin: Set<Int> = []
        for (r, s) in sum.sorted(by: { $0.key < $1.key }) {
            let m = s.0 / s.1, chroma = simd_length(V2(m.y, m.z)), hue = atan2(m.z, m.y) * 180 / .pi
            if chroma > 9 && hue < 38 && m.x > 35 { skin.insert(r); continue }      // 粉紅皮膚、舌頭
            if s.1 / total < 0.015 { continue }
            let n = chroma < 13 ? (m.x > 62 ? "白" : m.x < 34 ? "黑" : "灰") : (m.x < 38 ? "深棕" : hue < 72 ? "橘" : "米黃")
            keep.append((r, Fur(lab: m, share: s.1 / total, name: n)))
        }
        if keep.isEmpty { let m = x.isEmpty ? V3(90, 0, 0) : x.reduce(V3(0, 0, 0), +) / Float(x.count); keep = [(-1, Fur(lab: m, share: 1, name: m.x > 62 ? "白" : m.x < 34 ? "黑" : "灰"))] }
        keep.sort { $0.1.share > $1.1.share }
        furs = keep.map(\.1)
        spread = max(10, furs.map { simd_length($0.lab - furs[0].lab) }.max() ?? 100)
        table = [Int8](repeating: 0, count: N)
        for i in 0..<N {
            if root[i] >= 0 { let r = find(i); if let k = keep.firstIndex(where: { $0.0 == r }) { table[i] = Int8(k); continue }; if skin.contains(r) { table[i] = -1; continue } }
            let c = V3((Float(i / (F.nA * F.nB)) - 0.5) * F.sL, (Float(i / F.nB % F.nA) - 0.5) * F.sC - 40, (Float(i % F.nB) - 0.5) * F.sC - 40)
            table[i] = Int8(furs.indices.min { simd_length_squared((furs[$0].lab - c) * V3(0.6, 1, 1)) < simd_length_squared((furs[$1].lab - c) * V3(0.6, 1, 1)) } ?? 0)
        }
    }
}
