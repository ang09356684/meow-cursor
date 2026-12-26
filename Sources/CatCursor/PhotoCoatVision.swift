import AppKit
import CoreImage
import simd
import Vision

/// 浮點轉像素。姿勢算歪時數值可能大到放不進整數，直接轉會當掉
func pixel(_ v: Float) -> Int { v > -1e7 && v < 1e7 ? Int(v) : -10_000_000 }

/// 照片工具用的影像：sRGB 0...1，原點在左上、y 往下。
struct PhotoImage {
    var w: Int, h: Int
    var px: [V3]
    subscript(x: Int, y: Int) -> V3 { px[y * w + x] }
    func at(_ p: V2) -> V3 {
        let x = max(0, min(Float(w) - 1.001, p.x)), y = max(0, min(Float(h) - 1.001, p.y))
        let i = Int(x), j = Int(y), fx = x - Float(i), fy = y - Float(j), i1 = min(i + 1, w - 1), j1 = min(j + 1, h - 1)
        let a = px[j * w + i] * (1 - fx) + px[j * w + i1] * fx, b = px[j1 * w + i] * (1 - fx) + px[j1 * w + i1] * fx
        return a * (1 - fy) + b * fy
    }
    init(w: Int, h: Int, px: [V3]) { self.w = w; self.h = h; self.px = px }
    /// rect：原圖中要取的範圍（左上原點），nil 為整張
    init?(_ img: CGImage, rect: CGRect? = nil, width: Int, height: Int) {
        guard let c = PhotoImage.context(width, height) else { return nil }
        let r = rect ?? CGRect(x: 0, y: 0, width: img.width, height: img.height)
        let sx = CGFloat(width) / r.width, sy = CGFloat(height) / r.height
        c.interpolationQuality = .high
        c.draw(img, in: CGRect(x: -r.minX * sx, y: CGFloat(height) - (CGFloat(img.height) - r.minY) * sy,
                               width: CGFloat(img.width) * sx, height: CGFloat(img.height) * sy))
        guard let d = c.data?.assumingMemoryBound(to: UInt8.self) else { return nil }
        w = width; h = height; px = [V3](repeating: .zero, count: width * height)
        for i in 0..<width * height { px[i] = V3(Float(d[i * 4]), Float(d[i * 4 + 1]), Float(d[i * 4 + 2])) / 255 }
    }
    static func context(_ w: Int, _ h: Int) -> CGContext? {
        CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                  space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    }
    func cgImage() -> CGImage? {
        guard let c = PhotoImage.context(w, h), let d = c.data?.assumingMemoryBound(to: UInt8.self) else { return nil }
        for i in 0..<w * h {
            let v = simd_clamp(px[i], V3(repeating: 0), V3(repeating: 1)) * 255
            d[i * 4] = UInt8(v.x); d[i * 4 + 1] = UInt8(v.y); d[i * 4 + 2] = UInt8(v.z); d[i * 4 + 3] = 255
        }
        return c.makeImage()
    }
}

/// 關節點編號（Vision 的 25 點）。elbow/knee/paw：前腿是肘、腕、掌；後腿是膝、踝、掌。neck 其實在喉嚨。
enum Joint: Int, CaseIterable {
    case earLTop, earLMid, earLBase, earRTop, earRMid, earRBase, eyeL, eyeR, nose, throat
    case flElbow, flWrist, flPaw, frElbow, frWrist, frPaw, hlKnee, hlHock, hlPaw, hrKnee, hrHock, hrPaw
    case tailBase, tailMid, tailTip

    var vision: VNAnimalBodyPoseObservation.JointName {
        switch self {
        case .earLTop: return .leftEarTop
        case .earLMid: return .leftEarMiddle
        case .earLBase: return .leftEarBottom
        case .earRTop: return .rightEarTop
        case .earRMid: return .rightEarMiddle
        case .earRBase: return .rightEarBottom
        case .eyeL: return .leftEye
        case .eyeR: return .rightEye
        case .nose: return .nose
        case .throat: return .neck
        case .flElbow: return .leftFrontElbow
        case .flWrist: return .leftFrontKnee
        case .flPaw: return .leftFrontPaw
        case .frElbow: return .rightFrontElbow
        case .frWrist: return .rightFrontKnee
        case .frPaw: return .rightFrontPaw
        case .hlKnee: return .leftBackElbow
        case .hlHock: return .leftBackKnee
        case .hlPaw: return .leftBackPaw
        case .hrKnee: return .rightBackElbow
        case .hrHock: return .rightBackKnee
        case .hrPaw: return .rightBackPaw
        case .tailBase: return .tailBottom
        case .tailMid: return .tailMiddle
        case .tailTip: return .tailTop
        }
    }
}

/// 一張照片裡的一隻貓與 Vision 的判讀結果。座標都換算到分析尺寸的像素。
final class Photo {
    let name: String
    let full: CGImage               // 原圖（已轉正）
    let img: PhotoImage             // 分析尺寸
    let k: Float                    // 分析像素 = 原圖像素 * k
    var joints = [V2](repeating: .zero, count: 25)
    var conf = [Float](repeating: 0, count: 25)
    var mask: [Float] = []          // 去背（0...1），分析尺寸
    var cats = 1                    // 畫面裡有幾隻貓
    var sharp: Float = 0
    var problems: [String] = []

    static let side = 1000
    enum LoadError: Error { case unreadable, noCat }
    typealias Found = (pts: [V2], conf: [Float], size: Float)
    typealias Box = (lo: V2, hi: V2)

    private init(_ name: String, _ full: CGImage, _ img: PhotoImage, _ k: Float) { self.name = name; self.full = full; self.img = img; self.k = k }

    /// 讀一個影像檔，畫面裡每隻貓各回傳一份
    static func load(_ url: URL) throws -> [Photo] {
        let opt: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true,
                                    kCGImageSourceThumbnailMaxPixelSize: 4000]
        guard let src = CGImageSourceCreateWithURL(url as CFURL, nil), CGImageSourceGetCount(src) > 0,
              let im = CGImageSourceCreateThumbnailAtIndex(src, 0, opt as CFDictionary) else { throw LoadError.unreadable }
        return try find(im, url.lastPathComponent)
    }

    static func find(_ full: CGImage, _ name: String) throws -> [Photo] {
        let k = min(1, Float(Photo.side) / Float(max(full.width, full.height)))
        guard let img = PhotoImage(full, width: max(1, Int(Float(full.width) * k)), height: max(1, Int(Float(full.height) * k))),
              let analysis = img.cgImage() else { throw LoadError.unreadable }
        func read(_ o: VNAnimalBodyPoseObservation, _ map: (V2) -> V2) -> Found {
            let all = (try? o.recognizedPoints(.all)) ?? [:]
            var p = [V2](repeating: .zero, count: 25), c = [Float](repeating: 0, count: 25)
            for j in Joint.allCases { if let q = all[j.vision], q.confidence > 0.05 {
                p[j.rawValue] = map(V2(Float(q.location.x), 1 - Float(q.location.y))); c[j.rawValue] = q.confidence } }
            guard let b = box((p, c, 0)) else { return (p, c, 0) }
            return (p, c, simd_length(b.hi - b.lo))
        }
        /// 在某個範圍內找（可以超出照片，超出的地方補灰色：臉貼著邊緣的特寫要這樣才抓得到）
        func search(_ lo: V2, _ hi: V2, hide: Box? = nil) -> [Found] {
            let sz = hi - lo, s = min(1 / k, 1200 / max(sz.x, sz.y))
            let w = Int(sz.x * s), h = Int(sz.y * s)
            guard w > 40, h > 40, let c = PhotoImage.context(w, h) else { return [] }
            c.setFillColor(CGColor(gray: 0.5, alpha: 1)); c.fill(CGRect(x: 0, y: 0, width: w, height: h)); c.interpolationQuality = .high
            let iw = Float(img.w) * s, ih = Float(img.h) * s
            c.draw(full, in: CGRect(x: CGFloat(-lo.x * s), y: CGFloat(Float(h) - ih + lo.y * s), width: CGFloat(iw), height: CGFloat(ih)))
            if let (a, b) = hide {  // 把另一隻貓的頭塗掉
                c.fill(CGRect(x: CGFloat((a.x - lo.x) * s), y: CGFloat(Float(h) - (b.y - lo.y) * s), width: CGFloat((b.x - a.x) * s), height: CGFloat((b.y - a.y) * s)))
            }
            guard let im = c.makeImage() else { return [] }
            let r = VNDetectAnimalBodyPoseRequest(); try? VNImageRequestHandler(cgImage: im).perform([r])
            return (r.results ?? []).map { read($0) { $0 * sz + lo } }.filter { $0.size > 0 }
        }
        func good(_ f: Found) -> Float { f.conf.reduce(0) { $0 + max(0, $1 - 0.2) } }
        func area(_ r: Box) -> Float { max(0, r.hi.x - r.lo.x) * max(0, r.hi.y - r.lo.y) }
        func overlap(_ a: Box, _ b: Box) -> Float { let i = area((simd_max(a.lo, b.lo), simd_min(a.hi, b.hi))); return i / max(1, area(a) + area(b) - i) }
        let size = V2(Float(img.w), Float(img.h))
        var found = search(V2(0, 0), size)
        // 每隻貓的框各自放大再找：小貓的臉會準很多，也不會只抓到後面那隻
        let animals = VNRecognizeAnimalsRequest(); try? VNImageRequestHandler(cgImage: analysis).perform([animals])
        var regions: [Box] = [], boxed = 0
        for o in animals.results ?? [] where o.labels.first?.identifier == "Cat" && o.confidence > 0.5 {
            let b = o.boundingBox, lo = V2(Float(b.minX), Float(1 - b.maxY)), hi = V2(Float(b.maxX), Float(1 - b.minY)); regions.append((lo * size, hi * size))
        }
        regions.sort { area($0) > area($1) }; boxed = regions.count
        // 框漏掉的貓：有完整骨架、又不在任何框裡
        for f in found.sorted(by: { good($0) > good($1) }) where good(f) > 5 { if let b = box(f), regions.allSatisfy({ overlap($0, b) < 0.15 }) { regions.append(b) } }
        if regions.isEmpty, let f = found.max(by: { $0.size < $1.size }), let b = box(f) { regions = [b] }
        guard let biggest = regions.first else { throw LoadError.noCat }
        let real = Array(regions.prefix(boxed)); regions = Array(regions.filter { area($0) > area(biggest) * 0.12 }.prefix(4))
        for r in regions { for pad: Float in [0.12, 0.35] { let e = simd_length(r.hi - r.lo) * pad; found += search(r.lo - e, r.hi + e) } }

        /// 屬於這個框的骨架：中心在框裡、大小相當，而且沒有更像別的框
        func inside(_ n: Int) -> [Found] {
            let r = regions[n]
            return found.filter { f in
                guard let b = box(f), f.size > simd_length(r.hi - r.lo) * 0.35 else { return false }
                let on = (0..<25).filter { f.conf[$0] > 0.2 }.map { f.pts[$0] }, c = on.reduce(V2(0, 0), +) / Float(on.count), mine = overlap(r, b)
                return c.x > r.lo.x && c.y > r.lo.y && c.x < r.hi.x && c.y < r.hi.y && regions.indices.allSatisfy { $0 == n || overlap(regions[$0], b) <= mine }
            }
        }
        var picks: [Found] = [], frames: [Box?] = []
        for n in regions.indices {
            if inside(n).isEmpty, let o = found.max(by: { good($0) < good($1) }) {
                let on = (0..<10).filter { o.conf[$0] > 0.3 }.map { o.pts[$0] }, r = regions[n]
                if let f = on.first { let e = simd_length(r.hi - r.lo) * 0.25; found += search(r.lo - e, r.hi + e, hide: (on.reduce(f) { simd_min($0, $1) }, on.reduce(f) { simd_max($0, $1) })) }
            }
            if let best = inside(n).max(by: { good($0) < good($1) }), good(best) > 1.5 { picks.append(best); frames.append(real.first { $0 == regions[n] }) }
        }
        guard !picks.isEmpty else { throw LoadError.noCat }
        var out: [Photo] = []
        for n in picks.indices {
            let p = Photo(name, full, img, k); p.joints = picks[n].pts; p.conf = picks[n].conf; p.cats = regions.count
            for j in 0..<25 { let q: V2 = p.joints[j]; if q.x < 0 || q.y < 0 || q.x > size.x || q.y > size.y { p.conf[j] *= 0.5 } }
            p.findMask(analysis, frames[n])
            var others = picks; others.remove(at: n); p.split(from: others, frame: frames[n])
            p.sharp = p.sharpness(); out.append(p)
        }
        return out
    }
    private static func box(_ f: Found) -> Box? {
        let on = (0..<25).filter { f.conf[$0] > 0.2 }.map { f.pts[$0] }; guard on.count > 3 else { return nil }
        return (on.reduce(on[0]) { simd_min($0, $1) }, on.reduce(on[0]) { simd_max($0, $1) })
    }

    /// 貓靠著人、家具或另一隻貓時，去背會連成一塊。框外又離骨架遠的前景、另一隻貓的骨架附近當作「不是牠」，學兩邊的顏色後逐點判定
    private func split(from others: [Found], frame: Box?) {
        typealias Rod = (a: V2, b: V2, r: Float)
        func bones(_ p: [V2], _ c: [Float]) -> (rods: [Rod], unit: Float) {
            func ok(_ j: Joint) -> V2? { c[j.rawValue] > 0.25 ? p[j.rawValue] : nil }
            func mean(_ j: [Joint]) -> V2? { let q = j.compactMap(ok); return q.isEmpty ? nil : q.reduce(V2(0, 0), +) / Float(q.count) }
            let head = mean([.earLBase, .earRBase, .eyeL, .eyeR, .nose]), rump = ok(.tailBase), chest = mean([.throat, .flElbow, .frElbow])
            var o: [Rod] = []
            func add(_ a: V2?, _ b: V2?, _ r: Float) { if let a, let b { o.append((a, b, r)) } }
            let far: V2 = rump ?? chest ?? p[0], near: V2 = chest ?? head ?? p[0]
            let on = (0..<25).filter { c[$0] > 0.25 }.map { p[$0] }, span: Float = on.isEmpty ? 0 : simd_length(on.reduce(on[0]) { simd_max($0, $1) } - on.reduce(on[0]) { simd_min($0, $1) })
            let unit: Float = max(20, simd_length(far - near), span * 0.3) // 大約是肩到臀
            add(head, head, 0.22 * unit); add(head, chest, 0.16 * unit); add(chest, rump, 0.24 * unit); add(ok(.earLTop), ok(.earLBase), 0.03 * unit); add(ok(.earRTop), ok(.earRBase), 0.03 * unit)
            for q in [(Joint.flElbow, Joint.flWrist, Joint.flPaw), (.frElbow, .frWrist, .frPaw), (.hlKnee, .hlHock, .hlPaw), (.hrKnee, .hrHock, .hrPaw)] { add(ok(q.0), ok(q.1), 0.06 * unit); add(ok(q.1), ok(q.2), 0.05 * unit) }
            for q in [Joint.hlKnee, .hrKnee] { add(rump, ok(q), 0.12 * unit) }
            add(rump, ok(.tailMid), 0.05 * unit); add(ok(.tailMid), ok(.tailTip), 0.05 * unit)
            return (o, unit)
        }
        func dist(_ q: V2, _ b: [Rod]) -> Float {
            var best: Float = 1e9
            for r in b {
                let d: V2 = r.b - r.a, o: V2 = q - r.a, t: Float = max(0, min(1, simd_dot(o, d) / max(1e-3, simd_length_squared(d))))
                best = min(best, simd_length(o - d * t) - r.r)
            }
            return best
        }
        let w = img.w, h = img.h, (mine, unit) = bones(joints, conf); guard !mine.isEmpty else { return }
        // 框要真的框住牠才能用
        var frame = frame; if let f = frame { let on = (0..<25).filter { conf[$0] > 0.3 }, e = (f.hi - f.lo) * 0.04
            if on.filter({ let q = joints[$0]; return q.x > f.lo.x - e.x && q.y > f.lo.y - e.y && q.x < f.hi.x + e.x && q.y < f.hi.y + e.y }).count * 20 < on.count * 15 { frame = nil } }
        let rivals = others.filter { o in (0..<25).filter { j in
            let x = pixel(o.pts[j].x), y = pixel(o.pts[j].y); return o.conf[j] > 0.3 && x >= 0 && y >= 0 && x < w && y < h && mask[y * w + x] > 0.5 }.count >= 3 }.flatMap { bones($0.pts, $0.conf).rods }
        var near = [Float](repeating: 0, count: w * h), kind = [Int8](repeating: 0, count: w * h), all = 0, out = 0  // 1 是牠、-1 不是
        let pad = frame.map { ($0.hi - $0.lo) * 0.04 } ?? .zero
        for y in 0..<h { for x in 0..<w where mask[y * w + x] > 0.05 {
            let q = V2(Float(x), Float(y)), i = y * w + x, d = dist(q, mine), e = rivals.isEmpty ? 1e9 : dist(q, rivals); all += 1
            let outside = frame.map { q.x < $0.lo.x - pad.x || q.y < $0.lo.y - pad.y || q.x > $0.hi.x + pad.x || q.y > $0.hi.y + pad.y } ?? false
            near[i] = (min(e, 0.6 * unit) - max(0, d) * 2.5) / unit
            if d < 0 && d < e { kind[i] = 1 } else if (outside && d > 0.12 * unit) || e < min(0, d) { kind[i] = -1; out += 1 }
        } }
        guard Float(out) > Float(all) * 0.05 else { return }
        // 顏色直方圖（Lab 粗格）
        func cell(_ c: V3) -> Int { let l = Lab.from(Lab.linear(c)); return max(0, min(15, Int(l.x / 6.25))) * 1024 + max(0, min(31, Int((l.y + 80) / 5))) * 32 + max(0, min(31, Int((l.z + 80) / 5))) }
        var bin = [Int](repeating: 0, count: w * h), yes = [Float](repeating: 0, count: 16 * 1024), no = yes, ny: Float = 0, nn: Float = 0
        for i in 0..<w * h where mask[i] > 0.05 { bin[i] = cell(img.px[i]); if kind[i] == 1 { yes[bin[i]] += 1; ny += 1 } else if kind[i] == -1 { no[bin[i]] += 1; nn += 1 } }
        guard ny > 200, nn > 200 else { return }
        // 框外的東西和牠同一種顏色：多半就是牠自己，框得太小
        if rivals.isEmpty { var same: Float = 0; for k in yes.indices { same += min(yes[k] / ny, no[k] / nn) }; if same > 0.45 { return } }
        var score = [Float](repeating: 0, count: w * h)
        for i in 0..<w * h where mask[i] > 0.05 { let a = yes[bin[i]] / ny + 2e-4, b = no[bin[i]] / nn + 2e-4; score[i] = max(-2.5, min(2.5, log(a / b))) + near[i] * 4 + (kind[i] == 1 ? 1.5 : kind[i] == -1 ? -1.5 : 0) }
        for _ in 0..<2 { for (dx, dy) in [(1, 0), (0, 1)] { let s = score; for y in 3..<h - 3 { for x in 3..<w - 3 where mask[y * w + x] > 0.05 {
            var a: Float = 0, n: Float = 0; for k in -3...3 { let j = (y + dy * k) * w + x + dx * k; if mask[j] > 0.05 { a += s[j]; n += 1 } }; score[y * w + x] = a / n } } } }
        // 只留和骨架相連的那一塊
        var keep = [Bool](repeating: false, count: w * h), queue = (0..<w * h).filter { kind[$0] == 1 && mask[$0] > 0.05 && score[$0] > 0 }, n = 0; for i in queue { keep[i] = true }
        while n < queue.count { let i = queue[n], x = i % w; n += 1; for j in [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, i - w, i + w] where j >= 0 && j < w * h && !keep[j] && mask[j] > 0.05 && score[j] > 0 { keep[j] = true; queue.append(j) } }
        // 切掉框裡的一大半代表顏色學錯了，寧可不切
        if rivals.isEmpty, let f = frame {
            var a = 0, b = 0; for i in 0..<w * h where mask[i] > 0.05 { let x = Float(i % w), y = Float(i / w); if x > f.lo.x, y > f.lo.y, x < f.hi.x, y < f.hi.y { a += 1; if keep[i] { b += 1 } } }
            if b * 100 < a * 62 { return }
        }
        for i in 0..<w * h where !keep[i] { mask[i] = 0 }
    }
    /// 清晰度：貓身上最細的明暗變化佔多少（模糊的照片只剩大塊明暗）
    private func sharpness() -> Float {
        var a: Float = 0, b: Float = 0; let w = img.w
        for y in stride(from: 8, to: img.h - 8, by: 2) { for x in stride(from: 8, to: w - 8, by: 2) where mask[y * w + x] > 0.9 {
            let i = y * w + x; func l(_ j: Int) -> Float { img.px[j].y }
            a += abs(2 * l(i) - l(i - 1) - l(i + 1)) + abs(2 * l(i) - l(i - w) - l(i + w))
            b += abs(2 * l(i) - l(i - 6) - l(i + 6)) + abs(2 * l(i) - l(i - 6 * w) - l(i + 6 * w))
        } }
        return b > 0 ? a / b : 0
    }

    /// 去背：挑涵蓋最多關節的那個前景。整張找不到牠時（被更顯眼的東西搶走），裁到牠的框再找一次
    private func findMask(_ image: CGImage, _ frame: Box?) {
        mask = [Float](repeating: 0, count: img.w * img.h)
        let on = (0..<25).filter { conf[$0] > 0.3 && pixel(joints[$0].x) >= 0 && pixel(joints[$0].y) >= 0 && pixel(joints[$0].x) < img.w && pixel(joints[$0].y) < img.h }
        var best = 0
        func look(_ im: CGImage, _ ox: Int, _ oy: Int) {
            let h = VNImageRequestHandler(cgImage: im), r = VNGenerateForegroundInstanceMaskRequest(); try? h.perform([r])
            guard let o = r.results?.first else { return }
            for i in o.allInstances {
                guard let b = try? o.generateScaledMaskForImage(forInstances: [i], from: h) else { continue }
                CVPixelBufferLockBaseAddress(b, .readOnly); defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
                guard let base = CVPixelBufferGetBaseAddress(b), CVPixelBufferGetWidth(b) == im.width, CVPixelBufferGetHeight(b) == im.height else { continue }
                let row = CVPixelBufferGetBytesPerRow(b); var m = [Float](repeating: 0, count: img.w * img.h)
                for y in 0..<im.height { let p = base.advanced(by: y * row).assumingMemoryBound(to: Float.self); for x in 0..<im.width { m[(y + oy) * img.w + x + ox] = p[x] } }
                let hit = on.filter { m[Int(joints[$0].y) * img.w + Int(joints[$0].x)] > 0.5 }.count
                if hit > best { best = hit; mask = m }
            }
        }
        look(image, 0, 0)
        if best * 10 < on.count * 6, let f = frame {
            let e = (f.hi - f.lo) * 0.12, x0 = max(0, pixel(f.lo.x - e.x)), y0 = max(0, pixel(f.lo.y - e.y)), x1 = min(img.w, pixel(f.hi.x + e.x)), y1 = min(img.h, pixel(f.hi.y + e.y))
            if x1 - x0 > 40, y1 - y0 > 40, let c = image.cropping(to: CGRect(x: x0, y: y0, width: x1 - x0, height: y1 - y0)) { look(c, x0, y0) }
        }
        if best < 5 { problems.append("去背和貓對不起來") }
    }

    /// 從後腦看：左耳在畫面左邊、眼睛卻在耳朵下面，這種眼睛一定是判讀時猜的（真的看得到會在耳朵上方）
    var fromBehind: Bool {
        guard [0, 2, 3, 5].allSatisfy({ conf[$0] > 0.4 }) else { return false }
        let l = joints[2], r = joints[5], up = (joints[0] - l + joints[3] - r) * 0.5, side = r - l, a = simd_length(up), b = simd_length(side)
        guard a > 4, b > a * 0.7 else { return false }     // 側面看兩耳會疊在一起，不算
        let turn = (up.x * side.y - up.y * side.x) / (a * b)     // 畫面 y 往下：正面是負、背面是正
        let eyes = (joints[6] + joints[7]) * 0.5 - (l + r) * 0.5
        return turn > 0.35 && simd_dot(eyes, up) / a < 0.3 * a
    }
    func has(_ j: Joint, _ c: Float = 0.3) -> Bool { conf[j.rawValue] > c }
    func pt(_ j: Joint) -> V2 { joints[j.rawValue] }
}
