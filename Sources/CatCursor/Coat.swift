import CoreGraphics
import Foundation
import Metal
import simd

/// 一隻貓的長相，全部來自 cats/<id>.json。花紋是對著照片描的輪廓，畫成每個身體部位一張貼圖。
struct Coat: Codable {
    struct Shape: Codable {
        var part: String            // torso head legFL legFR legHL legHR tail earL earR
        var color: String
        var pts: [[Float]]?         // 封閉輪廓
        var line: [[Float]]?        // 或一條線（虎斑紋）
        var width: Float?           // 線寬（身體單位）
        var space: String?          // "front"：頭部正面的平面座標 [左右, 上下]，畫鼻子嘴邊用
        var fur: Float?             // 邊緣毛躁程度，預設 1
        var clip: Bool?             // 只畫在主色塊上
        var alpha: Float?
        var note: String?
        var group: String?          // 這一塊屬於哪個可以開關的部位，例如「白襪子」

        /// 一個點在貼圖上的位置，0–1 是貼圖的範圍
        func place(_ q: [Float], in r: (Float, Float, Float, Float)) -> CGPoint {
            var a = q[0], b = q[1]
            if space == "front" {
                let d = simd_normalize(V3(sqrt(max(0.0004, 0.0384 - a * a - b * b)), a, b))
                a = atan2(d.y, d.x) * 180 / .pi; b = asin(d.z) * 180 / .pi
            }
            return CGPoint(x: CGFloat((a - r.0) / (r.1 - r.0)), y: CGFloat((b - r.2) / (r.3 - r.2)))
        }
    }
    var id: String
    var name: String
    var order: Int?
    var colors: [String: String]    // 一定要有 base、main
    var eye: String
    var nose: String
    var earInner: String
    var yarn: String
    var shapes: [Shape]
    /// 這隻貓的體型；沒寫就是標準體型。使用者在面板調的值由 Settings.dressed 蓋上去
    var physique: Physique?
    /// 關掉不畫的部位（Shape.group 的名稱）
    var hidden: [String]?

    static let parts = ["torso", "head", "legFL", "legFR", "legHL", "legHR", "tail", "earL", "earR"]
    /// 各部位貼圖的座標範圍 [a 起, a 迄, b 起, b 迄]，要跟 Shader 的 coatUV 一致
    static func range(_ part: Int) -> (Float, Float, Float, Float) {
        switch part {
        case 0: return (-0.1, 1.5, -180, 180)
        case 1: return (-180, 180, -90, 90)
        case 7, 8: return (0, 1, -1, 1)
        default: return (0, 1, -180, 180)
        }
    }
    static let texSize = 1024

    static func rgb(_ hex: String) -> V3 {
        let v = UInt32(hex.replacingOccurrences(of: "#", with: ""), radix: 16) ?? 0xFF00FF
        return V3(Float((v >> 16) & 255), Float((v >> 8) & 255), Float(v & 255)) / 255
    }
    func cg(_ name: String, _ alpha: Float = 1) -> CGColor {
        let c = Coat.rgb(colors[name] ?? "#FF00FF")
        return CGColor(srgbRed: CGFloat(c.x), green: CGFloat(c.y), blue: CGFloat(c.z), alpha: CGFloat(alpha))
    }

    private static func noise(_ i: Int) -> Float {
        let s = sin(Float(i) * 127.1 + 311.7) * 43758.5453; return (s - floor(s)) * 2 - 1
    }

    /// 平滑曲線（Catmull-Rom）經過每個點，再加上毛邊
    private static func path(_ p: [CGPoint], closed: Bool, fur: CGFloat) -> CGPath {
        let n = p.count, path = CGMutablePath()
        guard n > 1 else { return path }
        var out: [CGPoint] = []
        for i in 0..<(closed ? n : n - 1) {
            func at(_ k: Int) -> CGPoint { closed ? p[(k + n) % n] : p[max(0, min(n - 1, k))] }
            let a = at(i - 1), b = at(i), c = at(i + 1), d = at(i + 2)
            let steps = max(2, Int(hypot(c.x - b.x, c.y - b.y) / 7))
            for s in 0..<steps {
                let t = CGFloat(s) / CGFloat(steps), t2 = t * t, t3 = t2 * t
                func f(_ a: CGFloat, _ b: CGFloat, _ c: CGFloat, _ d: CGFloat) -> CGFloat {
                    0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (3 * b - a - 3 * c + d) * t3)
                }
                out.append(CGPoint(x: f(a.x, b.x, c.x, d.x), y: f(a.y, b.y, c.y, d.y)))
            }
        }
        if !closed { out.append(p[n - 1]) }
        if fur > 0 && closed {
            let m = out.count, src = out
            for i in 0..<m {
                let a = src[(i + m - 1) % m], b = src[(i + 1) % m], l = max(hypot(b.x - a.x, b.y - a.y), 0.001)
                let k = CGFloat(noise(i)) * fur * (i % 2 == 0 ? 1 : -0.6)
                out[i].x += -(b.y - a.y) / l * k; out[i].y += (b.x - a.x) / l * k
            }
        }
        path.addLines(between: out); if closed { path.closeSubpath() }
        return path
    }

    /// 畫某個部位的花紋貼圖
    func paint(_ part: Int) -> CGContext {
        let n = Coat.texSize, s = CGFloat(n), r = Coat.range(part)
        let ctx = CGContext(data: nil, width: n, height: n, bitsPerComponent: 8, bytesPerRow: n * 4,
                            space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        ctx.setFillColor(cg("base")); ctx.fill(CGRect(x: 0, y: 0, width: s, height: s))
        var mains = CGMutablePath()
        for sh in shapes where sh.part == Coat.parts[part] && !(hidden ?? []).contains(sh.group ?? "") {
            func map(_ q: [Float]) -> CGPoint { let p = sh.place(q, in: r); return CGPoint(x: p.x * s, y: p.y * s) }
            ctx.saveGState()
            if sh.clip == true { ctx.addPath(mains); ctx.clip() }
            if let pts = sh.pts, pts.count > 2 {
                let p = Coat.path(pts.map(map), closed: true, fur: CGFloat(sh.fur ?? 1) * 7)
                ctx.addPath(p); ctx.setFillColor(cg(sh.color, sh.alpha ?? 1)); ctx.fillPath()
                if sh.color == "main" { let m = CGMutablePath(); m.addPath(mains); m.addPath(p); mains = m }
            } else if let l = sh.line, l.count > 1 {
                ctx.addPath(Coat.path(l.map(map), closed: false, fur: 0))
                ctx.setLineCap(.round); ctx.setLineJoin(.round); ctx.setLineWidth(CGFloat(sh.width ?? 0.02) * 800)
                ctx.setStrokeColor(cg(sh.color, sh.alpha ?? 1)); ctx.strokePath()
            }
            ctx.restoreGState()
        }
        return ctx
    }

    func texture(_ device: MTLDevice, _ queue: MTLCommandQueue) -> MTLTexture? {
        let n = Coat.texSize, d = MTLTextureDescriptor()
        d.textureType = .type2DArray; d.pixelFormat = .rgba8Unorm; d.width = n; d.height = n
        d.arrayLength = Coat.parts.count; d.mipmapLevelCount = 7; d.usage = .shaderRead; d.storageMode = .shared
        guard let t = device.makeTexture(descriptor: d) else { return nil }
        for i in 0..<Coat.parts.count {
            let ctx = paint(i)
            // ctx 釋放後 data 就失效，要包住整個複製過程
            withExtendedLifetime(ctx) {
                guard let data = ctx.data else { return }
                t.replace(region: MTLRegionMake2D(0, 0, n, n), mipmapLevel: 0, slice: i, withBytes: data, bytesPerRow: n * 4, bytesPerImage: n * n * 4)
            }
        }
        guard let cb = queue.makeCommandBuffer(), let b = cb.makeBlitCommandEncoder() else { return nil }
        b.generateMipmaps(for: t); b.endEncoding(); cb.commit(); cb.waitUntilCompleted()
        return t
    }

    static func loadAll() -> [Coat] {
        var dirs: [URL] = []
        if let i = CommandLine.arguments.firstIndex(of: "--cats"), i + 1 < CommandLine.arguments.count {
            dirs.append(URL(fileURLWithPath: CommandLine.arguments[i + 1]))
        }
        if let r = Bundle.main.resourceURL { dirs.append(r.appendingPathComponent("cats")) }
        for d in dirs {
            let cats = load(from: d); if !cats.isEmpty { return cats }
        }
        return []
    }
    /// 讀一個資料夾裡所有的貓；壞掉的檔案略過，不影響其他隻
    static func load(from folder: URL) -> [Coat] {
        let files = (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)) ?? []
        var cats: [Coat] = []
        for f in files where f.pathExtension == "json" {
            do { cats.append(try JSONDecoder().decode(Coat.self, from: Data(contentsOf: f))) }
            catch { FileHandle.standardError.write("讀不了 \(f.lastPathComponent)：\(error)\n".data(using: .utf8)!) }
        }
        return cats.sorted { ($0.order ?? 99, $0.id) < ($1.order ?? 99, $1.id) }
    }
}
