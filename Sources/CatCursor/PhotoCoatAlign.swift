import Foundation
import simd

/// 身體花紋的粗略貼圖（軀幹、四條腿、尾巴），用來讓各張照片互相對齊
struct SkinTarget {
    static let w = [64, 0, 24, 24, 24, 24, 24], h = [60, 0, 24, 24, 24, 24, 1]
    static let start: [Int] = { var o = [0]; for i in 0..<7 { o.append(o[i] + w[i] * h[i]) }; return o }()
    var c: [V3], k: [Float]          // 顏色總和、權重總和
    init() { c = [V3](repeating: .zero, count: SkinTarget.start[7]); k = [Float](repeating: 0, count: SkinTarget.start[7]) }

    static func each(_ body: (Int, Int, Float, Float) -> Void) {
        for p in 0..<7 where p != 1 { let r = Coat.range(p); for j in 0..<h[p] { for i in 0..<w[p] {
            body(start[p] + j * w[p] + i, p, lerp(r.0, r.1, (Float(i) + 0.5) / Float(w[p])), h[p] == 1 ? 0 : lerp(r.2, r.3, (Float(j) + 0.5) / Float(h[p])))
        } } }
    }
    /// 內插取樣；回傳（顏色，可信度 0...1）
    func sample(_ p: Int, _ u: Float, _ v: Float) -> (V3, Float)? {
        let r = Coat.range(p), W = SkinTarget.w[p], H = SkinTarget.h[p]
        let x = max(0, min(Float(W) - 1.001, (u - r.0) / (r.1 - r.0) * Float(W) - 0.5)), y = H == 1 ? 0 : (v - r.2) / (r.3 - r.2) * Float(H) - 0.5
        let i = Int(x), jf = floor(y), fx = x - Float(i), fy = H == 1 ? 0 : y - jf, j = Int(jf)
        var s = V3(0, 0, 0), n: Float = 0
        for (dj, wy) in [(0, 1 - fy), (1, fy)] { for (di, wx) in [(0, 1 - fx), (1, fx)] {
            let q = SkinTarget.start[p] + ((j + dj + H * 2) % H) * W + min(W - 1, i + di), m = wx * wy; s += c[q] * m; n += k[q] * m
        } }
        return n < 0.02 ? nil : (s / n, min(1, n * 1.5))
    }
    /// 模糊一點，微調時才有方向可以走
    func blurred(_ times: Int) -> SkinTarget {
        var o = self
        for _ in 0..<times { for p in 0..<7 where p != 1 && SkinTarget.h[p] > 1 {
            let W = SkinTarget.w[p], H = SkinTarget.h[p], s = SkinTarget.start[p], a = o
            for j in 0..<H { for i in 0..<W {
                var q = V3(0, 0, 0), n: Float = 0
                for dj in -1...1 { for di in -1...1 { let t = s + ((j + dj + H) % H) * W + max(0, min(W - 1, i + di)), m: Float = (dj == 0 ? 2 : 1) * (di == 0 ? 2 : 1) / 16; q += a.c[t] * m; n += a.k[t] * m } }
                o.c[s + j * W + i] = q; o.k[s + j * W + i] = n
            } }
        } }
        return o
    }
    static func + (a: SkinTarget, b: SkinTarget) -> SkinTarget { var o = a; for i in 0..<o.c.count { o.c[i] += b.c[i]; o.k[i] += b.k[i] }; return o }
    static func - (a: SkinTarget, b: SkinTarget) -> SkinTarget { var o = a; for i in 0..<o.c.count { o.c[i] -= b.c[i]; o.k[i] = max(0, o.k[i] - b.k[i]) }; return o }
}

enum CatAlign {
    /// 這張照片看到的花紋
    static func seen(_ v: PhotoView, _ pal: FurPalette) -> SkinTarget {
        var t = SkinTarget(); let w = v.photo.img.w
        SkinTarget.each { i, p, a, b in
            guard let (q, k) = v.look(p, a, b) else { return }
            let l = Int(v.label[Int(q.y) * w + Int(q.x)]); guard l >= 0 else { return }
            let m = k * v.quality; t.c[i] = pal.feature(l) * m; t.k[i] = m
        }
        return t
    }
    /// 肚子通常比背淺色：回傳 -1...1，越大越合理
    static func lightBelly(_ t: SkinTarget) -> Float {
        var sx: Float = 0, sy: Float = 0, sxx: Float = 0, syy: Float = 0, sxy: Float = 0, n: Float = 0
        SkinTarget.each { i, p, u, v in
            guard p == 0, u < 1, t.k[i] > 0 else { return }
            let w = t.k[i], x = -cos(v * .pi / 180), y = t.c[i].x / t.k[i]
            n += w; sx += w * x; sy += w * y; sxx += w * x * x; syy += w * y * y; sxy += w * x * y
        }
        guard n > 1 else { return 0 }
        let d = sqrt(max(1e-6, (sxx / n - sx / n * sx / n) * (syy / n - sy / n * sy / n))); return (sxy / n - sx / n * sy / n) / d
    }

    /// 兩張照片的花紋有多一致：重疊的部分減去碰巧會一樣的比例；沒有重疊就是 0
    static func agree(_ a: SkinTarget, _ b: SkinTarget, _ chance: Float) -> Float {
        var same: Float = 0, n: Float = 0, ka: Float = 0, kb: Float = 0
        for i in 0..<a.k.count {
            let x = a.k[i], y = b.k[i]; ka += x; kb += y; guard x > 0, y > 0 else { continue }
            let m = min(x, y), d = simd_length(a.c[i] / x - b.c[i] / y); n += m; same += m * max(0, 1 - d)
        }
        guard n > 0, min(ka, kb) > 0 else { return 0 }
        return (same / n - chance) / max(0.1, 1 - chance) * min(1, 1.6 * n / min(ka, kb))
    }

    /// 決定每張照片的姿勢。前後翻面單看一張分不出來，所以把所有照片的所有候選一起比，找花紋彼此最一致的組合，再微調
    static func run(_ views: [PhotoView], _ pal: FurPalette, rounds: Int = 5) {
        let body = views.filter { $0.fit.hasBody }; guard !body.isEmpty else { return }
        let N = body.count
        for v in body {
            let w = v.photo.img.w, on = stride(from: 0, to: v.hits.count, by: 1).filter { v.photo.mask[$0] > 0.9 && v.hits[$0].part >= 0 && v.hits[$0].part != 1 && v.hits[$0].part < 7 && v.label[$0] >= 0 }
            let n = min(220, on.count)
            v.fitter.samples = (0..<n).map { let i = on[($0 * on.count + on.count / 2) / max(1, n)]; return (V2(Float(i % w), -Float(i / w)), pal.feature(Int(v.label[i]))) }
        }
        let chance = pal.furs.reduce(Float(0)) { $0 + $1.share * $1.share }
        var options = body.map { $0.fit.options.map(\.0) }
        for pass in 0..<3 {
            // 每個候選各自看到的花紋與合理程度
            var skins: [[SkinTarget]] = [], cost: [[Float]] = []
            for (i, v) in body.enumerated() {
                var a: [SkinTarget] = [], c: [Float] = []
                for p in options[i] {
                    v.fit = v.fitter.finished(v.fit, pose: p); let t = seen(v, pal); a.append(t.blurred(1))
                    c.append(v.fitter.shapeCost(p) + 5 * v.fitter.hiddenCost(p) - 7 * lightBelly(t))
                }
                skins.append(a); cost.append(c)
            }
            var pair = [[[[Float]]]](repeating: [], count: N); let lock = NSLock()
            DispatchQueue.concurrentPerform(iterations: N) { i in
                let row = (0..<N).map { j in j <= i ? [] : skins[i].map { a in skins[j].map { agree(a, $0, chance) } } }
                lock.lock(); pair[i] = row; lock.unlock()
            }
            func link(_ i: Int, _ a: Int, _ j: Int, _ b: Int) -> Float { i < j ? pair[i][j][a][b] : pair[j][i][b][a] }
            // 從很多種起點開始，每次換一張照片的選擇，直到不能更好
            let gain: Float = 70 / Float(max(4, N - 1)) * (N < 4 ? 0.7 : 1)
            var best: (Float, [Int])?, seed: UInt64 = 7
            func dice(_ n: Int) -> Int { seed = seed &* 6364136223846793005 &+ 1442695040888963407; return Int((seed >> 33) % UInt64(n)) }
            for run in 0..<300 {
                var pick = (0..<N).map { i in run == 0 ? cost[i].indices.min { cost[i][$0] < cost[i][$1] }! : dice(options[i].count) }
                for _ in 0..<20 {
                    var moved = false
                    for i in 0..<N {
                        let sc = options[i].indices.map { a in cost[i][a] - gain * (0..<N).reduce(Float(0)) { $1 == i ? $0 : $0 + link(i, a, $1, pick[$1]) } }
                        let k = sc.indices.min { sc[$0] < sc[$1] }!; if k != pick[i] && sc[k] < sc[pick[i]] - 1e-4 { pick[i] = k; moved = true }
                    }
                    if !moved { break }
                }
                var e: Float = 0; for i in 0..<N { e += cost[i][pick[i]]; for j in 0..<i { e -= gain * link(i, pick[i], j, pick[j]) } }
                if best == nil || e < best!.0 { best = (e, pick) }
            }
            for (i, v) in body.enumerated() { v.fit = v.fitter.finished(v.fit, pose: options[i][best!.1[i]]) }
            guard pass < 2 else { break }
            // 每個候選都朝目前的共同花紋微調一次，再重新選，才公平
            let own = body.map { seen($0, pal) }, all = own.dropFirst().reduce(own[0], +)
            var next = options
            DispatchQueue.concurrentPerform(iterations: N) { i in
                let v = body[i]; v.fitter.target = (all - own[i]).blurred(3 - pass)
                let o = v.fit.options.map { v.fitter.refine($0.0, iterations: 10).0 }; lock.lock(); next[i] = o; lock.unlock()
            }
            options = next
        }
        for r in 0..<rounds - 2 {
            let own = body.map { seen($0, pal) }, all = own.dropFirst().reduce(own[0], +)
            var next: [CatPose?] = body.map { _ in nil }; let lock = NSLock()
            DispatchQueue.concurrentPerform(iterations: N) { i in
                let v = body[i]; v.fitter.target = (all - own[i]).blurred(max(1, 2 - r))
                let q = v.fitter.refine(v.fit.pose, iterations: 15).0; lock.lock(); next[i] = q; lock.unlock()
            }
            for (i, v) in body.enumerated() { v.fit = v.fitter.finished(v.fit, pose: next[i]!) }
        }
    }
}
