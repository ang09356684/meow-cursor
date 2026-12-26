import Foundation

/// 體型：一組相對於標準骨架的倍率，1 = 標準。只影響 Rig 與 Shader，動作和花紋不用跟著改。
struct Physique: Codable, Equatable {
    var head: Float = 1, eye: Float = 1, ear: Float = 1, earSpread: Float = 1
    var neck: Float = 1, length: Float = 1, girth: Float = 1
    var leg: Float = 1, legThick: Float = 1
    var tail: Float = 1, tailThick: Float = 1

    struct Field: Identifiable {
        let id: String, title: String, path: WritableKeyPath<Physique, Float>, range: ClosedRange<Float>
    }
    struct Group: Identifiable { let id: String, fields: [Field] }
    /// 控制面板照這個順序排滑桿；存檔與 cats/<id>.json 的 "physique" 用 id 當欄位名
    static let groups = [
        Group(id: "頭", fields: [
            Field(id: "head", title: "頭大小", path: \.head, range: 0.8...1.3),
            Field(id: "eye", title: "眼睛大小", path: \.eye, range: 0.75...1.2),
            Field(id: "ear", title: "耳朵大小", path: \.ear, range: 0.6...1.4),
            Field(id: "earSpread", title: "耳朵開合", path: \.earSpread, range: 0.6...1.2)]),
        Group(id: "身體", fields: [
            Field(id: "neck", title: "脖子長度", path: \.neck, range: 0.85...1.35),
            Field(id: "length", title: "身體長度", path: \.length, range: 0.8...1.3),
            Field(id: "girth", title: "胖瘦", path: \.girth, range: 0.8...1.5)]),
        Group(id: "腿和尾巴", fields: [
            Field(id: "leg", title: "腿長", path: \.leg, range: 0.7...1.3),
            Field(id: "legThick", title: "腿粗細", path: \.legThick, range: 0.75...1.4),
            Field(id: "tail", title: "尾巴長度", path: \.tail, range: 0.4...1.3),
            Field(id: "tailThick", title: "尾巴粗細", path: \.tailThick, range: 0.7...1.6)]),
    ]
    static let fields = groups.flatMap(\.fields)

    init() {}
    /// 少寫的欄位用 1，超出範圍或壞掉的值拉回來
    init(from d: Decoder) throws {
        let v = try d.singleValueContainer().decode([String: Float].self)
        for f in Physique.fields { if let x = v[f.id], x.isFinite { self[keyPath: f.path] = min(f.range.upperBound, max(f.range.lowerBound, x)) } }
    }
    func encode(to e: Encoder) throws {
        var c = e.singleValueContainer()
        try c.encode(Dictionary(uniqueKeysWithValues: Physique.fields.map { ($0.id, self[keyPath: $0.path]) }))
    }
}
