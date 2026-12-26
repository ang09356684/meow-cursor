import Foundation
import simd

/// 照片上一個像素對應到貓身上的哪裡
struct SkinHit {
    var part: Int8 = -1              // -1 沒有；0 軀幹、1 頭、2–5 腿、6 尾巴、7/8 左右耳
    var inner = false                // 耳朵內側
    var u: Float = 0, v: Float = 0   // 花紋座標（頭是真實比例的左右角、上下角）
    var face: Float = 0              // 正對鏡頭的程度 0...1
    var q = V3(0, 0, 0)              // 頭：頭座標（單位兩眼距離，原點在兩眼中間）
    var u2: Float = -9, v2: Float = 0 // 腿根附近同時算出的軀幹座標
    var z: Float = -1e9
}

enum CatSurface {
    /// 每個像素打到骨架的哪裡。rect 是要算的範圍（照片像素，y 往下），step 是每格幾個像素
    static func map(_ f: CatFit, origin: V2, step: Float, w: Int, h: Int) -> [SkinHit] {
        let body = f.body, S = body.s
        var out = [SkinHit](repeating: SkinHit(), count: w * h)
        let trunk = Array(body.bones.prefix(3))
        func torso(_ p: V3) -> (Float, Float) {
            var best: (Float, Float, Float) = (1e9, 0, 0)
            for b in trunk {
                let ba = b.b - b.a, h = clamp01(simd_dot(p - b.a, ba) / simd_length_squared(ba)), c = b.a + ba * h, d = simd_length(p - c) - lerp(b.ra, b.rb, h)
                if d < best.0 { let (u, v) = angles(b, h, p - c); best = (d, u, v) }
            }
            return body.skin(best.1, best.2)
        }
        /// 膠囊上的花紋座標
        func angles(_ b: Bone, _ h: Float, _ n: V3) -> (Float, Float) {
            let left = b.fa.columns.1 * (1 - h) + b.fb.columns.1 * h, up = b.fa.columns.2 * (1 - h) + b.fb.columns.2 * h
            if b.part == 0 { return (b.u0 + (b.u1 - b.u0) * h, atan2(simd_dot(n, left), simd_dot(n, up)) * 180 / .pi) }
            if b.part == 6 { return (b.u0 + (b.u1 - b.u0) * h, 0) }
            // 腿：0 外側、90 前、-90 後、180 內側
            return (b.u0 + (b.u1 - b.u0) * h, atan2(simd_dot(n, b.fa.columns.0), simd_dot(n, b.fa.columns.1)) * 180 / .pi)
        }
        func each(_ lo: V2, _ hi: V2, _ body: (Int, V2) -> Void) {
            // lo/hi：y 往上的座標
            let x0 = max(0, pixel((lo.x - origin.x) / step)), x1 = min(w - 1, pixel((hi.x - origin.x) / step) + 1)
            let y0 = max(0, pixel((-hi.y - origin.y) / step)), y1 = min(h - 1, pixel((-lo.y - origin.y) / step) + 1)
            guard x0 <= x1, y0 <= y1 else { return }
            for y in y0...y1 { for x in x0...x1 { body(y * w + x, V2(origin.x + (Float(x) + 0.5) * step, -(origin.y + (Float(y) + 0.5) * step))) } }
        }
        func xy(_ v: V3) -> V2 { V2(v.x, v.y) }
        if f.hasBody { for b in body.bones {
            let r = max(b.ra, b.rb), a = xy(b.a), c = xy(b.b), n = 10
            each(simd_min(a, c) - r, simd_max(a, c) + r) { i, p in
                var bz: Float = -1e9, bh: Float = 0
                for k in 0...n {
                    let t = Float(k) / Float(n), o = b.a + (b.b - b.a) * t, rr = b.ra + (b.rb - b.ra) * t, d2 = simd_length_squared(p - xy(o))
                    if d2 < rr * rr { let z = o.z + sqrt(rr * rr - d2); if z > bz { bz = z; bh = t } }
                }
                guard bz > out[i].z else { return }
                let P = V3(p.x, p.y, bz), o = b.a + (b.b - b.a) * bh, nn = P - o
                var (u, v) = angles(b, bh, nn)
                if b.part == 0 { (u, v) = body.skin(u, v) }
                var s = SkinHit(part: Int8(b.part), u: u, v: v, face: nn.z / max(simd_length(nn), 1e-3), z: bz)
                if b.part >= 2 && b.part <= 5 && u < 0.36 { let t = torso(P); s.u2 = t.0; s.v2 = t.1 }
                out[i] = s
            }
        } }
        let Hi = body.head.transpose
        for (c, r) in CatBody.headBalls {
            let o = body.headPoint(c), R = r * body.hs
            each(xy(o) - R, xy(o) + R) { i, p in
                let d2 = simd_length_squared(p - xy(o)); guard d2 < R * R else { return }
                let z = o.z + sqrt(R * R - d2); guard z > out[i].z else { return }
                let P = V3(p.x, p.y, z), q = Hi * (P - body.eyes) / body.hs, d = simd_normalize(q - CatPose.skull)
                out[i] = SkinHit(part: 1, u: atan2(d.y, d.x) * 180 / .pi, v: asin(d.z) * 180 / .pi, face: (P - o).z / R, q: q, z: z)
            }
        }
        // 耳朵：平面三角形。座標算法和 Shader 一致
        for s in 0..<2 {
            let A = body.ear(s, CatBody.earIn), B = body.ear(s, CatBody.earOut), T = body.ear(s, CatBody.earTip), mid = (A + B) * 0.5
            let ab = simd_normalize(B - A), nr = simd_normalize(simd_cross(B - A, T - A)) * (s == 0 ? 1 : -1)
            var ht = simd_normalize(simd_cross(nr, ab)); if simd_dot(ht, T - mid) < 0 { ht = -ht }
            guard abs(nr.z) > 0.12 else { continue }
            let lo = simd_min(simd_min(xy(A), xy(B)), xy(T)), hi = simd_max(simd_max(xy(A), xy(B)), xy(T)), e = 0.25 * S
            each(lo - e, hi + e) { i, p in
                let z = A.z - simd_dot(xy(nr), p - xy(A)) / nr.z, P = V3(p.x, p.y, z)
                guard z + 0.15 * S > out[i].z else { return }
                let raw = simd_dot(P - mid, ht) / simd_dot(T - mid, ht); guard raw < 1.03 else { return }; if raw <= 0 { if raw > -0.18, out[i].part == 1, nr.z > 0 { out[i].inner = true }; return }
                let eu = clamp01(raw), ctr = simd_dot(T - mid, ab) * eu
                let wd = (simd_dot(P - mid, ab) - ctr) / (simd_length(B - A) * 0.5 * (1 - eu) + 0.08 * S)
                // 耳朵周圍一圈的頭部像素常混到耳朵的粉紅與白毛，標成「耳邊」不採用
                guard abs(wd) < 1.05 else { if abs(wd) < 1.45, out[i].part == 1 { out[i].inner = true }; return }
                out[i] = SkinHit(part: Int8(7 + s), inner: nr.z > 0, u: eu, v: wd, face: abs(nr.z), z: z)
            }
        }
        return out
    }
}
