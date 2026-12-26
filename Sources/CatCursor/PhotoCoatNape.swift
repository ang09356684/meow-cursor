import Foundation
import simd

/// 後頸專用的座標。低頭、抬頭時後頸的毛會在「頭」和「軀幹」之間移來移去，用骨架座標合併會互相抵消；
/// 改成從肩膀（t=0）到兩耳根中點（t=1）按比例量，每張照片都對得上。v 是左右角度：0 正中、+ 左側
enum CatNape {
    static let w = 78, h = 60, t0: Float = -0.30, t1: Float = 1.26, v1: Float = 120
    static func coord(_ i: Int, _ j: Int) -> (Float, Float) { (lerp(t0, t1, (Float(i) + 0.5) / Float(w)), lerp(-v1, v1, (Float(j) + 0.5) / Float(h))) }

    /// 照片上的像素 → 後頸座標；不在頸背附近的是 nil
    static func ruler(_ v: PhotoView) -> ((Int) -> (t: Float, v: Float)?)? {
        let b = v.fit.body; guard v.fit.hasBody, v.fit.headOK else { return nil }
        let ear = { (s: Int) -> V3 in (b.ear(s, CatBody.earIn) + b.ear(s, CatBody.earOut)) * 0.5 }
        let C = b.bones[2].a, E = (ear(0) + ear(1)) * 0.5, ax = E - C, L2 = simd_length_squared(ax), n = ax / sqrt(max(1e-3, L2)), W = v.photo.img.w, hits = v.hits, mask = v.photo.mask
        func flat(_ d: V3) -> V3 { let q = d - n * simd_dot(d, n), l = simd_length(q); return l > 1e-3 ? q / l : V3(0, 0, 0) }
        // 背脊方向：肩膀用軀幹的上方，後腦用頭的後上方
        let d0 = flat(b.bones[2].fa.columns.2); var d1 = flat(b.head.columns.2 - b.head.columns.0)
        if v.photo.fromBehind { // 正後方拍的：兩耳中間就是正中線，不靠估出來的頭部角度
            let j = v.photo.joints, wide = simd_length(j[5] - j[2]) / max(1, simd_length((j[0] + j[3] - j[2] - j[5]) * 0.5)), k = smooth(0.8, 1.3, wide)
            d1 = flat(d1 * (1 - k) + flat(V3(0, 0, 1)) * k)
        }
        return { i in
            let s = hits[i]; guard mask[i] > 0.6, !s.inner, (s.part == 0 && s.u > 0.7) || (s.part == 1 && s.q.x < -0.45) else { return nil }
            let P = V3(Float(i % W), -Float(i / W), s.z), t = simd_dot(P - C, ax) / L2; guard t > t0, t < t1 else { return nil }
            let up = flat(d0 * (1 - clamp01(t)) + d1 * clamp01(t)), left = simd_cross(up, n), o = P - C - ax * t
            return (t, atan2(simd_dot(o, left), simd_dot(o, up)) * 180 / .pi)
        }
    }

    /// 一張照片的後頸，和它在共同座標裡的位移（骨架估不準的部分）
    struct Sheet {
        var view: Int, fur: [Int], k: [Float], q: Float
        var cover: Float                                    // 後頸拍到多少（正後方、上方拍的最多）
        var dt: Float = 0, dv: Float = 0, sv: Float = 1, fit: Float = 1
    }
    static func sheets(_ views: [PhotoView]) -> [Sheet] {
        var out: [Sheet?] = views.map { _ in nil }; let lock = NSLock()
        DispatchQueue.concurrentPerform(iterations: views.count) { n in
            let v = views[n]; guard let at = ruler(v), v.fit.headError < 0.3 else { return }
            var fur = [Int](repeating: -1, count: w * h), k = [Float](repeating: 0, count: w * h)
            for i in v.hits.indices where v.label[i] >= 0 {
                guard let (t, a) = at(i), abs(a) < v1 else { continue }
                let c = Int((a + v1) / (2 * v1) * Float(h)) * w + Int((t - t0) / (t1 - t0) * Float(w)), f = v.hits[i].face * v.hits[i].face
                if f > k[c] { k[c] = f; fur[c] = Int(v.label[i]) }
            }
            guard k.filter({ $0 > 0.1 }).count > 150 else { return }
            var c: Float = 0, m: Float = 0
            for y in 0..<h { for x in 0..<w { let (t, a) = coord(x, y); if t > 0.35, t < 1.0, abs(a) < 60 { c += min(1, k[y * w + x] / 0.35); m += 1 } } }
            let q = v.crisp * exp(-v.fit.headError * 5) * (1 - smooth(0.12, 0.35, v.fit.jointError))
            lock.lock(); out[n] = Sheet(view: n, fur: fur, k: k, q: q, cover: c / m); lock.unlock()
        }
        return out.compactMap { $0 }.filter { $0.q > 0.05 }
    }

    /// 把一張照片的每一格放到共同座標
    private static func each(_ s: Sheet, _ dt: Float, _ dv: Float, _ sv: Float, _ f: (Int, Int, Float) -> Void) {
        let a = dt / (t1 - t0) * Float(w), b = dv / (2 * v1) * Float(h), c = Float(h) / 2
        for y in 0..<h { let Y = Int(((Float(y) + 0.5 - c) * sv + b + c).rounded(.down)); guard Y >= 0, Y < h else { continue }
            for x in 0..<w where s.fur[y * w + x] >= 0 { let X = Int((Float(x) + 0.5 + a).rounded(.down)); if X >= 0 && X < w { f(Y * w + X, s.fur[y * w + x], s.k[y * w + x]) } } }
    }
    private static func sum(_ s: [Sheet], _ K: Int, _ power: Float) -> [[Float]] {
        var o = [[Float]](repeating: [Float](repeating: 0, count: w * h), count: K)
        for q in s { each(q, q.dt, q.dv, q.sv) { i, l, k in o[l][i] += pow(k * q.q, power) } }
        return o
    }

    /// 後頸上被底色圍住的小斑（例如一串黑點）
    private static func spots(_ s: Sheet, _ base: Int) -> [(t: Float, v: Float, size: Float)] {
        var seen = [Bool](repeating: false, count: w * h), out: [(t: Float, v: Float, size: Float)] = []
        for c in 0..<w * h where s.fur[c] >= 0 && s.fur[c] != base && !seen[c] {
            var comp = [c], n = 0, rim = 0, open = 0, t: Float = 0, v: Float = 0, k: Float = 0; seen[c] = true
            while n < comp.count {
                let i = comp[n], x = i % w, y = i / w; n += 1; let q = coord(x, y); t += q.0; v += q.1; k += min(1, s.k[i] / 0.35)
                for (X, Y) in [(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)] {
                    guard X >= 0, Y >= 0, X < w, Y < h else { open += 1; continue }; let j = Y * w + X
                    if s.fur[j] == s.fur[c] { if !seen[j] { seen[j] = true; comp.append(j) } } else if s.fur[j] == base { rim += 1 } else { open += 1 }
                }
            }
            let m = Float(comp.count); t /= m; v /= m
            if comp.count >= 8, comp.count < 260, rim > open * 2, t > 0.3, t < 0.95, abs(v) < 60 { out.append((t, v, k)) }
        }
        return out
    }
    /// 挑一張當主圖：有小斑時選小斑拍得最完整的（要有三張以上的照片在附近也看到），否則選後頸拍得最完整的
    private static func lead(_ s: [Sheet], _ base: Int) -> Int? {
        let all = s.map { spots($0, base) }
        let real = s.indices.map { i in all[i].reduce(Float(0)) { sum, a in
            let same = s.indices.filter { j in all[j].contains { b in abs(a.t - b.t) < 0.18 && abs(a.v - b.v) < 32 } }.count; return sum + (same >= 3 ? min(60, a.size) : 0) } }
        let most = real.max() ?? 0
        func score(_ i: Int) -> Float { pow(s[i].cover, 0.7) * s[i].q + (most > 12 ? 1.5 * real[i] / most * min(1, s[i].cover * 1.5) : 0) }
        return s.indices.max { score($0) < score($1) }
    }

    /// 其他張移到和主圖（以及已經對好的）最吻合的位置
    static func align(_ s: inout [Sheet], _ K: Int, _ base: Int) {
        guard let first = lead(s, base) else { return }
        s.swapAt(0, first); guard s.count > 1 else { return }
        func soft(_ m: [[Float]]) -> [[Float]] { m.map { a in var b = a; for y in 0..<h { for x in 0..<w { var t: Float = 0, n: Float = 0; for dy in -1...1 { for dx in -1...1 where x + dx >= 0 && x + dx < w && y + dy >= 0 && y + dy < h { t += a[(y + dy) * w + x + dx]; n += 1 } }; b[y * w + x] = t / n } }; return b } }
        for round in 0..<4 {
            let now = s; var next = s; let lock = NSLock(), base = soft(sum([now[0]], K, 1))
            DispatchQueue.concurrentPerform(iterations: s.count - 1) { n in
                let i = n + 1, me = now[i]; var ref = base
                if round > 0 { let more = soft(sum(now.indices.filter { $0 != i && $0 != 0 && now[$0].fit > 0.62 }.map { now[$0] }, K, 1)); for k in 0..<K { for c in 0..<w * h { ref[k][c] = ref[k][c] * 3 + more[k][c] } } }
                var tot = [Float](repeating: 0, count: w * h); for k in 0..<K { for c in 0..<w * h { tot[c] += ref[k][c] } }
                // 兩種毛色各佔一半的分量，大片同色才不會蓋過小斑
                var amount = [Float](repeating: 1e-3, count: K); for c in 0..<w * h where me.fur[c] >= 0 { amount[me.fur[c]] += me.k[c] }
                let all = amount.reduce(0, +), gain = amount.map { 1 / max($0, all * 0.12) }
                var best: (e: Float, dt: Float, dv: Float, sv: Float, fit: Float) = (-1e9, 0, 0, 1, 0)
                for sv: Float in [0.8, 1, 1.25] { for a in -5...5 { for b in -8...8 {
                    let dt = Float(a) * 0.04, dv = Float(b) * 6; var e: Float = 0, ok: Float = 0, m: Float = 1e-3
                    each(me, dt, dv, sv) { c, l, k in
                        if tot[c] > 0.02 { let p = ref[l][c] / tot[c]; ok += k * p * gain[l]; m += k * gain[l]; e += k * gain[l] * log(0.08 + p) } else { e += k * gain[l] * log(0.5) }
                    }
                    e -= 0.10 * (dt * dt / 0.01 + dv * dv / 625 + log(sv) * log(sv) / 0.04)
                    if e > best.e { best = (e, dt, dv, sv, ok / m) }
                } } }
                lock.lock(); next[i].dt = best.dt; next[i].dv = best.dv; next[i].sv = best.sv; next[i].fit = best.fit; lock.unlock()
            }
            s = next
        }
        s = s.enumerated().filter { $0.offset == 0 || $0.element.fit > 0.62 }.map { $0.element }
    }

    /// 合起來的後頸：每格各毛色的比例；沒有照片看到的是 nil
    struct Chart { var prob: [[Float]]; var seen: [Bool]; var source: [Int]; var agree: [[UInt8]] }
    /// 大頭貓的脖子只有真貓一半長：被底色圍住的小斑沿脖子方向放大，才不會被壓成細線
    private static func grow(_ m: inout [[Float]], _ K: Int, _ base: Int) {
        let old = m; var fur = [Int](repeating: -1, count: w * h), seen = [Bool](repeating: false, count: w * h)
        for i in 0..<w * h { let k = (0..<K).max { old[$0][i] < old[$1][i] }!; if old[k][i] > 0 { fur[i] = k } }
        // 幾乎相連的兩點之間只有一格寬的細橋，先切開
        do { let f = fur; for y in 1..<h - 1 { for x in 1..<w - 1 where f[y * w + x] >= 0 && f[y * w + x] != base { let c = f[y * w + x], i = y * w + x
            if (f[i - 1] == base && f[i + 1] == base) || (f[i - w] == base && f[i + w] == base) { fur[i] = base; for k in 0..<K { m[k][i] = k == base ? 1 : 0 } }; _ = c } } }
        for c in 0..<w * h where fur[c] >= 0 && fur[c] != base && !seen[c] {
            var comp = [c], n = 0, rim = 0, open = 0, x0 = 0, y0 = 0; seen[c] = true
            while n < comp.count { let i = comp[n], x = i % w, y = i / w; n += 1; x0 += x; y0 += y
                for (X, Y) in [(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)] { guard X >= 0, Y >= 0, X < w, Y < h else { open += 1; continue }; let j = Y * w + X
                    if fur[j] == fur[c] { if !seen[j] { seen[j] = true; comp.append(j) } } else if fur[j] == base { rim += 1 } else { open += 1 } } }
            let cx = Float(x0) / Float(comp.count), cy = Float(y0) / Float(comp.count), (t, v) = coord(Int(cx), Int(cy))
            guard comp.count >= 8, comp.count < 260, rim > open * 2, t > 0.42, t < 0.86, abs(v) < 60 else { continue }
            let on = Set(comp), gx: Float = 1.7, gy: Float = 1.15, r = 14
            for y in max(0, Int(cy) - r)..<min(h, Int(cy) + r) { for x in max(0, Int(cx) - r)..<min(w, Int(cx) + r) {
                let X = Int((cx + (Float(x) - cx) / gx).rounded()), Y = Int((cy + (Float(y) - cy) / gy).rounded()), i = y * w + x
                guard X >= 0, Y >= 0, X < w, Y < h, on.contains(Y * w + X), fur[i] == base || on.contains(i) else { continue }
                for k in 0..<K { m[k][i] = k == fur[c] ? 1 : 0 }
            } }
        }
    }
    static func merge(_ s: [Sheet], _ K: Int, _ base: Int) -> Chart {
        // 主圖看得到的地方由它作主，小斑才不會被平均掉；其他照片補它看不到的
        // 幾乎沒拍到後頸中線的（側面照）對不準，不列入
        let all = s, s = all.enumerated().filter { $0.offset == 0 || ($0.element.cover > 0.08 && abs($0.element.dv) < 40 && $0.element.fit > 0.76) }.map { $0.element }
        var vote = sum(s, K, 3); if let q = s.first { each(q, q.dt, q.dv, q.sv) { i, l, k in vote[l][i] += pow(k + 0.12, 2) * 6 } }
        var c = Chart(prob: [[Float]](repeating: [Float](repeating: 0, count: w * h), count: K), seen: [Bool](repeating: false, count: w * h), source: [Int](repeating: -1, count: w * h), agree: [[UInt8]](repeating: [UInt8](repeating: 0, count: w * h), count: K)), top = [Float](repeating: 0, count: w * h)
        for q in s { each(q, q.dt, q.dv, q.sv) { i, l, k in if k * q.q > top[i] { top[i] = k * q.q; c.source[i] = q.view }; if k > 0.08 { c.agree[l][i] = min(250, c.agree[l][i] + 1) } } }
        grow(&vote, K, base)
        for i in 0..<w * h { let t = (0..<K).reduce(Float(0)) { $0 + vote[$1][i] }; c.seen[i] = top[i] > 0.04; for k in 0..<K { c.prob[k][i] = t > 0 ? vote[k][i] / t : 0 } }
        return c
    }

    private static func line(_ x: Float, _ k: [(Float, Float)]) -> Float { if x <= k[0].0 { return k[0].1 }; for i in 1..<k.count where x <= k[i].0 { return lerp(k[i - 1].1, k[i].1, (x - k[i - 1].0) / (k[i].0 - k[i - 1].0)) }; return k.last!.1 }
    /// 大頭貓的位置 → 後頸座標與採用的比重。大頭貓的脖子很短，背脊側 u 0.87–1.15 又折在裡面看不到，要重新分配
    static func place(_ part: Int, _ a: Float, _ b: Float) -> (t: Float, v: Float, k: Float)? {
        if part == 0 {
            let side = 1 - smooth(0.95, 1.1, a), k = smooth(0.62, 0.66, a) * (1 - smooth(lerp(75, 38, side), lerp(112, 62, side), abs(b))); guard k > 0 else { return nil }
            return (line(a, [(0.62, -0.25), (0.77, 0.38), (0.87, 0.47), (1.15, 0.50), (1.32, 0.80), (1.5, 0.92)]), turn(b), k)
        }
        let s = 180 - abs(a), k = (1 - smooth(50, 78, s)) * (1 - smooth(58, 72, b)) * smooth(-75, -55, b); guard k > 0 else { return nil }
        return (line(b, nape), turn(s * (a >= 0 ? 1 : -1)), k)
    }
    /// 從後上方拍到多少：只看到一邊的側面照不算
    static func rear(_ s: Sheet) -> Float {
        func side(_ lo: Float, _ hi: Float) -> Float {
            var n: Float = 0, a: Float = 0
            for y in 0..<h { let v = (Float(y) + 0.5) / Float(h) * 2 * v1 - v1; guard v > lo, v < hi else { continue }
                for x in 0..<w { let t = lerp(t0, t1, (Float(x) + 0.5) / Float(w)); if t > 0.15 && t < 0.95 { n += 1; if s.fur[y * w + x] >= 0 && s.k[y * w + x] > 0.12 { a += 1 } } } }
            return a / max(1, n)
        }
        return min(side(-42, -14), side(14, 42))
    }
    /// 寫回軀幹與頭的貼圖
    static func apply(_ c: Chart, _ m: inout PartMap) {
        if m.part == 0 { // 大頭貓的背脊前段較短，先往前收，才接得上後頸
            let old = m
            for y in 0..<m.h { for x in 0..<m.w {
                let (a, b) = CatAtlas.coord(0, x, y), k = 1 - CatFlank.share(abs(b)); guard a > squeeze[0].0, a < 0.66, k > 0 else { continue }
                let X = max(0, min(m.w - 1, Int((line(a, squeeze) - Coat.range(0).0) / (Coat.range(0).1 - Coat.range(0).0) * Float(m.w)))), i = y * m.w + x, j = y * m.w + X
                guard !old.guess[j] else { continue }
                for f in m.prob.indices { m.prob[f][i] = lerp(old.prob[f][i], old.prob[f][j], old.guess[i] ? 1 : k); if k > 0.5 { m.agree[f][i] = old.agree[f][j] } }
                if k > 0.5 { m.guess[i] = false; m.source[i] = old.source[j]; m.top[i] = old.top[j] }
            } }
        }
        for y in 0..<m.h { for x in 0..<m.w {
            let (a, b) = CatAtlas.coord(m.part, x, y); guard let q = place(m.part, a, b) else { continue }
            let X = Int((q.t - t0) / (t1 - t0) * Float(w)), Y = Int((q.v + v1) / (2 * v1) * Float(h)); guard X >= 0, Y >= 0, X < w, Y < h, c.seen[Y * w + X] else { continue }
            let i = y * m.w + x, j = Y * w + X, k = m.guess[i] ? 1 : q.k
            for f in m.prob.indices { m.prob[f][i] = lerp(m.prob[f][i], c.prob[f][j], k); if k > 0.5 { m.agree[f][i] = c.agree[f][j] } }
            if k > 0.5 { m.guess[i] = false; m.source[i] = c.source[j]; m.top[i] = max(m.top[i], 0.2) }
        } }
    }
    private static let nape: [(Float, Float)] = [(-60, 0.72), (-25, 0.80), (14, 0.90), (42, 1.04), (60, 1.12), (75, 1.22)]  // 後腦的上下角 → t
    /// 大頭貓的頭很大，後頸看起來比較窄：花紋往兩側放寬一點，才和真貓的比例一樣
    private static func turn(_ b: Float) -> Float { b < 0 ? -turn(-b) : line(b, [(0, 0), (62, 44), (112, 112)]) + max(0, b - 112) }
    private static func unturn(_ b: Float) -> Float { b < 0 ? -unturn(-b) : line(b, [(0, 0), (44, 62), (112, 112)]) + max(0, b - 112) }
    private static let squeeze: [(Float, Float)] = [(0.30, 0.30), (0.62, 0.82), (0.66, 0.86)]
    /// 真貓的軀幹位置 → 大頭貓（squeeze 的反向），檢查圖用
    static func along(_ u: Float, _ v: Float) -> Float { u > 0.30 && u < 0.9 ? lerp(line(u, squeeze.map { ($0.1, $0.0) }), u, CatFlank.share(abs(v))) : u }
    /// 後頸座標 → 大頭貓的位置（place 的反向），檢查圖用
    static func back(_ t: Float, _ v: Float) -> (part: Int, a: Float, b: Float)? {
        let v = unturn(v); guard t > -0.24, abs(v) < 72 else { return nil }
        if t < 0.80 { return (0, line(t, [(-0.25, 0.62), (0.38, 0.77), (0.47, 0.87), (0.50, 1.15), (0.80, 1.32)]), v) }
        let b = line(t, nape.map { ($0.1, $0.0) }); return b < 60 && abs(v) < 60 ? (1, v >= 0 ? 180 - v : -180 - v, b) : nil
    }
}
