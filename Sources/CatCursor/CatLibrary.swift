import Foundation

/// 使用者在面板改過的毛色，蓋在原本的設定上；整個拿掉就還原。
struct CoatEdit: Codable, Equatable {
    var colors: [String: String] = [:]   // 欄位名見 Coat.swatches
    var hidden: [String]?                // nil = 照原本的開關
    var isEmpty: Bool { colors.isEmpty && hidden == nil }
}

extension Coat {
    struct Swatch: Identifiable, Equatable { let id: String, title: String }
    private static let titles = [("base", "底色"), ("main", "主色"), ("orange", "橘色"), ("dark", "深色花紋"), ("light", "淺色花紋"), ("smudge", "鼻子旁的斑")]
    private static let details = [("eye", "眼睛"), ("nose", "鼻子"), ("earInner", "耳朵內側"), ("yarn", "毛線球")]

    /// 這隻貓可以調的顏色，只列真的有用到的
    var swatches: [Swatch] {
        let used = Set(shapes.map(\.color)).union(["base"])
        return (Coat.titles.filter { used.contains($0.0) } + Coat.details).map { Swatch(id: $0.0, title: $0.1) }
    }
    /// 可以開關的部位，照花紋裡出現的順序
    var groups: [String] { shapes.compactMap(\.group).reduce(into: []) { if !$0.contains($1) { $0.append($1) } } }

    func color(_ id: String) -> String {
        switch id { case "eye": return eye; case "nose": return nose; case "earInner": return earInner; case "yarn": return yarn; default: return colors[id] ?? "#FF00FF" }
    }
    func applying(_ e: CoatEdit) -> Coat {
        var c = self
        for (k, v) in e.colors where Coat.isHex(v) {
            switch k { case "eye": c.eye = v; case "nose": c.nose = v; case "earInner": c.earInner = v; case "yarn": c.yarn = v; default: if c.colors[k] != nil { c.colors[k] = v } }
        }
        if let h = e.hidden { c.hidden = h }
        return c
    }
    static func isHex(_ s: String) -> Bool { s.wholeMatch(of: #/#[0-9A-Fa-f]{6}/#) != nil }

    /// 決定花紋貼圖長相的部分；不同就要重畫貼圖（眼睛、鼻子、耳朵內側是直接給 shader 的，不用重畫）
    struct Look: Equatable { let colors: [String: String], hidden: [String] }
    var look: Look { Look(colors: colors, hidden: (hidden ?? []).sorted()) }
}

/// 所有的貓：內建的（跟著 app，不能刪）加上使用者新增的（存在使用者資料夾，重新打包不會不見）。
final class CatLibrary: ObservableObject {
    static let userFolder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first?.appendingPathComponent("CatCursor/cats")
    static let nameLimit = 12

    @Published private(set) var cats: [Coat]
    private let builtIn: Set<String>, folder: URL?

    /// folder 是 nil 時只放在記憶體（截圖與測試用）
    init(builtIn: [Coat], folder: URL?) {
        self.builtIn = Set(builtIn.map(\.id)); self.folder = folder
        let mine = (folder.map(Coat.load(from:)) ?? []).filter { c in !builtIn.contains { $0.id == c.id } }
        cats = builtIn + mine
    }
    func isMine(_ id: String) -> Bool { !builtIn.contains(id) }
    subscript(id: String) -> Coat? { cats.first { $0.id == id } }

    /// 用基本毛色新增一隻，回傳新的貓
    func add(_ template: Coat, name: String) throws -> Coat {
        var c = template
        c.id = "my-" + UUID().uuidString.prefix(8).lowercased(); c.name = CatLibrary.clean(name, or: template.name)
        c.order = (cats.compactMap(\.order).max() ?? 0) + 1
        try save(c); cats.append(c); return c
    }
    func rename(_ id: String, to name: String) throws {
        guard isMine(id), let i = cats.firstIndex(where: { $0.id == id }) else { return }
        var c = cats[i]; c.name = CatLibrary.clean(name, or: c.name); try save(c); cats[i] = c
    }
    /// 設定檔移到垃圾桶，還救得回來
    func remove(_ id: String) throws {
        guard isMine(id), let i = cats.firstIndex(where: { $0.id == id }) else { return }
        if let f = file(id), FileManager.default.fileExists(atPath: f.path) { try FileManager.default.trashItem(at: f, resultingItemURL: nil) }
        cats.remove(at: i)
    }

    private func file(_ id: String) -> URL? { folder?.appendingPathComponent(id + ".json") }
    private func save(_ c: Coat) throws {
        guard let folder = folder, let f = file(c.id) else { return }
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let e = JSONEncoder(); e.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
        try e.encode(c).write(to: f, options: .atomic)
    }
    static func clean(_ name: String, or fallback: String) -> String {
        let s = name.components(separatedBy: .controlCharacters).joined().trimmingCharacters(in: .whitespacesAndNewlines)
        return s.isEmpty ? fallback : String(s.prefix(nameLimit))
    }
}
