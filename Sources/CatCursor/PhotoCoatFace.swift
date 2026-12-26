import AppKit
import simd

/// 鼻子、嘴巴旁的小斑：把每張正臉攤平到同一個平面，對齊後取中位數，偶爾的反光、鬍鬚、陰影就會消失
struct FacePlate {
    static let w = 208, h = 168, lo = V2(-0.104, -0.128), step: Float = 0.001   // 花紋 front 座標，每格 0.001
    var c = [V3](repeating: .zero, count: w * h)     // Lab，白毛＝100
    var n = [Float](repeating: 0, count: w * h)      // 有幾張看到（加權）
    var used: [Int] = []
    var hit = [[Float]]()                            // 每種毛色有多少比例的照片同意
    var votes = [[Int]]()                            // 每種毛色有幾張照片同意
    var each: [(c: [V3], k: [Float])] = []           // 每張對齊後的臉

    static func at(_ i: Int, _ j: Int) -> V2 { V2(lo.x + (Float(i) + 0.5) * step, lo.y + (Float(j) + 0.5) * step) }

    /// 一張照片攤平後的臉（從原始解析度取樣）
    static func sample(_ v: PhotoView) -> (c: [V3], k: [Float])? {
        guard v.fit.headOK, v.headQuality > 0.35, v.fit.view(head: true).el > -50 else { return nil }
        let b = v.fit.body, W = v.photo.img.w, H = v.photo.img.h
        var c = [V3](repeating: .zero, count: w * h), k = [Float](repeating: 0, count: w * h)
        // 只裁臉的範圍，用原圖解析度
        let ctr = b.eyes, R = b.hs * 1.6, s = 1 / v.photo.k
        let box = CGRect(x: CGFloat((ctr.x - R) * s), y: CGFloat((-ctr.y - R) * s), width: CGFloat(R * 2 * s), height: CGFloat(R * 2 * s)).integral.intersection(CGRect(x: 0, y: 0, width: v.photo.full.width, height: v.photo.full.height))
        guard !box.isEmpty, let cut = v.photo.full.cropping(to: box) else { return nil }
        let z = min(1, 420 / Float(box.width)), cw = max(8, Int(Float(box.width) * z)), ch = max(8, Int(Float(box.height) * z))
        guard let im = PhotoImage(cut, width: cw, height: ch) else { return nil }
        for j in 0..<h { for i in 0..<w {
            let q = at(i, j), r2 = simd_length_squared(q) / (0.196 * 0.196); guard r2 < 0.98 else { continue }
            let lat = asin(max(-1, min(1, q.y / 0.196))), lon = asin(max(-1, min(1, q.x / 0.196 / max(0.05, cos(lat)))))
            guard let (p, nz) = CatAtlas.point(1, lon * 180 / .pi, lat * 180 / .pi, b), nz > 0.2 else { continue }
            let x = pixel(p.x), y = pixel(-p.y); guard x >= 0, y >= 0, x < W, y < H, v.photo.mask[y * W + x] > 0.6, v.hits[y * W + x].part == 1 else { continue }
            let e = V2((p.x * s - Float(box.minX)) * z, (-p.y * s - Float(box.minY)) * z)
            c[j * w + i] = Lab.linear(im.at(e)); k[j * w + i] = nz
        } }
        // 白的基準用臉上亮的那一段（嘴邊通常最亮）；整張臉都深色就用整張照片的
        let lum = stride(from: 0, to: w * h, by: 5).filter { k[$0] > 0 }.map { c[$0].y }; guard lum.count > 500 else { return nil }
        let t = percentile(lum, 0.80), pick = stride(from: 0, to: w * h, by: 5).filter { k[$0] > 0 && c[$0].y >= t && c[$0].y <= percentile(lum, 0.97) }.map { c[$0] }
        var white = pick.reduce(V3(0, 0, 0), +) / Float(max(1, pick.count)); if white.y < v.tone.white.y * 0.45 { white = v.tone.white }
        for i in 0..<w * h where k[i] > 0 { c[i] = Lab.from(simd_min(c[i] / white, V3(1.15, 1.15, 1.15))) }
        return (c, k)
    }

    init(_ views: [PhotoView], _ pal: FurPalette) {
        typealias P = FacePlate
        let good = views.indices.filter { views[$0].headQuality > 0.35 && abs(views[$0].fit.view(head: true).az) < 62 }.sorted { views[$0].headQuality * cos(views[$0].fit.view(head: true).az * .pi / 180) > views[$1].headQuality * cos(views[$1].fit.view(head: true).az * .pi / 180) }.prefix(9)
        var set: [(Int, [V3], [Float], Float)] = []
        for i in good {
            guard let first = P.sample(views[i]) else { continue }
            var best = first
            // 和第一張（最清楚的）比，微移到最像的位置
            if let r = set.first {
                func cost(_ s: (c: [V3], k: [Float])) -> Float { var e: Float = 0, n: Float = 0; for q in stride(from: 0, to: P.w * P.h, by: 7) where s.k[q] > 0 && r.2[q] > 0 { e += min(35, simd_length((s.c[q] - r.1[q]) * V3(0.6, 1, 1))); n += 1 }; return n < 300 ? 99 : e / n }
                func moved(_ dx: Int, _ dy: Int) -> (c: [V3], k: [Float]) {
                    var c = [V3](repeating: .zero, count: P.w * P.h), k = [Float](repeating: 0, count: P.w * P.h)
                    for y in max(0, -dy)..<min(P.h, P.h - dy) { for x in max(0, -dx)..<min(P.w, P.w - dx) { c[y * P.w + x] = first.c[(y + dy) * P.w + x + dx]; k[y * P.w + x] = first.k[(y + dy) * P.w + x + dx] } }
                    return (c, k)
                }
                var bc = cost(first)
                for dy in stride(from: -9, through: 9, by: 3) { for dx in stride(from: -9, through: 9, by: 3) where dx != 0 || dy != 0 {
                    let s = moved(dx, dy), q = cost(s) + 0.05 * Float(abs(dx) + abs(dy)); if q < bc { bc = q; best = s }
                } }
            }
            set.append((i, best.c, best.k, views[i].headQuality))
        }
        // 口鼻一帶再各自微對齊：嘴邊的斑只有幾格大，差一點就會被抹平。外圍慢慢回到原位
        if set.count > 2 {
            let mid = V2(0, -0.055)
            func near(_ q: V2) -> Float { 1 - smooth(0.7, 1.35, simd_length((q - mid) / V2(0.050, 0.040))) }
            let zone = (0..<P.w * P.h).filter { near(P.at($0 % P.w, $0 / P.w)) > 0.95 && $0 % 2 == 0 }
            for _ in 0..<2 {
                var ref = [V3?](repeating: nil, count: P.w * P.h)
                for q in zone { let x = set.filter { $0.2[q] > 0.25 }.map { $0.1[q] }; if x.count > 1 { ref[q] = V3(percentile(x.map(\.x), 0.5), percentile(x.map(\.y), 0.5), percentile(x.map(\.z), 0.5)) } }
                for i in set.indices {
                    let (c0, k0) = (set[i].1, set[i].2); var best: (Float, Int, Int) = (.infinity, 0, 0)
                    for dy in -12...12 { for dx in -12...12 {
                        var e: Float = 0, n: Float = 0
                        for q in zone { guard let r = ref[q] else { continue }; let x = q % P.w + dx, y = q / P.w + dy; guard x >= 0, y >= 0, x < P.w, y < P.h, k0[y * P.w + x] > 0.2 else { continue }
                            e += min(45, simd_length((c0[y * P.w + x] - r) * V3(1, 1, 1))); n += 1 }
                        guard n > Float(zone.count) * 0.4 else { continue }
                        let t = e / n + 0.08 * simd_length(V2(Float(dx), Float(dy))); if t < best.0 { best = (t, dx, dy) }
                    } }
                    guard best.1 != 0 || best.2 != 0 else { continue }
                    for q in 0..<P.w * P.h { let x = q % P.w, y = q / P.w, f = near(P.at(x, y)); guard f > 0 else { continue }
                        let sx = x + Int((Float(best.1) * f).rounded()), sy = y + Int((Float(best.2) * f).rounded()); guard sx >= 0, sy >= 0, sx < P.w, sy < P.h else { continue }
                        set[i].1[q] = c0[sy * P.w + sx]; set[i].2[q] = k0[sy * P.w + sx] }
                }
            }
        }
        used = set.map(\.0); each = set.map { ($0.1, $0.2) }
        hit = pal.furs.map { _ in [Float](repeating: 0, count: P.w * P.h) }
        votes = pal.furs.map { _ in [Int](repeating: 0, count: P.w * P.h) }
        let base = pal.base
        for q in 0..<P.w * P.h {
            for s in set where s.2[q] > 0 {
                let c = s.1[q], hue = atan2(c.z, c.y) * 180 / .pi, chroma = simd_length(V2(c.y, c.z))
                if chroma > 14 && hue < 40 && hue > -60 { continue }                       // 粉紅：鼻頭、嘴唇、舌頭
                let k = pal.furs.count < 2 ? 0 : pal.pick(c, base: base, cut: 0.42); if k != base { hit[k][q] += s.2[q] * s.2[q] * s.3; votes[k][q] += 1 }
            }
            var s = set.filter { $0.2[q] > 0 }.map { ($0.1[q], $0.2[q] * $0.2[q] * $0.3) }; guard !s.isEmpty else { continue }
            let t = s.reduce(Float(0)) { $0 + $1.1 }; n[q] = t; for k in hit.indices { hit[k][q] /= t }
            var o = V3(0, 0, 0); for d in 0..<3 { s.sort { $0.0[d] < $1.0[d] }; var a: Float = 0; for e in s { a += e.1; if a >= t * 0.5 { o[d] = e.0[d]; break } } }
            c[q] = o
        }
    }
    static func image(_ c: [V3], _ k: [Float]) -> CGImage? {
        var o = PhotoImage(w: w, h: h, px: [V3](repeating: V3(0.3, 0, 0.4), count: w * h))
        for j in 0..<h { for i in 0..<w where k[j * w + i] > 0 { o.px[(h - 1 - j) * w + i] = Lab.srgb(Lab.rgb(c[j * w + i])) } }
        return o.cgImage()
    }

    /// 鼻頭（粉紅那一塊）的高度；找不到就是 nil（例如黑鼻子）
    func noseHeight() -> Float? {
        typealias P = FacePlate
        var on: [(Float, Float)] = []
        for j in 0..<P.h { for i in 0..<P.w where n[j * P.w + i] > 0 {
            let q = P.at(i, j), l = c[j * P.w + i], ch = simd_length(V2(l.y, l.z)), hue = atan2(l.z, l.y) * 180 / .pi
            if abs(q.x) < 0.026, q.y < -0.028, q.y > -0.095, l.x > 35, hue > -60, hue < 45 { on.append((q.y, ch)) }
        } }
        guard on.count > 80 else { return nil }
        let t = max(12, percentile(on.map(\.1), 0.95) * 0.72), k = on.filter { $0.1 >= t }; guard k.count > 30 else { return nil }
        return percentile(k.map(\.0), 0.5)
    }
    /// 虹膜的顏色：每張照片直接從兩眼取樣（只取黃、綠、藍，眼眶的皮膚偏紅），再取中位數
    static func eyeColor(_ views: [PhotoView]) -> V3? {
        var each: [V3] = []
        for v in views where v.headQuality > 0.35 {
            let D = simd_length(v.photo.pt(.eyeL) - v.photo.pt(.eyeR)) / v.photo.k, R = Int(D * 0.15); guard R > 5 else { continue }
            var x: [V3] = []
            for j in [Joint.eyeL, .eyeR] where v.photo.has(j, 0.5) {
                let o = v.photo.pt(j) / v.photo.k, box = CGRect(x: Int(o.x) - R, y: Int(o.y) - R, width: R * 2, height: R * 2)
                guard CGRect(x: 0, y: 0, width: v.photo.full.width, height: v.photo.full.height).contains(box), let cut = v.photo.full.cropping(to: box), let im = PhotoImage(cut, width: 40, height: 40) else { continue }
                for y in 0..<40 { for q in 0..<40 where (q - 20) * (q - 20) + (y - 20) * (y - 20) < 380 {
                    let l = Lab.from(simd_min(Lab.linear(im.px[y * 40 + q]) / v.tone.white, V3(1, 1, 1))), h = atan2(l.z, l.y) * 180 / .pi
                    if l.x > 22, l.x < 82, simd_length(V2(l.y, l.z)) > 12, (h > 60 && h < 150) || (h < -70 && h > -140) { x.append(l) }
                } }
            }
            guard x.count > 250 else { continue }
            let t = percentile(x.map(\.x), 0.5), y = x.filter { $0.x >= t }; each.append(V3(percentile(y.map(\.x), 0.5), percentile(y.map(\.y), 0.5), percentile(y.map(\.z), 0.5)))
        }
        guard !each.isEmpty else { return nil }
        let m = V3(percentile(each.map(\.x), 0.5), percentile(each.map(\.y), 0.5), percentile(each.map(\.z), 0.5)), k = max(1, min(2.2, 48 / max(1, simd_length(V2(m.y, m.z)))))
        return Lab.srgb(Lab.rgb(V3(max(58, min(72, m.x + 8)), m.y * k, m.z * k)))
    }
    /// 鼻頭的顏色
    func noseColor() -> V3? {
        typealias P = FacePlate
        var x: [V3] = []; for j in 0..<P.h { for i in 0..<P.w where n[j * P.w + i] > 0.2 { let q = P.at(i, j); if abs(q.x) < 0.010, abs(q.y + 0.048) < 0.007 { x.append(c[j * P.w + i]) } } }
        guard x.count > 60 else { return nil }
        let m = V3(percentile(x.map(\.x), 0.5), percentile(x.map(\.y), 0.6), percentile(x.map(\.z), 0.5)), ch = simd_length(V2(m.y, m.z)), hue = atan2(m.z, m.y) * 180 / .pi
        if ch < 8 || m.x < 32 { return m.x > 70 ? nil : Lab.srgb(Lab.rgb(V3(max(16, m.x * 0.8), m.y, m.z))) }      // 黑鼻子、深色鼻子
        if hue > 60 { return nil }
        // 太淡會看不出鼻子：壓深、加飽和；偏橘的是旁邊的毛映上去的，拉回粉紅
        let k = max(36, min(44, ch)), g = max(8, min(30, hue)) * .pi / 180; return Lab.srgb(Lab.rgb(V3(max(62, min(71, m.x + 4)), k * cos(g), k * sin(g))))
    }

    /// 鼻子到嘴巴這一帶：臉部疊圖比頭的貼圖清楚，沒有大片毛色的地方改成底色，小斑另外畫
    func clean(_ m: inout PartMap, _ pal: FurPalette, _ marks: [Mark]) {
        typealias P = FacePlate
        guard !used.isEmpty, pal.furs.count > 1 else { return }
        let mine = Set(marks.flatMap(\.inside)), b = pal.base
        for y in 0..<m.h { for x in 0..<m.w {
            let (lon, lat) = CatAtlas.coord(1, x, y), a = lon * .pi / 180, t = lat * .pi / 180; guard cos(t) * cos(a) > 0.2 else { continue }
            let q = V2(0.196 * cos(t) * sin(a), 0.196 * sin(t)), i = Int((q.x - P.lo.x) / P.step), j = Int((q.y - P.lo.y) / P.step)
            guard i >= 0, j >= 0, i < P.w, j < P.h, n[j * P.w + i] > 0.4, abs(q.x) < 0.075, q.y < -0.022, q.y > -0.10 else { continue }
            let f = pal.furs.indices.filter { $0 != b }.map { hit[$0][j * P.w + i] }.max() ?? 0
            if mine.contains(j * P.w + i) || f < 0.5 { for k in pal.furs.indices { m.prob[k][y * m.w + x] = k == b ? 1 : 0 }; m.guess[y * m.w + x] = false }
        } }
    }
    /// 大頭貓鼻子（含深色輪廓）在這個高度的半寬；0 = 沒有鼻子
    static func noseHalf(_ y: Float) -> Float {
        let n = (y * 1.18 + 0.048) / 1.15; guard n < 0.019 else { return 0 }
        return max(0, min(0.034, (0.0190 + 0.6 * n) / 0.8 * 1.15 / 1.18))
    }
    /// 大頭貓的鼻子比真貓大：小斑往外推，內緣剛好落在鼻子輪廓外，不會被蓋住也不會混在一起
    static func besideNose(_ q: V2) -> V2 {
        let h = noseHalf(min(q.y, -0.0235)) * (1 - smooth(-0.022, -0.008, q.y)), x = abs(q.x), far: Float = 0.085; guard h > 0, x < far else { return q }
        let near = h * 0.36, to = h + 0.0028, t = x <= near ? to : lerp(to, far, pow((x - near) / (far - near), 0.9)); return V2(q.x < 0 ? -t : t, q.y)
    }
    struct Mark { var fur: Int; var pts: [V2]; var tone: Float; var inside: [Int] }
    /// 鼻子、嘴巴旁獨立的小斑（連到大片毛色的不算，那由頭的花紋處理）
    func marks(_ pal: FurPalette) -> [Mark] {
        typealias P = FacePlate
        var out: [Mark] = []; guard used.count > 0, pal.furs.count > 1 else { return [] }
        for k in pal.furs.indices where k != pal.base {
            // 稍微模糊，鬍鬚與單根毛就會消失
            var f = hit[k]; for _ in 0..<2 { let a = f; for y in 1..<P.h - 1 { for x in 1..<P.w - 1 { let i = y * P.w + x; f[i] = (a[i] * 4 + (a[i - 1] + a[i + 1] + a[i - P.w] + a[i + P.w]) * 2 + a[i - P.w - 1] + a[i - P.w + 1] + a[i + P.w - 1] + a[i + P.w + 1]) / 16 } } }
            var on = [Bool](repeating: false, count: P.w * P.h)
            for y in 0..<P.h { for x in 0..<P.w {
                let q = P.at(x, y), i = y * P.w + x
                let eye = simd_length(V2(abs(q.x) - 0.092, q.y - 0.012) / V2(0.058, 0.063)) < 1, nose = abs(q.x) < 0.011 && q.y < -0.036
                on[i] = f[i] > 0.5 && !eye && !nose && q.y > -0.098
            } }
            var seen = [Bool](repeating: false, count: P.w * P.h)
            for s in 0..<P.w * P.h where on[s] && !seen[s] {
                var comp = [s], h = 0, edge = false; seen[s] = true
                while h < comp.count {
                    let i = comp[h], x = i % P.w, y = i / P.w; h += 1
                    if x < 3 || y < 3 || x > P.w - 4 || y > P.h - 4 { edge = true; continue }
                    // 碰到眼睛外圍的也算大片
                    let q = P.at(x, y); if simd_length(V2(abs(q.x) - 0.092, q.y - 0.012) / V2(0.061, 0.066)) < 1 { edge = true }
                    for j in [i - 1, i + 1, i - P.w, i + P.w] where on[j] && !seen[j] { seen[j] = true; comp.append(j) }
                }
                guard comp.count >= 28, comp.count < 3200, !edge else { continue }
                // 只有一兩張看到的多半是陰影（張嘴、低頭）
                guard percentile(comp.map { Float(votes[k][$0]) }, 0.6) >= Float(min(3, (used.count + 1) / 2)) else { continue }
                out.append(Mark(fur: k, pts: [], tone: percentile(comp.map { c[$0].x }, 0.4) / max(5, pal.furs[k].lab.x), inside: comp))
            }
        }
        out.sort { $0.inside.count > $1.inside.count }
        let small = dots(pal, out)
        for i in out.indices { out[i].pts = outline(out[i].inside, small) }
        return (out + small.map { p in
            Mark(fur: darkest(pal), pts: (0..<8).map { let t = Float($0) * .pi / 4; return P.lo + (p + V2(0.5, 0.5) + V2(cos(t), sin(t)) * 4.6) * P.step }, tone: 1, inside: [])
        }).filter { $0.pts.count >= 3 }.map { m in var m = m; if !m.inside.isEmpty { m.pts = m.pts.map(P.besideNose) }; return m }
    }
    private func darkest(_ pal: FurPalette) -> Int { pal.furs.indices.min { pal.furs[$0].lab.x < pal.furs[$1].lab.x } ?? 0 }
    /// 小斑的外框；旁邊有小黑點的話留一道底色，才看得出是兩塊
    private func outline(_ comp: [Int], _ holes: [V2]) -> [V2] {
        typealias P = FacePlate
        // 小斑畫在滑鼠指標大小的貓上會看不見，往外長一點
        var g = [Float](repeating: 0, count: P.w * P.h)
        let R = comp.count < 500 ? 4 : 2   // 越小的斑放大越多
        for i in comp { for dy in -R...R { for dx in -R...R where dx * dx + dy * dy <= R * R + 1 { let j = i + dy * P.w + dx; if j >= 0 && j < g.count { g[j] = 1 } } } }
        for h in holes { for i in g.indices where simd_length(V2(Float(i % P.w), Float(i / P.w)) - h) < 7.6 { g[i] = 0 } }
        for _ in 0..<3 { let a = g; for y in 1..<P.h - 1 { for x in 1..<P.w - 1 { let i = y * P.w + x; g[i] = (a[i] * 2 + a[i - 1] + a[i + 1] + a[i - P.w] + a[i + P.w]) / 6 } } }
        guard let loop = CatTrace.loops(P.w, P.h, { x, y in g[y * P.w + x] - 0.45 }).max(by: { $0.count < $1.count }) else { return [] }
        return CatTrace.simplify(loop, 0.8).map { P.lo + ($0 + V2(0.5, 0.5)) * P.step }
    }

    /// 比小斑更小的深色點（例如上唇的小黑點）：疊圖會抹平，所以逐張找，以小斑當定位點，好幾張都在同一處才算
    private func dots(_ pal: FurPalette, _ big: [Mark]) -> [V2] {
        typealias P = FacePlate
        guard each.count >= 3, pal.furs[pal.base].lab.x > 75, pal.furs[darkest(pal)].lab.x < 45 else { return [] }
        func center(_ x: [Int]) -> V2 { x.reduce(V2(0, 0)) { $0 + V2(Float($1 % P.w), Float($1 / P.w)) } / Float(max(1, x.count)) }
        let k = darkest(pal), main = big.first { $0.fur == k }, home = main.map { center($0.inside) }
        var near = Set<Int>(); if let m = main { for i in m.inside { for dy in -9...9 { for dx in -9...9 { near.insert(i + dy * P.w + dx) } } } }
        func blur(_ a: [Float], _ n: Int) -> [Float] { var f = a; for _ in 0..<n { let b = f; for y in 1..<P.h - 1 { for x in 1..<P.w - 1 { let i = y * P.w + x; f[i] = (b[i] * 2 + b[i - 1] + b[i + 1] + b[i - P.w] + b[i + P.w]) / 6 } } }; return f }
        var found: [(photo: Int, at: V2)] = [], seen = 0
        for (n, s) in each.enumerated() {
            // 深色程度；粉紅（鼻孔、嘴唇）不算
            let d = (0..<P.w * P.h).map { i -> Float in let c = s.c[i], ch = simd_length(V2(c.y, c.z)), hue = atan2(c.z, c.y) * 180 / .pi; return s.k[i] <= 0 || (ch > 14 && hue < 40 && hue > -60) ? 0 : max(0, min(75, 92 - c.x)) }
            var shift = V2(0, 0)
            if let h = home { let x = near.filter { $0 >= 0 && $0 < d.count && d[$0] > 48 }; guard x.count > 25 else { continue }; shift = center(Array(x)) - h }
            seen += 1
            let a = blur(d, 4), b = blur(d, 30)
            for y in 12..<P.h - 6 { for x in 40..<P.w - 40 {
                let i = y * P.w + x, q = P.at(x, y); guard s.k[i] > 0.2, abs(q.x) > 0.005, abs(q.x) < 0.05, q.y < -0.040, q.y > -0.092, a[i] > 38, simd_length(V2(s.c[i].y, s.c[i].z)) < 14 else { continue }
                var top = true; for dy in -3...3 { for dx in -3...3 where (dx != 0 || dy != 0) && a[i + dy * P.w + dx] > a[i] { top = false } }
                // 左右對稱的深點是鼻孔或嘴角，不是花紋
                let m = Int((-q.x - P.lo.x) / P.step); var twin: Float = 0
                for dy in -4...4 { for dx in -4...4 { twin = max(twin, a[(y + dy) * P.w + m + dx]) } }
                if top, a[i] - b[i] > 6, twin < a[i] * 0.7 { found.append((n, V2(Float(x), Float(y)) - shift)) }
            } }
        }
        // 小斑正中間的是小斑自己
        var out: [V2] = [], rest = found.filter { f in home.map { simd_length(f.at - $0) > 5 } ?? true }
        func agree(_ c: V2) -> Int { var p = Set<Int>(); for f in rest where simd_length(f.at - c) < 6 { p.insert(f.photo) }; return p.count }
        while let c = rest.max(by: { agree($0.at) < agree($1.at) }) {
            let g = rest.filter { simd_length($0.at - c.at) < 6 }; rest.removeAll { simd_length($0.at - c.at) < 9 }
            guard Set(g.map(\.photo)).count >= max(3, (seen + 2) / 3) else { break }
            out.append(V2(percentile(g.map(\.at.x), 0.5), percentile(g.map(\.at.y), 0.5)))
            if out.count == 3 { break }
        }
        return out
    }
}
