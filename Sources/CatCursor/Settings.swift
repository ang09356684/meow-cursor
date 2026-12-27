import Foundation

/// 使用者設定，存 UserDefaults。讀到壞值就用預設。
final class Settings: ObservableObject {
    static let shared = Settings()
    /// 面板上的 100%；可以調 50% 到 200%
    static let defaultScale: Double = 87
    static let scaleRange: ClosedRange<Double> = defaultScale * 0.5...defaultScale * 2

    private enum Key {
        static let catID = "catID", scale = "scale", marker = "marker", effects = "effects", rest = "rest", capture = "capture", paused = "paused", physiques = "physiques", coats = "coatEdits", language = "language", panel = "panelSize"
    }
    /// nil 表示不存檔（截圖與測試用）
    private let store: UserDefaults?

    /// 選中的貓；空的或找不到就用第一隻
    @Published var catID = "" { didSet { store?.set(catID, forKey: Key.catID) } }
    /// 1 單位等於幾 pt
    @Published var scale: Double = Settings.defaultScale {
        didSet {
            let ok = Settings.clampScale(scale)
            if ok != scale { scale = ok } else { store?.set(scale, forKey: Key.scale) }
        }
    }
    @Published var marker: MarkerStyle = .laser { didSet { store?.set(marker.rawValue, forKey: Key.marker) } }
    @Published var effects = true { didSet { store?.set(effects, forKey: Key.effects) } }
    @Published var rest = true { didSet { store?.set(rest, forKey: Key.rest) } }
    /// 截圖、錄影、分享畫面時拍不到貓（別人也看不到指標）
    @Published var capture = false { didSet { store?.set(capture, forKey: Key.capture) } }
    /// 每隻貓各自調過的體型，沒調過的不在裡面
    @Published var physiques: [String: Physique] = [:] {
        didSet { if physiques != oldValue { store?.set(try? JSONEncoder().encode(physiques), forKey: Key.physiques) } }
    }
    /// 每隻貓各自改過的毛色，沒改過的不在裡面
    @Published var coatEdits: [String: CoatEdit] = [:] {
        didSet { if coatEdits != oldValue { store?.set(try? JSONEncoder().encode(coatEdits), forKey: Key.coats) } }
    }
    /// 介面語言；nil 是跟著系統。不存檔的那種（截圖與測試）不影響其他地方
    @Published var language: Language? { didSet { L10n.choice = language; store?.set(language?.rawValue, forKey: Key.language) } }
    /// 控制面板拉成多大，下次打開還是一樣大；nil 是沒拉過。只有視窗自己會用，不必通知別人
    var panelSize: CGSize? { didSet { if let s = panelSize, s != oldValue { store?.set([Double(s.width), Double(s.height)], forKey: Key.panel) } } }
    @Published var paused = false { didSet { store?.set(paused, forKey: Key.paused) } }

    init(store: UserDefaults? = .standard) {
        self.store = store
        guard let s = store else { return }
        // 直接寫進 Published 的儲存值，不觸發 didSet
        if let v = s.object(forKey: Key.catID) as? String, !v.isEmpty { _catID = Published(initialValue: v) }
        // 0.1 版最小可以到 36，現在的下限是 43.5：拉回範圍內就好，不要跳回 100%
        if let v = Settings.number(s.object(forKey: Key.scale)), v >= 36 { _scale = Published(initialValue: Settings.clampScale(v)) }
        if let v = (s.object(forKey: Key.marker) as? String).flatMap(MarkerStyle.init) { _marker = Published(initialValue: v) }
        if let v = Settings.bool(s.object(forKey: Key.effects)) { _effects = Published(initialValue: v) }
        if let v = Settings.bool(s.object(forKey: Key.rest)) { _rest = Published(initialValue: v) }
        if let v = Settings.bool(s.object(forKey: Key.capture)) { _capture = Published(initialValue: v) }
        if let d = s.data(forKey: Key.physiques), let v = try? JSONDecoder().decode([String: Physique].self, from: d) { _physiques = Published(initialValue: v) }
        if let d = s.data(forKey: Key.coats), let v = try? JSONDecoder().decode([String: CoatEdit].self, from: d) { _coatEdits = Published(initialValue: v) }
        if let v = (s.object(forKey: Key.language) as? String).flatMap(Language.init) { _language = Published(initialValue: v); L10n.choice = v }
        if let v = s.array(forKey: Key.panel)?.compactMap(Settings.number), v.count == 2 { panelSize = CGSize(width: v[0], height: v[1]) }
        if let v = Settings.bool(s.object(forKey: Key.paused)) { _paused = Published(initialValue: v) }
    }

    /// 套上使用者調過的體型與毛色。畫貓一律用這個結果
    func dressed(_ coat: Coat) -> Coat {
        var c = coatEdits[coat.id].map(coat.applying) ?? coat
        if let p = physiques[coat.id] { c.physique = p }; return c
    }
    /// 刪掉一隻貓時，連同牠的調整一起忘掉
    func forget(_ id: String) { physiques[id] = nil; coatEdits[id] = nil }

    static func clampScale(_ v: Double) -> Double {
        v.isFinite ? min(scaleRange.upperBound, max(scaleRange.lowerBound, v)) : defaultScale
    }

    private static func isBool(_ n: NSNumber) -> Bool { CFGetTypeID(n) == CFBooleanGetTypeID() }
    private static func number(_ v: Any?) -> Double? {
        guard let n = v as? NSNumber, !isBool(n), n.doubleValue.isFinite else { return nil }
        return n.doubleValue
    }
    private static func bool(_ v: Any?) -> Bool? {
        guard let n = v as? NSNumber, isBool(n) else { return nil }
        return n.boolValue
    }
}
