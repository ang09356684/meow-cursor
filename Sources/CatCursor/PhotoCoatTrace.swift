import Foundation
import simd

/// 描出來的一塊
struct Patch {
    var fur: Int
    var pts: [V2]                    // 格子座標
    var area: Float
    var guess: Float                 // 推測的比例
    var sources: [Int]               // 主要來源照片
}

enum CatTrace {
    /// 把毛色圖描成一塊塊封閉輪廓，由大到小（依序疊上去就會還原）
    static func patches(_ m: PartMap, base: Int, tolerance: Float) -> [Patch] {
        let padX = m.part == 1 ? m.w / 14 : 5, padY = m.part == 1 || m.part >= 6 ? 5 : m.h / 10, W = m.w + padX * 2, H = m.h + padY * 2
        func src(_ x: Int, _ y: Int) -> Int {
            var X = x - padX, Y = y - padY
            X = m.part == 1 ? (X + m.w) % m.w : max(0, min(m.w - 1, X))
            Y = m.part == 1 || m.part >= 6 ? max(0, min(m.h - 1, Y)) : (Y + m.h) % m.h
            return Y * m.w + X
        }
        var out: [Patch] = []
        for k in 0..<m.prob.count {
            // 這種毛色減去其他毛色的最大值：0 就是邊界
            func f(_ x: Int, _ y: Int) -> Float {
                if x < 0 || y < 0 || x >= W || y >= H { return -1 }
                let i = src(x, y); var o: Float = -1; for q in 0..<m.prob.count where q != k { o = max(o, m.prob[q][i]) }
                let d = m.prob[k][i] - o; return m.label[i] == k ? max(d, 0.02) : min(d, -0.02)
            }
            for loop in loops(W, H, f) {
                var a: Float = 0; for i in 0..<loop.count { let p = loop[i], q = loop[(i + 1) % loop.count]; a += p.x * q.y - q.x * p.y }
                a *= 0.5
                guard a > 0 else { continue }  // 外框是正的；洞由裡面那種毛色自己的外框處理
                let lo = loop.reduce(loop[0]) { simd_min($0, $1) }, hi = loop.reduce(loop[0]) { simd_max($0, $1) }
                let px = Float(padX), py = Float(padY)
                if hi.x < px || hi.y < py || lo.x > px + Float(m.w) - 1 || lo.y > py + Float(m.h) - 1 { continue }
                // 底色：只有被別的顏色包住的才需要畫
                if k == base && (lo.x < 1 || lo.y < 1 || hi.x > Float(W) - 2 || hi.y > Float(H) - 2) && a > Float(W * H) * 0.02 { if touchesAll(lo, hi, W, H) { continue } }
                var g = 0, n = 0, who: [Int: Int] = [:]
                for y in stride(from: Int(lo.y), through: Int(hi.y), by: 2) { for x in stride(from: Int(lo.x), through: Int(hi.x), by: 2) where x >= 0 && y >= 0 && x < W && y < H {
                    let i = src(x, y); if m.label[i] == k { n += 1; if m.guess[i] { g += 1 } else if m.source[i] >= 0 { who[m.source[i], default: 0] += 1 } }
                } }
                let pts = simplify(loop, tolerance).map { $0 - V2(px, py) }
                if pts.count < 3 { continue }
                out.append(Patch(fur: k, pts: pts, area: a, guess: Float(g) / Float(max(1, n)), sources: who.sorted { ($0.value, $1.key) > ($1.value, $0.key) }.prefix(2).map(\.key)))
            }
        }
        out.sort { $0.area > $1.area }
        // 最底下那幾塊底色不用畫
        while let f = out.first, f.fur == base { out.removeFirst() }
        return out
    }
    private static func touchesAll(_ lo: V2, _ hi: V2, _ W: Int, _ H: Int) -> Bool { lo.x < 1 && lo.y < 1 && hi.x > Float(W) - 2 && hi.y > Float(H) - 2 }

    /// 等值線（marching squares），回傳封閉折線；裡面在行進方向的左邊
    static func loops(_ W: Int, _ H: Int, _ f: (Int, Int) -> Float) -> [[V2]] {
        // 往外多一圈負值，保證封閉
        let w = W + 2, h = H + 2; var v = [Float](repeating: -1, count: w * h)
        for y in 0..<H { for x in 0..<W { v[(y + 1) * w + x + 1] = f(x, y) } }
        // 邊的編號：水平邊 (x,y)-(x+1,y) = 2*(y*w+x)；垂直邊 (x,y)-(x,y+1) = 2*(y*w+x)+1
        var next: [Int: Int] = [:]
        func link(_ a: Int, _ b: Int) { next[a] = b }
        for y in 0..<(h - 1) { for x in 0..<(w - 1) {
            let a = v[y * w + x] > 0, b = v[y * w + x + 1] > 0, c = v[(y + 1) * w + x + 1] > 0, d = v[(y + 1) * w + x] > 0
            let B = 2 * (y * w + x), T = 2 * ((y + 1) * w + x), L = B + 1, R = 2 * (y * w + x + 1) + 1
            switch (a ? 1 : 0) | (b ? 2 : 0) | (c ? 4 : 0) | (d ? 8 : 0) {
            case 1: link(B, L)
            case 2: link(R, B)
            case 3: link(R, L)
            case 4: link(T, R)
            case 5: link(B, R); link(T, L)
            case 6: link(T, B)
            case 7: link(T, L)
            case 8: link(L, T)
            case 9: link(B, T)
            case 10: link(L, B); link(R, T)
            case 11: link(R, T)
            case 12: link(L, R)
            case 13: link(B, R)
            case 14: link(L, B)
            default: break
            }
        } }
        func pos(_ e: Int) -> V2 {
            let i = e / 2, x = i % w, y = i / w, a = v[i], b = e % 2 == 0 ? v[i + 1] : v[i + w], t = abs(a - b) < 1e-6 ? 0.5 : a / (a - b)
            return e % 2 == 0 ? V2(Float(x) + t - 1, Float(y) - 1) : V2(Float(x) - 1, Float(y) + t - 1)
        }
        var out: [[V2]] = []
        for s in next.keys.sorted() {
            guard next[s] != nil else { continue }
            var p: [V2] = [], e = s
            while let n = next.removeValue(forKey: e) { p.append(pos(e)); e = n }
            if p.count > 3 { out.append(p) }
        }
        return out
    }

    /// Douglas–Peucker（封閉）
    static func simplify(_ p: [V2], _ tol: Float) -> [V2] {
        guard p.count > 8 else { return p }
        func run(_ a: Int, _ b: Int, _ keep: inout [Bool]) {
            guard b > a + 1 else { return }
            let A = p[a], B = p[b % p.count], d = B - A, l = max(simd_length(d), 1e-6); var m: Float = 0, k = a
            for i in (a + 1)..<b { let q = p[i] - A, e = simd_length(d) < 1e-3 ? simd_length(q) : abs(d.x * q.y - d.y * q.x) / l; if e > m { m = e; k = i } }
            if m > tol { keep[k] = true; run(a, k, &keep); run(k, b, &keep) }
        }
        var keep = [Bool](repeating: false, count: p.count)
        let far = p.indices.max { simd_length_squared(p[$0] - p[0]) < simd_length_squared(p[$1] - p[0]) }!
        keep[0] = true; keep[far] = true; run(0, far, &keep); run(far, p.count, &keep)
        return p.indices.filter { keep[$0] }.map { p[$0] }
    }
}
