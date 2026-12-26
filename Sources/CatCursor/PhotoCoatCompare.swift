import AppKit
import simd

/// 畫好的花紋貼圖，可以查任何一點的顏色
struct CoatPixels {
    let coat: Coat
    private var px: [[UInt8]] = []
    init(_ c: Coat) {
        coat = c; let n = Coat.texSize
        for p in 0..<9 { let x = c.paint(p); withExtendedLifetime(x) { px.append(x.data.map { Array(UnsafeBufferPointer(start: $0.assumingMemoryBound(to: UInt8.self), count: n * n * 4)) } ?? [UInt8](repeating: 0, count: n * n * 4)) } }
    }
    func at(_ part: Int, _ u: Float, _ v: Float) -> V3 {
        let r = Coat.range(part), n = Coat.texSize, x = max(0, min(n - 1, Int((u - r.0) / (r.1 - r.0) * Float(n)))), y = max(0, min(n - 1, n - 1 - Int((v - r.2) / (r.3 - r.2) * Float(n)))), i = (y * n + x) * 4
        return V3(Float(px[part][i]), Float(px[part][i + 1]), Float(px[part][i + 2])) / 255
    }
}

/// 真實貓頭的方向 → 大頭貓的花紋座標（CatAtlas.headPoint 的反查表）
enum HeadBack {
    static let w = 360, h = 180
    static let table: [V2] = {
        var t = [V2](repeating: V2(999, 0), count: w * h)
        for j in 0..<540 { for i in 0..<1080 {
            let lon = (Float(i) + 0.5) / 3 - 180, lat = (Float(j) + 0.5) / 3 - 90, d = simd_normalize(CatAtlas.headPoint(lon, lat) - CatPose.skull)
            let x = Int(atan2(d.y, d.x) * 180 / .pi + 180), y = Int(asin(max(-1, min(1, d.z))) * 180 / .pi + 90)
            t[max(0, min(h - 1, y)) * w + max(0, min(w - 1, x))] = V2(lon, lat)
        } }
        for _ in 0..<12 { let s = t; for y in 0..<h { for x in 0..<w where s[y * w + x].x > 900 {
            for (dx, dy) in [(1, 0), (-1, 0), (0, 1), (0, -1)] { let Y = y + dy; if Y >= 0, Y < h { let q = s[Y * w + (x + dx + w) % w]; if q.x < 900 { t[y * w + x] = q; break } } }
        } } }
        return t
    }()
    static func find(_ lon: Float, _ lat: Float) -> V2 { table[max(0, min(h - 1, Int(lat + 90))) * w + max(0, min(w - 1, Int(lon + 180)))] }
}

/// 產生的花紋和照片比
enum CoatCompare {
    /// 花紋貼回照片上的貓身；mark 是照片與花紋的毛色不同的像素
    static func onPhoto(_ v: PhotoView, _ tex: CoatPixels) -> (color: [V3?], eyes: [Bool]) {
        let n = v.hits.count; var c = [V3?](repeating: nil, count: n), e = [Bool](repeating: false, count: n), inner = Coat.rgb(tex.coat.earInner)
        inner = simd_clamp(inner, V3(repeating: 0), V3(repeating: 1))
        let nape = v.nape, at = nape == nil ? nil : CatNape.ruler(v)
        for i in 0..<n where v.photo.mask[i] > 0.5 {
            let h = v.hits[i]; guard h.part >= 0 else { continue }
            if let s = nape, let (t, a) = at?(i), let q = CatNape.back(t + s.dt, a * s.sv + s.dv) { c[i] = tex.at(q.part, q.a, q.b); continue }
            if h.part == 1 { let q = HeadBack.find(h.u, h.v); guard q.x < 900 else { continue }; e[i] = CatFuse.features(q.x, q.y); c[i] = tex.at(1, q.x, q.y) }
            else if h.part >= 7 && h.inner { c[i] = inner; e[i] = true }
            else if h.part == 0 { let q = CatFlank.place(v, h.u, h.v); c[i] = tex.at(0, nape != nil ? CatNape.along(q.0, q.1) : q.0, q.1) }
            else { c[i] = tex.at(Int(h.part), h.u, h.v) }
        }
        return (c, e)
    }
    /// 指定的範圍裡有多少比例的像素毛色和照片一樣（只算看得清楚的）；沒有拍到就是 nil
    static func areas(_ views: [PhotoView], _ tex: CoatPixels, _ pal: FurPalette, _ paint: [V3], _ list: [(Int, (Float, Float) -> Bool)]) -> [Float?] {
        var ok = [Float](repeating: 0, count: list.count), n = ok; let labs = paint.map { Lab.from(Lab.linear($0)) }
        for v in views {
            let (c, e) = onPhoto(v, tex), S = v.fit.body.s
            for i in stride(from: 0, to: c.count, by: 3) where !e[i] && v.label[i] >= 0 {
                let h = v.hits[i]; guard let q = c[i], h.face > 0.45 else { continue }
                let l = Lab.from(Lab.linear(q)), k = labs.indices.min { simd_length_squared(labs[$0] - l) < simd_length_squared(labs[$1] - l) }!
                let uv = h.part == 1 ? HeadBack.find(h.u, h.v) : V2(h.u, h.v), p = Int(h.part), m = (p == 1 || p >= 7 ? v.headQuality : v.quality) / (S * S)
                for (j, a) in list.enumerated() where a.0 == p && a.1(uv.x, uv.y) { n[j] += m; if k == Int(v.label[i]) { ok[j] += m } }
            }
        }
        return list.indices.map { n[$0] > 0.05 ? ok[$0] / n[$0] : nil }
    }
    /// 照片｜判讀的骨架｜花紋貼回照片｜不同的地方標紅｜同角度的大頭貓
    static func image(_ v: PhotoView, _ tex: CoatPixels, _ pal: FurPalette, _ paint: [V3], _ r: Renderer?, note: String) -> CGImage? {
        let W = v.photo.img.w, H = v.photo.img.h, (c, e) = onPhoto(v, tex), labs = paint.map { Lab.from(Lab.linear($0)) }
        var lo = (W, H), hi = (0, 0)
        for y in 0..<H { for x in 0..<W where v.photo.mask[y * W + x] > 0.5 { lo = (min(lo.0, x), min(lo.1, y)); hi = (max(hi.0, x), max(hi.1, y)) } }
        guard hi.0 > lo.0, hi.1 > lo.1 else { return nil }
        let pad = max(hi.0 - lo.0, hi.1 - lo.1) / 14, x0 = max(0, lo.0 - pad), y0 = max(0, lo.1 - pad), w = min(W, hi.0 + pad) - x0, h = min(H, hi.1 + pad) - y0
        var a = PhotoImage(w: w, h: h, px: [V3](repeating: .zero, count: w * h)), b = a, d = a
        for y in 0..<h { for x in 0..<w {
            let i = (y + y0) * W + x + x0, o = v.photo.img.px[i], j = y * w + x, lum = simd_dot(o, V3(0.3, 0.6, 0.1)); a.px[j] = o
            b.px[j] = o * 0.25; d.px[j] = V3(repeating: lum * 0.5 + 0.1)
            guard let q = c[i] else { continue }
            b.px[j] = e[i] ? o : q * (0.82 + 0.18 * min(1, lum * 1.3))
            if !e[i], v.label[i] >= 0 {
                let l = Lab.from(Lab.linear(q)), k = labs.indices.min { simd_length_squared(labs[$0] - l) < simd_length_squared(labs[$1] - l) }!
                if k != Int(v.label[i]) { d.px[j] = V3(1, 0.15, 0.1) * 0.8 + d.px[j] * 0.2 } else { d.px[j] = d.px[j] * 0.7 + V3(0.2, 0.5, 0.25) * 0.5 }
            }
        } }
        let bones = PhotoCheck.skeleton(v.photo, v.fit)?.cropping(to: CGRect(x: x0, y: y0, width: w, height: h))
        let cell = 440, ctx = Preview.context(cell * 5, cell + 34, CGColor(gray: 0.93, alpha: 1))
        for (k, im) in [a.cgImage(), bones, b.cgImage(), d.cgImage()].enumerated() {
            guard let g = im else { continue }
            let s = min(CGFloat(cell - 8) / CGFloat(w), CGFloat(cell - 8) / CGFloat(h)), gw = CGFloat(w) * s, gh = CGFloat(h) * s
            ctx.interpolationQuality = .high; ctx.draw(g, in: CGRect(x: CGFloat(k * cell) + (CGFloat(cell) - gw) / 2, y: (CGFloat(cell) - gh) / 2, width: gw, height: gh))
        }
        let az = v.fit.view(head: !v.fit.hasBody).az
        if let r, let g = Preview.cat(r, tex.coat, Anim.stand(AnimContext()), yaw: -(az + 90) * .pi / 180, cell: cell, scale: 3) { ctx.draw(g, in: CGRect(x: cell * 4, y: 0, width: cell, height: cell)) }
        for (k, t) in ["照片　\(v.title)", "判讀的骨架（圈＝身體粗細，紅點＝關節）", "花紋貼回照片上的貓", "紅色＝毛色和照片不同", "同角度的大頭貓"].enumerated() { Preview.label(t, ctx, CGFloat(k * cell) + 10, CGFloat(cell) + 11) }
        Preview.label(note, ctx, 10, 8, size: 13)
        return ctx.makeImage()
    }
}
