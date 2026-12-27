import Foundation

/// 貓咪檔（.meowcat）：一隻貓存成一個檔，傳給別人匯入就能用。
/// 內容是 JSON，跟 cats/<id>.json 同一種格式再加 format，沒有圖片，也沒有 Mac 專用的東西。做法見 docs/11_share_cats.md。
enum CatFile {
    static let ext = "meowcat", version = 1
    /// 檔案是別人給的，先擋掉會畫很久或畫壞的。黑糖、粉圓是 4–8 KB、不到 300 點、線長不到 90
    static let maxBytes = 2_000_000, maxShapes = 300, maxPoints = 20_000, maxLength = 1_500.0, maxGroups = 16
    enum Problem: Error { case unreadable, notCat, newer }

    private struct Sheet: Encodable {
        let cat: Coat
        enum Key: CodingKey { case format }
        func encode(to e: Encoder) throws { try cat.encode(to: e); var c = e.container(keyedBy: Key.self); try c.encode(version, forKey: .format) }
    }
    private struct Head: Decodable { var format: Int? }

    /// 只留長相：編號和排序是各人自己的；花紋的備註會提到照片，不傳出去
    static func plain(_ coat: Coat) throws -> Data {
        var c = coat; c.id = "cat"; c.order = nil
        for i in c.shapes.indices { c.shapes[i].note = nil }
        if c.hidden?.isEmpty == true { c.hidden = nil }
        let e = JSONEncoder(); e.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        return try e.encode(Sheet(cat: c))
    }
    /// 要存成檔案的內容。先自己讀一次，確定對方也讀得進去
    static func data(_ coat: Coat) throws -> Data { let d = try plain(coat); _ = try read(d, named: coat.name); return d }

    static func read(_ file: URL) throws -> Coat {
        guard let h = try? FileHandle(forReadingFrom: file) else { throw Problem.unreadable }
        defer { try? h.close() }
        let d: Data
        do { d = try h.read(upToCount: maxBytes + 1) ?? Data() } catch { throw Problem.unreadable }   // 空的檔會讀到 nil
        return try read(d, named: file.deletingPathExtension().lastPathComponent)
    }
    static func read(_ data: Data, named file: String) throws -> Coat {
        guard data.count <= maxBytes, let head = try? JSONDecoder().decode(Head.self, from: data) else { throw Problem.notCat }
        guard head.format ?? 1 <= version else { throw Problem.newer }
        guard var c = try? JSONDecoder().decode(Coat.self, from: data), sound(c) else { throw Problem.notCat }
        c.name = CatLibrary.clean(c.name, or: CatLibrary.clean(file, or: "?"))
        for i in c.shapes.indices { c.shapes[i].note = nil }
        return c
    }

    private static func sound(_ c: Coat) -> Bool {
        let words = [c.name] + c.colors.keys + (c.hidden ?? []) + c.shapes.compactMap(\.group)
        guard c.colors["base"] != nil, c.colors["main"] != nil, c.colors.count <= 20, (c.colors.values + [c.eye, c.eyeR ?? c.eye, c.nose, c.earInner, c.yarn, c.collar ?? c.yarn, c.bellColor ?? c.yarn]).allSatisfy(Coat.isHex),
              c.shapes.count <= maxShapes, c.groups.count <= maxGroups, words.allSatisfy({ $0.utf8.count <= 200 }) else { return false }
        func within(_ v: Float?, _ r: ClosedRange<Float>) -> Bool { v.map(r.contains) ?? true }
        var points = 0, length = 0.0
        for s in c.shapes {
            guard let part = Coat.parts.firstIndex(of: s.part), c.colors[s.color] != nil, s.space == nil || s.space == "front",
                  within(s.width, 0...1), within(s.fur, 0...5), within(s.alpha, 0...1) else { return false }
            for list in [s.pts, s.line].compactMap({ $0 }) {
                points += list.count
                guard points <= maxPoints, list.allSatisfy({ $0.count == 2 }) else { return false }
                let p = list.map { s.place($0, in: Coat.range(part)) }
                guard p.allSatisfy({ (-2...3).contains($0.x) && (-2...3).contains($0.y) }) else { return false }
                for i in p.indices { let a = p[i], b = p[(i + 1) % p.count]; length += hypot(a.x - b.x, a.y - b.y) }
            }
        }
        return length <= maxLength
    }
}
