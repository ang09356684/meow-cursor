import Foundation
import simd

/// 虎斑：同一種毛色裡面，比周圍深的條紋
enum CatStripe {
    /// 每個像素比同色的鄰近區域亮或暗多少（對數）。只跟同色毛比，白毛與陰影邊界不會混進來
    static func contrast(_ v: PhotoView, _ k: Int) -> [Float] {
        let w = v.photo.img.w, h = v.photo.img.h, S = v.fit.body.s, W = w + 1
        var sum = [SIMD2<Double>](repeating: .zero, count: W * (h + 1))
        for y in 0..<h { var row = SIMD2<Double>.zero; for x in 0..<w {
            let i = y * w + x; if v.label[i] == Int8(k), !v.hits[i].inner { row += SIMD2(Double(log(max(0.004, Lab.linear(v.photo.img.px[i]).y))), 1) }
            sum[(y + 1) * W + x + 1] = sum[y * W + x + 1] + row
        } }
        func mean(_ x: Int, _ y: Int, _ r: Int) -> (Float, Float) {
            let x0 = max(0, x - r), x1 = min(w, x + r + 1), y0 = max(0, y - r), y1 = min(h, y + r + 1), s = sum[y1 * W + x1] - sum[y0 * W + x1] - sum[y1 * W + x0] + sum[y0 * W + x0]
            return s.y < 1 ? (0, 0) : (Float(s.x / s.y), Float(s.y) / Float((x1 - x0) * (y1 - y0)))
        }
        var o = [Float](repeating: .nan, count: w * h)
        for y in 0..<h { for x in 0..<w where v.label[y * w + x] == Int8(k) {
            let i = y * w + x, p = v.hits[i].part; guard p >= 0, p < 7 else { continue }
            let big: Float = p == 1 ? 0.30 : p == 6 ? 0.34 : 0.42, a = mean(x, y, max(1, Int(S * (p == 1 ? 0.025 : 0.05)))), b = mean(x, y, max(3, Int(S * big)))
            if a.1 > 0.6 && b.1 > 0.35 { o[i] = a.0 - b.0 }
        } }
        return o
    }
    /// 合併成花紋座標的明暗圖；nan 是沒看到
    static func merge(_ views: [PhotoView], _ con: [[Float]], _ part: Int) -> (c: [Float], k: [Float]) {
        let (w, h) = CatAtlas.size[part]; var c = [Float](repeating: 0, count: w * h), k = c
        for (v, s) in zip(views, con) {
            let q = (part == 1 ? v.headQuality : v.quality) * v.trust[part]; guard q > 0.1 else { continue }
            for j in 0..<h { for i in 0..<w {
                var (a, b) = CatAtlas.coord(part, i, j); if part == 0 { (a, b) = CatFlank.back(v, a, b) }; guard let (p, m) = v.look(part, a, b), m > 0.16 else { continue }
                let e = s[Int(p.y) * v.photo.img.w + Int(p.x)]; guard e.isFinite else { continue }
                let g = pow(m * q, 4); c[j * w + i] += e * g; k[j * w + i] += g
            } }
        }
        for i in 0..<w * h { c[i] = k[i] > 0 ? c[i] / k[i] : .nan }
        return (c, k)
    }
    struct Band { var pts: [V2]; var up: Float; var depth: Float; var long: Float; var count: Int; var source: Int }
    /// 描出深色條紋。region：這種毛色的範圍。太粗的是陰影、太短的是雜點
    static func bands(_ m: (c: [Float], k: [Float]), _ part: Int, _ region: PartMap, _ fur: Int) -> [Band] {
        let (w, h) = CatAtlas.size[part]; var c = m.c.map { $0.isFinite ? max(-0.5, min(0.5, $0)) : 0 }
        for _ in 0..<2 { let a = c; for y in 1..<h - 1 { for x in 1..<w - 1 { let i = y * w + x; c[i] = (a[i] * 2 + a[i - 1] + a[i + 1] + a[i - w] + a[i + w]) / 6 } } }
        let cut: Float = part == 1 ? -0.10 : -0.085
        var on = [Bool](repeating: false, count: w * h)
        for y in 0..<h { for x in 0..<w {
            let i = y * w + x; guard m.c[i].isFinite, c[i] < cut, region.label[i] == fur else { continue }
            if part == 1 { // 眼睛一圈是眼線，不是虎斑
                let (lon, lat) = CatAtlas.coord(1, x, y), a = lon * .pi / 180, b = lat * .pi / 180
                if cos(b) * cos(a) > 0, simd_length(V2(abs(0.196 * cos(b) * sin(a)) - 0.092, 0.196 * sin(b) - 0.012) / V2(0.070, 0.074)) < 1 { continue }
                if lat < -35 || lat > 58 { continue }
            }
            if part == 0 { let u = CatAtlas.coord(0, x, y).0; if u < 0.02 || u > 0.97 { continue } } // 臀部與肩頸的明暗大多是立體陰影
            on[i] = true
        } }
        // 到條紋外面的距離：最厚的地方就是半寬
        var d = [Float](repeating: 0, count: w * h)
        for y in 1..<h - 1 { for x in 1..<w - 1 where on[y * w + x] { d[y * w + x] = min(d[y * w + x - 1], d[(y - 1) * w + x], d[(y - 1) * w + x - 1] + 0.4, d[(y - 1) * w + x + 1] + 0.4) + 1 } }
        for y in stride(from: h - 2, to: 0, by: -1) { for x in stride(from: w - 2, to: 0, by: -1) where on[y * w + x] { d[y * w + x] = min(d[y * w + x], min(d[y * w + x + 1], d[(y + 1) * w + x], d[(y + 1) * w + x + 1] + 0.4, d[(y + 1) * w + x - 1] + 0.4) + 1) } }
        var out: [Band] = [], seen = [Bool](repeating: false, count: w * h)
        let wide: Float = part == 1 ? 7.5 : 5.5
        for s in 0..<w * h where on[s] && !seen[s] {
            var comp = [s], k = 0, lo = V2(1e9, 1e9), hi = -lo, sum: Float = 0, fat: Float = 0, rim: Float = 0, open: Float = 1; seen[s] = true
            while k < comp.count {
                let i = comp[k], x = i % w, y = i / w; k += 1; sum += m.c[i]; fat = max(fat, d[i]); lo = simd_min(lo, V2(Float(x), Float(y))); hi = simd_max(hi, V2(Float(x), Float(y)))
                for j in [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, i - w, i + w] where j >= 0 && j < w * h {
                    if on[j] { if !seen[j] { seen[j] = true; comp.append(j) } } else if m.c[j].isFinite && region.label[j] == fur { open += 1 } else { rim += 1 }
                }
            }
            let long = simd_length(hi - lo), n = comp.count, deep = part == 0 && -sum / Float(n) > 0.45   // 深到這樣一定是條紋，不是陰影
            guard n > (part == 1 ? 60 : 45), fat < wide * (deep ? 1.7 : 1), long > fat * (deep ? 2.4 : 3.4), long > 12, deep || rim < open * 0.55 else { continue } // 沿著色塊邊緣的多半是陰影
            for p in strokes(comp.map { V2(Float($0 % w), Float($0 / w)) }) { out.append(Band(pts: p, up: rise(p, part), depth: -sum / Float(n), long: long, count: n, source: -1)) }
        }
        return out.sorted { $0.count > $1.count }
    }
    /// 條紋有多直（1 = 由背脊往肚子，0 = 沿著身體）
    private static func rise(_ p: [V2], _ part: Int) -> Float {
        guard part == 0, p.count > 7 else { return 1 }
        let (w, h) = CatAtlas.size[0], d = p[6] - p[0], a = abs(d.x) / Float(w) * 1.6 * 0.40, b = abs(d.y) / Float(h) * 0.60; return b / max(1e-4, sqrt(a * a + b * b))
    }
    /// 把一塊條紋整理成乾淨的筆畫：沿主軸配一條弧線，中間粗、兩端收尖。彎太多就拆成兩筆
    private static func strokes(_ p: [V2], _ level: Int = 0) -> [[V2]] {
        guard p.count >= 24 else { return [] }
        let n = Float(p.count), m = p.reduce(V2(0, 0), +) / n; var xx: Float = 0, xy: Float = 0, yy: Float = 0
        for q in p { let d = q - m; xx += d.x * d.x; xy += d.x * d.y; yy += d.y * d.y }
        let a = 0.5 * atan2(2 * xy, xx - yy), X = V2(cos(a), sin(a)), Y = V2(-X.y, X.x), t = p.map { simd_dot($0 - m, X) }, c = p.map { simd_dot($0 - m, Y) }
        // c = k0 + k1 t + k2 t²（最小平方）
        var A = M3(), r = V3(0, 0, 0); for (s, e) in zip(t, c) { let f = V3(1, s / 10, s * s / 100); A += M3(f * f.x, f * f.y, f * f.z); r += f * e }
        let k = (A + M3(diagonal: V3(repeating: 0.01))).inverse * r; func arc(_ s: Float) -> Float { k.x + k.y * s / 10 + k.z * s * s / 100 }
        let lo = t.min()!, hi = t.max()!, off = zip(t, c).map { $1 - arc($0) }, spread = sqrt(off.reduce(0) { $0 + $1 * $1 } / n), half = n / max(1, hi - lo) / 2
        if spread > max(1.6, half * 0.95), level < 2 { return strokes(p.indices.filter { off[$0] > 0 }.map { p[$0] }, level + 1) + strokes(p.indices.filter { off[$0] <= 0 }.map { p[$0] }, level + 1) }
        guard hi - lo > 9, hi - lo > half * 5 else { return [] }
        let w = max(1.0, min(level == 0 && half > 2.6 ? 3.4 : 2.6, half * 1.1)); var up: [V2] = [], down: [V2] = []
        for i in 0...6 { let s = Float(i) / 6, q = lerp(lo, hi, s), b = w * max(0.12, 1 - pow(abs(2 * s - 1), 2.4)), o = m + X * q + Y * arc(q); up.append(o + Y * b); down.append(o - Y * b) }
        return [up + down.reversed()]
    }
    /// 軀幹左右、臉各挑條紋最清楚的一張：幾張疊起來會因為對位誤差而糊掉
    static func best(_ views: [PhotoView], _ con: [[Float]], _ maps: [PartMap], _ fur: Int) -> [(part: Int, band: Band)] {
        var out: [(Int, Band)] = []
        for (part, side) in [(0, 1), (0, -1), (1, 0)] {
            var top: ([Band], Float) = ([], 0)
            for (vi, v) in views.enumerated() {
                var m = merge([v], [con[vi]], part); let (w, h) = CatAtlas.size[part]
                if side != 0 { for y in 0..<h where (y >= h / 2) != (side > 0) { for x in 0..<w { m.c[y * w + x] = .nan } } }
                var b = bands(m, part, maps[part], fur).filter { $0.up > 0.7 }; guard b.count >= 2 else { continue }
                for i in b.indices { b[i].source = vi }
                let s = b.reduce(Float(0)) { $0 + $1.long * min(0.35, $1.depth) * $1.up } * (part == 1 ? v.headQuality : v.quality) * v.trust[part]
                if s > top.1 { top = (b, s) }
            }
            out += top.0.map { (part, $0) }
        }
        return out
    }
    /// 尾巴與腿的環紋：每張照片的長度比例略有不同，合起來會糊掉，所以挑環紋最清楚的一張
    static func rings(_ views: [PhotoView], _ con: [[Float]], _ part: Int) -> (rings: [(Float, Float, Float)], source: Int) {
        let (w, h) = CatAtlas.size[part], leg = part != 6, cut: Float = leg ? -0.12 : -0.035; var best: ([(Float, Float, Float)], Int, Float) = ([], -1, 0)
        for (vi, v) in views.enumerated() {
            let m = merge([v], [con[vi]], part); var p = [Float](repeating: .nan, count: w)
            for x in 0..<w { var a: Float = 0, n: Float = 0; for y in 0..<h where m.c[y * w + x].isFinite { a += m.c[y * w + x]; n += 1 }; if n >= Float(max(2, h / 8)) { p[x] = a / n } }
            guard p.filter({ $0.isFinite }).count > w / 4 else { continue }
            func mean(_ x: Int, _ r: Int) -> Float { var a: Float = 0, n: Float = 0; for q in max(0, x - r)...min(w - 1, x + r) where p[q].isFinite { a += p[q]; n += 1 }; return n > 0 ? a / n : 0 }
            let q = (0..<w).map { p[$0].isFinite ? mean($0, 1) - mean($0, 12) : 0 }
            var r: [(Float, Float, Float)] = [], x = 0, power: Float = 0
            while x < w { if q[x] < cut { var e = x, s: Float = 0; while e < w && q[e] < cut { s += q[e]; e += 1 }
                if e - x >= 3 && e - x <= 16 { r.append((Float(x) / Float(w), Float(e) / Float(w), -s / Float(e - x))); power += -s }; x = e } else { x += 1 } }
            if r.count >= (leg ? 2 : 3), power > best.2 { best = (r, vi, power) }
        }
        return (best.0, best.1)
    }
}
