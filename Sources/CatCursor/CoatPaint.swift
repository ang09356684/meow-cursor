import CoreGraphics
import Foundation
import simd

/// 用畫筆畫的花紋。畫好的存成跟其他花紋一樣的封閉輪廓（Coat.Shape），匯出後別台電腦、舊版和 Windows 版都讀得懂。
enum CoatPaint {
    /// 畫筆可以用的毛色；這隻貓原本沒有的，用到時才加進去
    static let colors = ["base", "main", "orange", "dark", "light", "smudge"]
    static let spare = ["orange": "#DE9A56", "dark": "#55575F", "light": "#EDBE88", "smudge": "#8A919C"]
    /// 筆的半徑（1 是貓的站高）
    static let sizes: ClosedRange<Float> = 0.006...0.12, size: Float = 0.03

    // MARK: 座標：花紋的數字 ↔ 貼圖的像素

    private static let side = CGFloat(Coat.texSize)
    static func pixel(_ a: Float, _ b: Float, _ part: Int) -> CGPoint {
        let r = Coat.canvas(part); return CGPoint(x: CGFloat((a - r.0) / (r.1 - r.0)) * side, y: CGFloat((b - r.2) / (r.3 - r.2)) * side)
    }
    private static func number(_ p: CGPoint, _ part: Int) -> [Float] {
        let r = Coat.canvas(part)
        /// 只留看得出差別的位數，檔案才不會太大
        func round(_ v: Float, _ span: Float) -> Float { let k: Float = span > 10 ? 10 : 10_000; return (v * k).rounded() / k }
        return [round(r.0 + Float(p.x / side) * (r.1 - r.0), r.1 - r.0), round(r.2 + Float(p.y / side) * (r.3 - r.2), r.3 - r.2)]
    }

    // MARK: 一筆

    /// 正在畫的這一筆。每個部位各是一塊合併好的範圍
    struct Stroke {
        let color: String
        private(set) var areas: [Int: CGPath] = [:]
        init(color: String) { self.color = color }
        var isEmpty: Bool { areas.isEmpty }
        mutating func add(_ dabs: [(part: Int, ring: [CGPoint])]) {
            for (part, all) in Dictionary(grouping: dabs, by: \.part) {
                let p = CGMutablePath()
                for d in all { p.addPath(CoatPaint.closed(CoatPaint.area(d.ring) < 0 ? d.ring.reversed() : d.ring)) }
                areas[part] = areas[part].map { $0.union(p, using: .winding) } ?? p.normalized(using: .winding)
            }
        }
        /// 從畫面上的一點畫到另一點，回傳有沒有畫到貓。from 是 nil 就只點一下
        @discardableResult mutating func drag(_ skin: CoatSkin, from: V2?, to: V2, radius: Float) -> Bool {
            let a = from ?? to, n = from == nil ? 1 : min(400, max(1, Int((simd_length(to - a) / (radius * 0.25)).rounded(.up))))
            let dabs = (1...n).flatMap { i in skin.hit(a + (to - a) * (Float(i) / Float(n))).map { skin.dab($0, radius) } ?? [] }
            if !dabs.isEmpty { add(dabs) }
            return !dabs.isEmpty
        }
        /// 放開滑鼠前先給大貓看的樣子
        var shapes: [Coat.Shape] { areas.keys.sorted().flatMap { CoatPaint.shapes(areas[$0]!, $0, color) } }
    }

    /// 把一筆加到畫過的花紋上。蓋住的拿掉、同色又相連的合成一塊，畫再久也不會越積越多
    static func add(_ s: Stroke, to painted: [Coat.Shape]) -> [Coat.Shape] {
        var all = painted
        for (part, area) in s.areas.sorted(by: { $0.key < $1.key }) {
            let name = Coat.parts[part]; var area = area
            var layers = all.filter { $0.part == name }.map { (shape: $0, path: outline($0, part)) }
            all.removeAll { $0.part == name }
            for i in layers.indices.reversed() where layers[i].shape.color == s.color && layers[i].path.intersects(area) {
                // 上面還壓著別的顏色就不能合併，不然那個顏色會被蓋掉
                let mine = layers[i].path
                if layers[(i + 1)...].contains(where: { $0.shape.color != s.color && $0.path.intersects(mine) }) { continue }
                area = area.union(layers[i].path, using: .winding); layers.remove(at: i)
            }
            // 從最上面往下看，已經被蓋到看不見的就不留，同一塊地方一直改也不會越積越多
            var cover = area, kept: [Coat.Shape] = []
            for l in layers.reversed() {
                if cover.boundingBoxOfPath.intersects(l.path.boundingBoxOfPath), contours(l.path.subtracting(cover, using: .winding)).allSatisfy({ abs(CoatPaint.area($0)) < 12 }) { continue }
                kept.append(l.shape); cover = cover.union(l.path, using: .winding)
            }
            all += kept.reversed() + shapes(area, part, s.color)
        }
        return all
    }
    /// 還能不能再畫。跟匯入時的上限一致，畫太多會存得出去、對方卻讀不進來
    static func full(_ c: Coat) -> Bool {
        c.shapes.count > CatFile.maxShapes - 24 || c.shapes.reduce(0) { $0 + ($1.pts?.count ?? $1.line?.count ?? 0) } > CatFile.maxPoints - 2_000
    }

    // MARK: 範圍 ↔ 花紋

    private static func outline(_ s: Coat.Shape, _ part: Int) -> CGPath {
        // 用畫出來的曲線，不用原本的點：一再合併時邊緣才不會越縮越小
        Coat.path((s.pts ?? []).map { pixel($0[0], $0[1], part) }, closed: true, fur: 0).normalized(using: .winding)
    }
    static func closed(_ p: [CGPoint]) -> CGPath { let c = CGMutablePath(); c.addLines(between: p); c.closeSubpath(); return c }
    static func area(_ p: [CGPoint]) -> CGFloat {
        var a: CGFloat = 0; for i in p.indices { let q = p[(i + 1) % p.count]; a += p[i].x * q.y - q.x * p[i].y }; return a / 2
    }
    static func contours(_ p: CGPath) -> [[CGPoint]] {
        var out: [[CGPoint]] = [], c: [CGPoint] = []
        func end() { if c.count > 2 { out.append(c) }; c = [] }
        p.applyWithBlock { e in
            switch e.pointee.type {
            case .moveToPoint: end(); c = [e.pointee.points[0]]
            case .addLineToPoint: c.append(e.pointee.points[0])
            case .closeSubpath: end()
            default: break   // 全部都是直線，不會有曲線
            }
        }
        end(); return out
    }
    static func shapes(_ p: CGPath, _ part: Int, _ color: String) -> [Coat.Shape] {
        p.componentsSeparated(using: .winding).flatMap { solid($0, 0) }.map { ring in
            Coat.Shape(part: Coat.parts[part], color: color, pts: even(ring).map { number($0, part) }, fur: 0, brush: true)
        }
    }
    /// 花紋只能是沒有洞的一塊。中間有洞就從洞切成兩半，兩半疊一點才不會有縫
    private static func solid(_ p: CGPath, _ depth: Int) -> [[CGPoint]] {
        let all = contours(p).sorted { abs(area($0)) > abs(area($1)) }
        guard let outer = all.first, abs(area(outer)) > 4 else { return [] }
        guard let hole = all.dropFirst().first(where: { abs(area($0)) > 20 }), depth < 12 else { return [outer] }
        let x = (hole.map(\.x).min()! + hole.map(\.x).max()!) / 2, b = p.boundingBoxOfPath.insetBy(dx: -4, dy: -4)
        return [CGRect(x: b.minX, y: b.minY, width: x + 6 - b.minX, height: b.height), CGRect(x: x - 6, y: b.minY, width: b.maxX - x + 6, height: b.height)].flatMap { half in
            p.intersection(CGPath(rect: half, transform: nil), using: .winding).componentsSeparated(using: .winding).flatMap { solid($0, depth + 1) }
        }
    }
    /// 沿著輪廓等距取點，畫的時候會再連成平滑的曲線
    private static func even(_ p: [CGPoint]) -> [CGPoint] {
        var length: CGFloat = 0; for i in p.indices { let q = p[(i + 1) % p.count]; length += hypot(q.x - p[i].x, q.y - p[i].y) }
        let n = max(10, Int((length / 9).rounded())), gap = length / CGFloat(n)
        var out: [CGPoint] = [], next: CGFloat = 0, gone: CGFloat = 0
        for i in p.indices {
            let a = p[i], b = p[(i + 1) % p.count], l = hypot(b.x - a.x, b.y - a.y)
            while next < gone + l, out.count < n { let t = (next - gone) / max(l, 1e-6); out.append(CGPoint(x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t)); next += gap }
            gone += l
        }
        return out
    }
}
