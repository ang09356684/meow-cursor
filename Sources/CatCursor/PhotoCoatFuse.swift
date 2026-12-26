import Foundation
import simd

/// 一個部位的毛色圖：每格是第幾種毛色
struct PartMap {
    let part: Int, w: Int, h: Int
    var label: [Int]                 // 毛色編號
    var prob: [[Float]]              // 每種毛色的比例（描邊時才會平滑）
    var guess: [Bool]                // 沒有照片看到，是推測的
    var source: [Int]                // 主要來自哪張照片（-1 沒有）
    var agree: [[UInt8]] = []        // 每種毛色有幾張照片看到
    var top: [Float] = []            // 看得最清楚的那張有多清楚
    /// 三張以上的照片一致看到：再小也是真的花紋（例如後頸的黑點）
    func sure(_ i: Int, _ k: Int) -> Bool {
        guard !agree.isEmpty else { return false }
        let n = Int(agree[k][i]), all = agree.reduce(0) { $0 + Int($1[i]) }; return n >= 3 && n * 4 >= all * 3
    }
    var wraps: Bool { part <= 5 }    // 第二個座標（頭是第一個）繞一圈
}

enum CatFuse {
    /// 逐張檢查和其他照片合起來的結果吻不吻合，不合的降權（遮擋、姿勢判錯、另一隻貓）
    static func judge(_ views: [PhotoView], _ pal: FurPalette) {
        for part in 0..<9 { for v in views { v.trust[part] = 1 } }
        for _ in 0..<3 {
            for part in 0..<9 {
                var got: [Float] = []
                for v in views {
                    let step = part == 1 ? 6 : part == 6 ? 1 : 3
                    let rest = votes(views.filter { $0 !== v }, pal, part, step)
                    let own = votes([v], pal, part, step, raw: true); var ok: Float = 0, n: Float = 0
                    for i in 0..<rest.count {
                        let r = rest[i], o = own[i], t = r.reduce(0, +), m = o.reduce(0, +); guard t > 1e-5, m > 0 else { continue }
                        // 用平衡過的分數：大片同色吻合不算什麼，少數色也要對
                        let k = o.firstIndex(of: o.max()!)!; ok += m * r[k] / t; n += m
                    }
                    got.append(n > 0.5 ? ok / n : 0.75)
                }
                for (v, g) in zip(views, got) { v.trust[part] = max(0.05, smooth(0.45, 0.92, g)) }
            }
        }
    }
    private static func votes(_ views: [PhotoView], _ pal: FurPalette, _ part: Int, _ step: Int, raw: Bool = false) -> [[Float]] {
        let (w, h) = CatAtlas.size[part]; var out: [[Float]] = []
        for j in stride(from: step / 2, to: h, by: step) { for i in stride(from: step / 2, to: w, by: step) {
            var o = [Float](repeating: 0, count: pal.furs.count); let (a, b) = CatAtlas.coord(part, i, j)
            if part != 1 || !features(a, b) { for v in views {
                let q = raw ? 1 : (part == 1 || part >= 7 ? v.headQuality : v.quality) * v.trust[part]; guard q > 0.02, let (p, k) = v.look(part, a, b) else { continue }
                let l = Int(v.label[Int(p.y) * v.photo.img.w + Int(p.x)]); if l >= 0 { o[l] += raw ? k : pow(k * q, 3) }
            } }
            out.append(o)
        } }
        return out
    }

    /// 合併所有照片
    static func merge(_ views: [PhotoView], _ pal: FurPalette, part: Int) -> PartMap {
        let (w, h) = CatAtlas.size[part], n = w * h, K = pal.furs.count
        var vote = [Float](repeating: 0, count: n * K), top = [Float](repeating: 0, count: n), src = [Int](repeating: -1, count: n)
        var agree = [[UInt8]](repeating: [UInt8](repeating: 0, count: n), count: K)
        let lock = NSLock()
        DispatchQueue.concurrentPerform(iterations: views.count) { vi in
            let v = views[vi], head = part == 1 || part >= 7, q = (head ? v.headQuality : v.quality) * v.trust[part]
            guard q > 0.02 else { return }
            let pose = (0..<w).map { v.posture(part, CatAtlas.coord(part, $0, 0).0) }, ruler = part == 1 ? CatNape.ruler(v) : nil
            var mine = [(Int, Int, Float)]()
            for j in 0..<h { for i in 0..<w {
                let (a, b) = CatAtlas.coord(part, i, j)
                guard let (p, k) = v.look(part, a, b) else { continue }
                let l = Int(v.label[Int(p.y) * v.photo.img.w + Int(p.x)]); guard l >= 0 else { continue }
                if part == 1 && CatFuse.features(a, b) { continue }
                if part == 1, abs(a) > 100, let n = ruler?(Int(p.y) * v.photo.img.w + Int(p.x)), n.t < 0.88, abs(n.v) < 95 { continue } // 這裡其實是脖子
                let m = k * q * pose[i]; mine.append((j * w + i, l, m * m * m)) // 三次方：讓拍得最清楚的那張作主，邊界才不會糊掉
            } }
            lock.lock(); for (i, l, m) in mine { vote[i * K + l] += m; if m > 2.5e-4 { agree[l][i] += 1 }; if m > top[i] { top[i] = m; src[i] = vi } }; lock.unlock()
        }
        var prob = [[Float]](repeating: [Float](repeating: 0, count: n), count: K), seen = [Bool](repeating: false, count: n)
        for i in 0..<n {
            var t: Float = 0; for k in 0..<K { t += vote[i * K + k] }
            if t > 1e-6 && top[i] > 2.5e-4 { seen[i] = true; for k in 0..<K { prob[k][i] = vote[i * K + k] / t } }
        }
        return PartMap(part: part, w: w, h: h, label: [], prob: prob, guess: seen.map { !$0 }, source: src, agree: agree, top: top)
    }

    /// 背與脖子上的孤立小斑：每張照片的位置差一點點，疊起來會互相抵消。三張以上在附近都看到，就取中間的位置放回去
    static func spots(_ views: [PhotoView], _ m: inout PartMap, _ base: Int) {
        struct Spot { var view: Int, fur: Int, at: V2, cells: [V2] }
        let w = m.w, h = m.h; var all: [Spot] = []
        for (vi, v) in views.enumerated() where v.quality * v.trust[0] > 0.1 {
            var l = [Int](repeating: -2, count: w * h)    // -2 沒看到
            for y in 0..<h { for x in 0..<w { let (a, b) = CatAtlas.coord(0, x, y); guard a > 0, a < 1.38, let (p, _) = v.look(0, a, b) else { continue }
                l[y * w + x] = Int(v.label[Int(p.y) * v.photo.img.w + Int(p.x)]) } }
            var seen = [Bool](repeating: false, count: w * h)
            for s in 0..<w * h where l[s] >= 0 && l[s] != base && !seen[s] {
                var comp = [s], n = 0, rim = 0, open = 0; seen[s] = true
                while n < comp.count {
                    let i = comp[n], x = i % w, y = i / w; n += 1
                    for (X, Y) in [(x - 1, y), (x + 1, y), (x, (y + 1) % h), (x, (y + h - 1) % h)] where X >= 0 && X < w {
                        let j = Y * w + X; if l[j] == l[s] { if !seen[j] { seen[j] = true; comp.append(j) } } else if l[j] == base { rim += 1 } else { open += 1 }
                    }
                }
                guard comp.count >= 6, comp.count < 420, rim > open else { continue }              // 大半圈是底色才算孤立
                let c0 = comp[0] / w, q = comp.map { i -> V2 in var y = i / w; if y - c0 > h / 2 { y -= h } else if c0 - y > h / 2 { y += h }; return V2(Float(i % w), Float(y)) }
                all.append(Spot(view: vi, fur: l[s], at: q.reduce(V2(0, 0), +) / Float(q.count), cells: q))
            }
        }
        func far(_ a: Spot, _ b: Spot) -> Float { var d = abs(a.at.y - b.at.y); d = min(d, Float(h) - d); return simd_length(V2((a.at.x - b.at.x) / 10, d / 13)) }
        var left = all.indices.sorted { all[$0].cells.count > all[$1].cells.count }
        while let s = left.first {
            let near = left.filter { all[$0].fur == all[s].fur && far(all[$0], all[s]) < 1 }; left.removeAll { near.contains($0) || $0 == s }
            guard Set(near.map { all[$0].view }).count >= 3 else { continue }
            let o = all[s].at, at = V2(percentile(near.map { all[$0].at.x }, 0.5), percentile(near.map { var y = all[$0].at.y; if y - o.y > Float(h) / 2 { y -= Float(h) } else if o.y - y > Float(h) / 2 { y += Float(h) }; return y }, 0.5))
            let pick = near.sorted { all[$0].cells.count < all[$1].cells.count }[near.count / 2], q = all[pick], fur = q.fur
            let cells = q.cells.map { c -> Int in let p = c - q.at + at; return ((Int(p.y.rounded()) + h * 2) % h) * w + max(0, min(w - 1, Int(p.x.rounded()))) }
            if cells.filter({ m.prob[fur][$0] > 0.5 }).count * 2 > cells.count { continue }          // 合併時已經有了
            for i in cells { for (dx, dy) in [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)] {            // 外擴一格，平滑後才不會消失
                let j = ((i / w + dy + h) % h) * w + max(0, min(w - 1, i % w + dx)); for k in m.prob.indices { m.prob[k][j] = k == fur ? 1 : 0 }
                for k in m.agree.indices { m.agree[k][j] = k == fur ? UInt8(min(250, near.count)) : 0 }; m.guess[j] = false; if m.source[j] < 0 { m.source[j] = q.view }
            } }
        }
    }

    /// 臉上不是毛的地方：眼睛、鼻頭與人中
    static func features(_ lon: Float, _ lat: Float) -> Bool {
        let a = lon * .pi / 180, b = lat * .pi / 180, y = 0.196 * cos(b) * sin(a), z = 0.196 * sin(b)
        guard cos(b) * cos(a) > 0 else { return false }
        if simd_length(V2(abs(y) - 0.092, z - 0.012) / V2(0.056, 0.060)) < 1 { return true }
        return abs(y) < 0.026 - max(0, -0.036 - z) * 0.55 && z < -0.030 && z > -0.082
    }

    /// 沒看到的地方：大片沒看到先參考身體另一側，其餘由周圍平滑內插（解拉普拉斯方程，像把顏色慢慢暈過去）
    static func fill(_ m: inout PartMap, mirror: PartMap?, hint: ((Int, Int) -> [Float]?)? = nil) {
        let w = m.w, h = m.h, K = m.prob.count, ringY = m.wraps && m.part != 1, ringX = m.part == 1
        var known = m.guess.map { !$0 }
        // 離看得到的地方多遠
        var dist = [Int](repeating: Int.max, count: w * h), queue = (0..<w * h).filter { known[$0] }, head = 0; for i in queue { dist[i] = 0 }
        while head < queue.count {
            let i = queue[head], x = i % w, y = i / w; head += 1
            for (dx, dy) in [(1, 0), (-1, 0), (0, 1), (0, -1)] {
                var X = x + dx, Y = y + dy; if ringX { X = (X + w) % w }; if ringY { Y = (Y + h) % h }
                guard X >= 0, Y >= 0, X < w, Y < h, dist[Y * w + X] == Int.max else { continue }
                dist[Y * w + X] = dist[i] + 1; queue.append(Y * w + X)
            }
        }
        let far = max(5, h / 16)
        for y in 0..<h { for x in 0..<w where dist[y * w + x] > far {
            let i = y * w + x
            if let q = mirror {
                // 軀幹與頭左右對稱；腿、耳朵：另一邊同樣的位置
                let j = m.part == 0 ? (h - 1 - y) * w + x : m.part == 1 ? y * w + (w - 1 - x) : i
                if !q.guess[j] { for k in 0..<K { m.prob[k][i] = q.prob[k][j] }; known[i] = true; continue }
            }
            if let hint, let p = hint(x, y) { for k in 0..<K { m.prob[k][i] = p[k] }; known[i] = true }
        } }
        guard known.contains(true) else { for k in 0..<K { m.prob[k] = [Float](repeating: k == 0 ? 1 : 0, count: w * h) }; return } // 完全沒線索：用最多的那種毛色
        if known.contains(false) { for k in 0..<K { m.prob[k] = blend(m.prob[k], known, w, h, m.part, ringX, ringY) } }
    }
    private static func blend(_ v: [Float], _ known: [Bool], _ w: Int, _ h: Int, _ part: Int, _ ringX: Bool, _ ringY: Bool) -> [Float] {
        var out = v
        if w > 12 && h > 12 { // 先在縮小一半的圖上解，再放大當起點
            let W = (w + 1) / 2, H = (h + 1) / 2; var s = [Float](repeating: 0, count: W * H), n = s
            for y in 0..<h { for x in 0..<w where known[y * w + x] { s[y / 2 * W + x / 2] += v[y * w + x]; n[y / 2 * W + x / 2] += 1 } }
            for i in 0..<W * H where n[i] > 0 { s[i] /= n[i] }
            let c = blend(s, n.map { $0 > 0 }, W, H, part, ringX, ringY)
            for y in 0..<h { for x in 0..<w where !known[y * w + x] { out[y * w + x] = c[y / 2 * W + x / 2] } }
        } else { let k = v.indices.filter { known[$0] }, m = k.isEmpty ? 0 : k.reduce(Float(0)) { $0 + v[$1] } / Float(k.count); for i in v.indices where !known[i] { out[i] = m } }
        for _ in 0..<60 { for y in 0..<h {
            // 頭越靠近頭頂，左右兩格越近
            let c = part == 1 ? max(0.15, cos((Float(y) + 0.5) / Float(h) * .pi - .pi / 2)) : 1, kx = 1 / (c * c)
            for x in 0..<w where !known[y * w + x] {
                let l = x > 0 ? x - 1 : ringX ? w - 1 : x, r = x < w - 1 ? x + 1 : ringX ? 0 : x
                let d = y > 0 ? (y - 1) * w + x : ringY ? (h - 1) * w + x : part == 1 ? (x + w / 2) % w : x
                let u = y < h - 1 ? (y + 1) * w + x : ringY ? x : part == 1 ? y * w + (x + w / 2) % w : y * w + x
                out[y * w + x] = (kx * (out[y * w + l] + out[y * w + r]) + out[d] + out[u]) / (2 * kx + 2)
            }
        } }
        return out
    }
    /// 某個花紋座標附近的毛色比例
    static func around(_ m: PartMap, _ u: Float, _ v: Float, _ ru: Float, _ rv: Float) -> [Float] {
        let r = Coat.range(m.part); var o = [Float](repeating: 0, count: m.prob.count), n: Float = 0
        for a in stride(from: Float(-1), through: 1, by: 0.5) { for b in stride(from: Float(-1), through: 1, by: 0.5) {
            var x = Int((u + a * ru - r.0) / (r.1 - r.0) * Float(m.w)), y = Int((v + b * rv - r.2) / (r.3 - r.2) * Float(m.h))
            x = m.part == 1 ? (x + m.w) % m.w : max(0, min(m.w - 1, x)); y = m.part == 1 ? max(0, min(m.h - 1, y)) : (y + m.h) % m.h
            for k in o.indices { o[k] += m.prob[k][y * m.w + x] }; n += 1
        } }
        return o.map { $0 / n }
    }

    /// 大頭貓胸前正面整片擠在 u 1.0 附近，真貓那裡被兩條前腿包住：兩側改用腿根正面的顏色，中央用上方胸口的顏色
    static func chest(_ trunk: inout PartMap, _ legs: [PartMap]) {
        let old = trunk
        func cell(_ m: PartMap, _ u: Float, _ v: Float) -> Int {
            let r = Coat.range(m.part); return max(0, min(m.h - 1, Int((v - r.2) / (r.3 - r.2) * Float(m.h)))) * m.w + max(0, min(m.w - 1, Int((u - r.0) / (r.1 - r.0) * Float(m.w))))
        }
        for y in 0..<trunk.h { for x in 0..<trunk.w {
            let (u, v) = CatAtlas.coord(0, x, y), a = abs(v), t = smooth(0.92, 0.97, u) * (1 - smooth(1.08, 1.15, u)) * smooth(85, 105, a); guard t > 0 else { continue }
            let leg = legs[v > 0 ? 0 : 1], l = cell(leg, 0.10, 60 + (a - 85) * 0.8), c = cell(old, 1.15, v), mid = leg.guess[l] ? 1 : smooth(130, 150, a)
            if old.guess[c] && mid > 0.5 { continue }
            for k in trunk.prob.indices { let to = lerp(leg.prob[k][l], old.prob[k][c], mid); trunk.prob[k][y * trunk.w + x] = lerp(trunk.prob[k][y * trunk.w + x], to, t) }
        } }
    }

    /// 去掉比筆尖還細的長條（部位交界的縫、反光），形態學的開運算
    static func thin(_ m: inout PartMap, _ r: Int) {
        let w = m.w, h = m.h, K = m.prob.count, ringY = m.wraps && m.part != 1, ringX = m.part == 1; guard h > 12 else { return }
        var disk: [(Int, Int)] = []; for y in -r...r { for x in -r...r where x * x + y * y <= r * r + 1 { disk.append((x, y)) } }
        func idx(_ x: Int, _ y: Int) -> Int {
            let X = ringX ? (x + w) % w : max(0, min(w - 1, x)), Y = ringY ? (y + h) % h : max(0, min(h - 1, y)); return Y * w + X
        }
        let old = m.label; var kept = [Bool](repeating: false, count: w * h)
        for y in 0..<h { for x in 0..<w { let k = old[y * w + x]; if disk.allSatisfy({ old[idx(x + $0.0, y + $0.1)] == k }) { for q in disk { kept[idx(x + q.0, y + q.1)] = true } } } }
        for y in 0..<h { for x in 0..<w where !kept[y * w + x] {
            let i = y * w + x; if m.sure(i, old[i]) { continue }; if m.part == 1 { let (lon, lat) = CatAtlas.coord(1, x, y); if abs(lon) < 40 && lat > -35 && lat < 30 { continue } } // 臉中間的細節要留
            var n = [Int](repeating: 0, count: K); for q in disk { let j = idx(x + q.0, y + q.1); if kept[j] { n[old[j]] += 1 } }
            if let to = n.indices.max(by: { n[$0] < n[$1] }), n[to] > 0, to != old[i] { m.label[i] = to; let t = m.prob[old[i]][i]; m.prob[old[i]][i] = min(t, m.prob[to][i]); m.prob[to][i] = max(t, 0.51) }
        } }
    }

    /// 平滑後定出每格毛色，並清掉太小的雜點
    static func settle(_ m: inout PartMap, sigma: Float, minArea: Float) {
        let w = m.w, h = m.h, K = m.prob.count, r = max(1, Int(sigma * 2.5))
        let ker = (-r...r).map { exp(-Float($0 * $0) / (2 * sigma * sigma)) }, sum = ker.reduce(0, +)
        let ringY = m.part != 1 && m.part < 6, ringX = m.part == 1
        for k in 0..<K {
            var a = m.prob[k], b = a
            for y in 0..<h { for x in 0..<w { var s: Float = 0; for d in -r...r { let q = ringX ? (x + d + w) % w : max(0, min(w - 1, x + d)); s += a[y * w + q] * ker[d + r] }; b[y * w + x] = s / sum } }
            for y in 0..<h { for x in 0..<w { var s: Float = 0; for d in -r...r { let q = ringY ? (y + d + h * 2) % h : max(0, min(h - 1, y + d)); s += b[q * w + x] * ker[d + r] }; a[y * w + x] = s / sum } }
            m.prob[k] = a
        }
        m.label = (0..<w * h).map { i in (0..<K).max { m.prob[$0][i] < m.prob[$1][i] }! }
        thin(&m, m.part == 1 ? 2 : 3)
        // 小雜點併入旁邊
        var seen = [Bool](repeating: false, count: w * h)
        for s in 0..<w * h where !seen[s] {
            let c = m.label[s]; var comp = [s], head = 0, border: [Int: Int] = [:]; seen[s] = true
            while head < comp.count {
                let i = comp[head]; head += 1; let x = i % w, y = i / w
                for (dx, dy) in [(1, 0), (-1, 0), (0, 1), (0, -1)] {
                    var X = x + dx, Y = y + dy
                    if ringX { X = (X + w) % w }; if ringY { Y = (Y + h) % h }
                    guard X >= 0, Y >= 0, X < w, Y < h else { continue }
                    let j = Y * w + X
                    if m.label[j] == c { if !seen[j] { seen[j] = true; comp.append(j) } } else { border[m.label[j], default: 0] += 1 }
                }
            }
            // 只有一張照片看到的小塊，多半是反光或對位誤差；兩張以上都看到就留著
            var ok: Float = 0, clear: Float = 0, area: Float = 0
            for i in comp { ok += Float(m.agree[c][i]); clear += m.guess[i] ? 0 : m.top[i]; area += m.part == 1 ? cos(CatAtlas.coord(1, 0, i / w).1 * .pi / 180) : 1 }
            ok /= Float(comp.count); clear /= Float(comp.count)
            if area > 12, comp.filter({ m.sure($0, c) }).count * 2 > comp.count { continue }
            if area < minArea * (clear < 0.12 ? 12 : ok < 1.8 ? 4 : 1), let to = border.max(by: { ($0.value, $1.key) < ($1.value, $0.key) })?.key {
                for i in comp { m.label[i] = to; let t = m.prob[c][i]; m.prob[c][i] = m.prob[to][i]; m.prob[to][i] = max(t, 0.51) }
            }
        }
    }
}
