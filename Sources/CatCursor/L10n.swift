import Foundation

/// 介面支援的語言。rawValue 就是 locales/<語言>.lproj 的名稱，也是存進設定的值。
/// 新增一種語言：多一個資料夾、這裡多一個 case，再到 PanelType 挑手寫字型。
enum Language: String, CaseIterable, Identifiable {
    case zh = "zh-Hant", hans = "zh-Hans", en, ja, th, ko, es
    var id: String { rawValue }
    /// 用自己的文字寫，看不懂現在的介面也找得到
    var name: String {
        switch self { case .zh: return "繁體中文"; case .hans: return "简体中文"; case .en: return "English"; case .ja: return "日本語"; case .th: return "ไทย"; case .ko: return "한국어"; case .es: return "Español" }
    }

    /// 照使用者的語言順序挑第一個有支援的，都沒有就用英文。中文看用哪種字：台灣、香港、澳門是繁體，中國、新加坡是簡體
    static func match(_ preferred: [String]) -> Language {
        preferred.lazy.compactMap { p in
            let l = Locale.Language(identifier: p), code = l.languageCode?.identifier ?? ""
            return Language(rawValue: code == "zh" ? "zh-\(l.script?.identifier ?? "")" : code)
        }.first ?? .en
    }
    /// 系統的語言。在系統設定替這個 app 單獨指定的語言也算在裡面，改了要重開才會變
    static let system = match(Locale.preferredLanguages)
}

/// 介面文字。翻譯放在 locales/<語言>.lproj/Localizable.strings，程式裡只寫鍵。
enum L10n {
    /// 使用者選的語言；nil 是跟著系統。由 Settings 設定
    static var choice: Language?
    static var language: Language { choice ?? .system }

    /// 打包後在 app 的 Resources，開發時在專案的 locales
    static let folder: URL? = {
        var places = [Bundle.main.resourceURL]
        if let i = CommandLine.arguments.firstIndex(of: "--cats"), i + 1 < CommandLine.arguments.count {
            places.append(URL(fileURLWithPath: CommandLine.arguments[i + 1]).deletingLastPathComponent().appendingPathComponent("locales"))
        }
        places.append(URL(fileURLWithPath: "locales"))
        return places.compactMap { $0 }.first { FileManager.default.fileExists(atPath: file(.zh, in: $0).path) }
    }()
    private static func file(_ l: Language, in folder: URL) -> URL { folder.appendingPathComponent("\(l.rawValue).lproj/Localizable.strings") }
    static let tables: [Language: [String: String]] = Dictionary(uniqueKeysWithValues: Language.allCases.map { l in
        (l, folder.flatMap { NSDictionary(contentsOf: file(l, in: $0)) } as? [String: String] ?? [:])
    })
    /// 沒翻到的先用中文；連中文都沒有就是 nil
    static func find(_ key: String) -> String? { tables[language]?[key] ?? tables[.zh]?[key] }
}

/// 查介面文字，參數照順序填進 %@。查不到時直接顯示鍵，一眼就看得出漏了哪一個
func tr(_ key: String, _ args: String...) -> String {
    let s = L10n.find(key) ?? key
    return args.isEmpty ? s : String(format: s, arguments: args.map { $0 as NSString })
}

extension Coat {
    /// 基本毛色的名稱。使用者取的名字不翻譯
    var kind: String { tr("coat.\(id)") }
    /// 花色開關的名稱。照片做的貓可能有自己取的，查不到就用原本的字
    static func marking(_ group: String) -> String { L10n.find("marking.\(group)") ?? group }
}
