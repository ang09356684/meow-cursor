import AppKit
import CoreImage
import simd
import Vision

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

/// 一張照片與 Vision 的判讀結果。座標都換算到分析尺寸的像素。
final class Photo {
    let url: URL
    let name: String
    let full: CGImage               // 原圖（已轉正）
    let img: PhotoImage             // 分析尺寸
    let k: Float                    // 分析像素 = 原圖像素 * k
    var joints = [V2](repeating: .zero, count: 25)
    var conf = [Float](repeating: 0, count: 25)
    var mask: [Float] = []          // 去背（0...1），分析尺寸
    var cats = 0
    var sharp: Float = 0
    var problems: [String] = []

    static let side = 1000

    enum LoadError: Error { case unreadable, noCat, otherCat }

    init(_ url: URL) throws {
        self.url = url; name = url.lastPathComponent
        let opt: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true,
                                    kCGImageSourceThumbnailMaxPixelSize: 4000]
        guard let src = CGImageSourceCreateWithURL(url as CFURL, nil), CGImageSourceGetCount(src) > 0,
              let im = CGImageSourceCreateThumbnailAtIndex(src, 0, opt as CFDictionary) else { throw LoadError.unreadable }
        full = im
        k = min(1, Float(Photo.side) / Float(max(im.width, im.height)))
        guard let a = PhotoImage(im, width: max(1, Int(Float(im.width) * k)), height: max(1, Int(Float(im.height) * k))) else { throw LoadError.unreadable }
        img = a
        try detect()
    }

    private func detect() throws {
        func poses(_ image: CGImage) -> [VNAnimalBodyPoseObservation] {
            let r = VNDetectAnimalBodyPoseRequest()
            try? VNImageRequestHandler(cgImage: image).perform([r])
            return r.results ?? []
        }
        guard let analysis = img.cgImage() else { throw LoadError.unreadable }
        typealias Found = (pts: [V2], conf: [Float], size: Float)
        func read(_ o: VNAnimalBodyPoseObservation, _ map: (V2) -> V2) -> Found {
            let all = (try? o.recognizedPoints(.all)) ?? [:]
            var p = [V2](repeating: .zero, count: 25), c = [Float](repeating: 0, count: 25)
            for j in Joint.allCases { if let q = all[j.vision], q.confidence > 0.05 {
                p[j.rawValue] = map(V2(Float(q.location.x), 1 - Float(q.location.y))); c[j.rawValue] = q.confidence } }
            let on = (0..<25).filter { c[$0] > 0.2 }.map { p[$0] }
            guard on.count > 3 else { return (p, c, 0) }
            let lo = on.reduce(on[0]) { simd_min($0, $1) }, hi = on.reduce(on[0]) { simd_max($0, $1) }
            return (p, c, simd_length(hi - lo))
        }
        /// 在某個範圍內找（可以超出照片，超出的地方補灰色：臉貼著邊緣的特寫要這樣才抓得到）
        func search(_ lo: V2, _ hi: V2, hide: (V2, V2)? = nil) -> [Found] {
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
            return poses(im).map { read($0) { $0 * sz + lo } }.filter { $0.size > 0 }
        }
        func good(_ f: Found) -> Float { f.conf.reduce(0) { $0 + max(0, $1 - 0.2) } }
        let size = V2(Float(img.w), Float(img.h))
        var found = search(V2(0, 0), size)
        // 每隻貓的框、每個前景各自放大再找：小貓的臉會準很多，也不會只抓到後面那隻
        let animals = VNRecognizeAnimalsRequest(), handler = VNImageRequestHandler(cgImage: analysis)
        try? handler.perform([animals])
        let boxes = (animals.results ?? []).filter { $0.labels.first?.identifier == "Cat" && $0.confidence > 0.5 }.map(\.boundingBox)
        cats = boxes.count
        var regions = boxes.map { b in (V2(Float(b.minX), Float(1 - b.maxY)) * size, V2(Float(b.maxX), Float(1 - b.minY)) * size) }
        if regions.isEmpty, let f = found.max(by: { $0.size < $1.size }) {
            let on = (0..<25).filter { f.conf[$0] > 0.2 }.map { f.pts[$0] }
            regions.append((on.reduce(on[0]) { simd_min($0, $1) }, on.reduce(on[0]) { simd_max($0, $1) }))
        }
        for (lo, hi) in regions { for pad: Float in [0.12, 0.35] {
            let e = simd_length(hi - lo) * pad; found += search(lo - e, hi + e)
            } }
        // 主角：先挑最大的框裡的，再挑信心最高的
        func area(_ r: (V2, V2)) -> Float { (r.1.x - r.0.x) * (r.1.y - r.0.y) }
        if let r = regions.max(by: { area($0) < area($1) }) {
            func inside() -> [Found] {
                found.filter { f in
                    let on = (0..<25).filter { f.conf[$0] > 0.2 }.map { f.pts[$0] }, c = on.reduce(V2(0, 0), +) / Float(on.count)
                    return c.x > r.0.x && c.y > r.0.y && c.x < r.1.x && c.y < r.1.y && f.size > simd_length(r.1 - r.0) * 0.35
                }
            }
            if inside().isEmpty, let o = found.max(by: { good($0) < good($1) }) {
                let on = (0..<10).filter { o.conf[$0] > 0.3 }.map { o.pts[$0] }
                if let f = on.first {
                    let hide = (on.reduce(f) { simd_min($0, $1) }, on.reduce(f) { simd_max($0, $1) }), e = simd_length(r.1 - r.0) * 0.25
                    found += search(r.0 - e, r.1 + e, hide: hide)
                }
            }
            found = inside()
            if found.isEmpty { throw LoadError.otherCat }
        }
        guard let best = found.max(by: { good($0) < good($1) }), good(best) > 1.5 else { throw LoadError.noCat }
        joints = best.pts; conf = best.conf
        for j in 0..<25 where joints[j].x < 0 || joints[j].y < 0 || joints[j].x > size.x || joints[j].y > size.y { conf[j] *= 0.5 }
        findMask(analysis)
        sharp = sharpness()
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

    /// 去背：挑涵蓋最多關節的那個前景
    private func findMask(_ image: CGImage) {
        mask = [Float](repeating: 0, count: img.w * img.h)
        let h = VNImageRequestHandler(cgImage: image), r = VNGenerateForegroundInstanceMaskRequest()
        try? h.perform([r])
        guard let o = r.results?.first else { problems.append("去背失敗"); return }
        var bestHit = 0
        for i in o.allInstances {
            guard let b = try? o.generateScaledMaskForImage(forInstances: [i], from: h) else { continue }
            CVPixelBufferLockBaseAddress(b, .readOnly); defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
            guard let base = CVPixelBufferGetBaseAddress(b), CVPixelBufferGetWidth(b) == img.w, CVPixelBufferGetHeight(b) == img.h else { continue }
            let row = CVPixelBufferGetBytesPerRow(b)
            var m = [Float](repeating: 0, count: img.w * img.h)
            for y in 0..<img.h {
                let p = base.advanced(by: y * row).assumingMemoryBound(to: Float.self)
                for x in 0..<img.w { m[y * img.w + x] = p[x] }
            }
            var hit = 0
            for j in 0..<25 where conf[j] > 0.3 {
                let x = Int(joints[j].x), y = Int(joints[j].y)
                if x >= 0, y >= 0, x < img.w, y < img.h, m[y * img.w + x] > 0.5 { hit += 1 }
            }
            if hit > bestHit { bestHit = hit; mask = m }
        }
        if bestHit < 5 { problems.append("去背和貓對不起來") }
    }

    func has(_ j: Joint, _ c: Float = 0.3) -> Bool { conf[j.rawValue] > c }
    func pt(_ j: Joint) -> V2 { joints[j.rawValue] }
}
