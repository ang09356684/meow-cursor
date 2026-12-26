import Foundation
import simd

/// 左右側身：每張照片單獨看花紋都很清楚，但骨架前後會差一點，直接疊會糊掉。
/// 每側挑拍得最完整的一張當主圖，其他張移到和它吻合再合併，最後用所有照片的中位數決定前後位置
enum CatFlank {
    static let w = 94, h = 60, u0: Float = -0.1, u1: Float = 1.153, v1: Float = 180
    struct Sheet { var view: Int, fur: [Int], k: [Float], q: Float, cover: Float; var du: Float = 0, dv: Float = 0, su: Float = 1, fit: Float = 1 }
    /// 一側的對位結果：照片上的 (u, v) → 共同位置
    struct Shift { var du: Float, dv: Float, su: Float; func to(_ u: Float, _ v: Float) -> (Float, Float) { ((u - 0.45) * su + 0.45 + du, v + dv) } }

    private static func sheets(_ views: [PhotoView], _ side: Float) -> [Sheet] {
        var out: [Sheet?] = views.map { _ in nil }; let lock = NSLock()
        DispatchQueue.concurrentPerform(iterations: views.count) { n in
            let v = views[n], q = v.quality * v.trust[0]; guard v.fit.hasBody, q > 0.08 else { return }
            var fur = [Int](repeating: -1, count: w * h), k = [Float](repeating: 0, count: w * h), c: Float = 0, m: Float = 0
            for y in 0..<h { for x in 0..<w {
                let u = lerp(u0, u1, (Float(x) + 0.5) / Float(w)), a = (Float(y) + 0.5) / Float(h) * v1, inside = u > 0 && u < 0.92 && a > 35 && a < 115; if inside { m += 1 }
                guard let (p, s) = v.look(0, u, a * side) else { continue }
                let l = Int(v.label[Int(p.y) * v.photo.img.w + Int(p.x)]); guard l >= 0 else { continue }
                fur[y * w + x] = l; k[y * w + x] = s * v.posture(0, u); if inside { c += min(1, s / 0.4) }
            } }
            guard c / m > 0.25 else { return }
            lock.lock(); out[n] = Sheet(view: n, fur: fur, k: k, q: q, cover: c / m); lock.unlock()
        }
        return out.compactMap { $0 }
    }
    private static func each(_ s: Sheet, _ t: Shift, _ side: Float, _ f: (Int, Int, Float) -> Void) {
        for x in 0..<w { let u = t.to(lerp(u0, u1, (Float(x) + 0.5) / Float(w)), 0).0, X = Int(((u - u0) / (u1 - u0) * Float(w)).rounded(.down)); guard X >= 0, X < w else { continue }
            let b = t.dv / v1 * Float(h)
            for y in 0..<h where s.fur[y * w + x] >= 0 { let Y = Int((Float(y) + 0.5 + b).rounded(.down)); if Y >= 0 && Y < h { f(Y * w + X, s.fur[y * w + x], s.k[y * w + x]) } } }
    }
    private static func sum(_ s: [Sheet], _ K: Int, _ side: Float, _ power: Float) -> [[Float]] {
        var o = [[Float]](repeating: [Float](repeating: 0, count: w * h), count: K)
        for q in s { each(q, Shift(du: q.du, dv: q.dv, su: q.su), side) { i, l, k in o[l][i] += pow(k * q.q, power) } }
        // 位移後會有空格，用左右鄰居補
        for k in 0..<K { let a = o[k]; for y in 0..<h { for x in 1..<w - 1 { o[k][y * w + x] = a[y * w + x] * 0.5 + (a[y * w + x - 1] + a[y * w + x + 1]) * 0.25 } } }
        for k in 0..<K { let a = o[k]; for y in 1..<h - 1 { for x in 0..<w { o[k][y * w + x] = a[y * w + x] * 0.5 + (a[(y - 1) * w + x] + a[(y + 1) * w + x]) * 0.25 } } }
        return o
    }

    /// 合併一側，直接寫回軀幹貼圖
    static func run(_ views: [PhotoView], _ m: inout PartMap, _ side: Float) {
        let K = m.prob.count; var s = sheets(views, side)
        guard let lead = s.indices.max(by: { s[$0].cover * s[$0].q < s[$1].cover * s[$1].q }) else { return }
        s.swapAt(0, lead)
        for round in 0..<3 {
            let now = s; var next = s; let lock = NSLock(), base = sum([now[0]], K, side, 1)
            DispatchQueue.concurrentPerform(iterations: s.count - 1) { n in
                let i = n + 1, me = now[i]; var ref = base
                if round > 0 { let more = sum(now.indices.filter { $0 != i && $0 != 0 && now[$0].fit > 0.7 }.map { now[$0] }, K, side, 1); for k in 0..<K { for c in 0..<w * h { ref[k][c] = ref[k][c] * 2 + more[k][c] } } }
                var tot = [Float](repeating: 0, count: w * h), amount = [Float](repeating: 1e-3, count: K)
                for k in 0..<K { for c in 0..<w * h { tot[c] += ref[k][c] } }
                for c in 0..<w * h where me.fur[c] >= 0 { amount[me.fur[c]] += me.k[c] }
                let all = amount.reduce(0, +), gain = amount.map { 1 / max($0, all * 0.15) }
                var best: (e: Float, t: Shift, fit: Float) = (-1e9, Shift(du: 0, dv: 0, su: 1), 0)
                for su: Float in [0.85, 1, 1.15] { for a in -8...8 { for b in -5...5 {
                    let t = Shift(du: Float(a) * 0.0267, dv: Float(b) * 6, su: su); var e: Float = 0, ok: Float = 0, n: Float = 1e-3
                    each(me, t, side) { c, l, k in let g = k * gain[l]; if tot[c] > 0.01 { let p = ref[l][c] / tot[c]; ok += g * p; n += g; e += g * log(0.08 + p) } else { e += g * log(0.5) } }
                    e -= 0.05 * (t.du * t.du / 0.01 + t.dv * t.dv / 400 + log(su) * log(su) / 0.0225)
                    if e > best.e { best = (e, t, ok / n) }
                } } }
                lock.lock(); next[i].du = best.t.du; next[i].dv = best.t.dv; next[i].su = best.t.su; next[i].fit = best.fit; lock.unlock()
            }
            s = next
        }
        s = s.enumerated().filter { $0.offset == 0 || $0.element.fit > 0.7 }.map { $0.element }
        // 主圖不一定擺得最準：把大家的位移取中位數扣掉
        let mu = percentile(s.map(\.du), 0.5), mv = percentile(s.map(\.dv), 0.5)
        for i in s.indices { s[i].du -= mu; s[i].dv -= mv; views[s[i].view].flank[side > 0 ? 0 : 1] = Shift(du: s[i].du, dv: s[i].dv, su: s[i].su) }
        var vote = sum(s, K, side, 3); let first = sum([s[0]], K, side, 3), old = m; for k in 0..<K { for c in 0..<w * h { vote[k][c] += first[k][c] * 24 } }
        for y in 0..<m.h { for x in 0..<m.w {
            let (u, a) = CatAtlas.coord(0, x, y), b = a * side; guard b > 0 else { continue }
            let i = y * m.w + x, k = smooth(12, 38, b) * (1 - smooth(140, 165, b)) * (1 - smooth(1.0, 1.2, u)); guard k > 0 else { continue }
            let X = (warp(u, b) - u0) / (u1 - u0) * Float(w) - 0.5, Y = b / v1 * Float(h) - 0.5
            var o = [Float](repeating: 0, count: K), t: Float = 0
            for (dx, dy) in [(0, 0), (1, 0), (0, 1), (1, 1)] {
                let p = Int(X.rounded(.down)) + dx, r = Int(Y.rounded(.down)) + dy; guard p >= 0, r >= 0, p < w, r < h else { continue }
                let g = (1 - abs(X - Float(p))) * (1 - abs(Y - Float(r))); for f in 0..<K { let q = vote[f][r * w + p] * g; o[f] += q; t += q }
            }
            guard t > 1e-7 else { continue }
            for f in 0..<K { m.prob[f][i] = lerp(old.guess[i] ? o[f] / t : old.prob[f][i], o[f] / t, k) }
            if k > 0.5 { m.guess[i] = false; if m.source[i] < 0 { m.source[i] = s[0].view }; m.top[i] = max(m.top[i], 0.15); for f in 0..<K { m.agree[f][i] = max(m.agree[f][i], o[f] / t > 0.6 ? 3 : 0) } }
        } }
    }
    /// 大頭貓的大腿比真貓靠前很多、脖子又往上折，看得到的側身比較短：花紋往中間壓（左邊是大頭貓的 u，右邊是真貓的）
    private static let hip: [(Float, Float)] = [(-0.1, -0.1), (0.16, -0.07), (0.27, 0.0), (0.37, 0.18), (0.55, 0.60), (0.68, 0.90), (0.77, 1.09), (1.1, 1.153)]
    private static func bend(_ u: Float, _ k: [(Float, Float)]) -> Float {
        var r = u; for i in 1..<k.count where u <= k[i].0 || i == k.count - 1 { r = lerp(k[i - 1].1, k[i].1, (u - k[i - 1].0) / (k[i].0 - k[i - 1].0)); break }
        return r
    }
    private static let real = hip.map { ($0.1, $0.0) }
    /// 靠近背脊的地方不動，避免左右兩側接不起來
    static func share(_ b: Float) -> Float { smooth(12, 38, b) }
    /// 大頭貓 → 真貓
    static func warp(_ u: Float, _ b: Float) -> Float { lerp(u, bend(u, hip), share(b)) }
    /// 照片量到的位置 → 大頭貓（檢查圖用）
    static func place(_ v: PhotoView, _ u: Float, _ a: Float) -> (Float, Float) {
        let b = abs(a), k = share(b); guard k > 0, u < 0.95 else { return (u, a) }
        let q = (v.flank[a > 0 ? 0 : 1] ?? Shift(du: 0, dv: 0, su: 1)).to(u, b); return (lerp(u, bend(q.0, real), k), lerp(b, q.1, k) * (a > 0 ? 1 : -1))
    }
    /// 大頭貓 → 照片量到的位置（虎斑用）
    static func back(_ v: PhotoView, _ u: Float, _ a: Float) -> (Float, Float) {
        let b = abs(a), k = share(b); guard k > 0, u < 0.95 else { return (u, a) }
        let t = v.flank[a > 0 ? 0 : 1] ?? Shift(du: 0, dv: 0, su: 1), q = (bend(u, hip) - 0.45 - t.du) / t.su + 0.45
        return (lerp(u, q, k), lerp(b, b - t.dv, k) * (a > 0 ? 1 : -1))
    }
}
