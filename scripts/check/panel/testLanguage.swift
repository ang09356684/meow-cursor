import AppKit

/// 只放在記憶體的 UserDefaults
final class Memo: UserDefaults {
    var kept: [String: Any] = [:]
    override func set(_ v: Any?, forKey k: String) { kept[k] = v }
    override func object(forKey k: String) -> Any? { kept[k] }
    override func data(forKey k: String) -> Data? { kept[k] as? Data }
}

/// 翻譯檔有沒有漏、換語言後整個面板和選單有沒有跟著換、長的字有沒有把版面擠歪
@MainActor func languages() {
    let zh = L10n.tables[.zh]!
    func holes(_ s: String) -> [String] { s.matches(of: #/%(\d\$)?@/#).map { String($0.0) }.sorted() }

    // 翻譯檔
    for l in Language.allCases {
        let t = L10n.tables[l]!, gap = Set(zh.keys).symmetricDifference(t.keys).sorted(), wrong = zh.keys.filter { holes(zh[$0]!) != holes(t[$0] ?? "") || (t[$0] ?? "").isEmpty }.sorted()
        ok(!t.isEmpty && gap.isEmpty && wrong.isEmpty, "\(l.name) \(t.count) 條翻譯，沒有漏，%@ 的數量也對 \(gap + wrong)")
        let plist = NSDictionary(contentsOf: L10n.folder!.appendingPathComponent("\(l.rawValue).lproj/InfoPlist.strings"))
        ok(plist?["CFBundleDisplayName"] as? String == "Meow Cursor" && t["app.name"] == "Meow Cursor", "\(l.name) app 名稱都是 Meow Cursor")
    }

    let kept = L10n.tables[.hans]!.filter { k, v in let m = NSMutableString(string: v); CFStringTransform(m, nil, "Hant-Hans" as CFString, false); return m as String != v }
    ok(kept.isEmpty, "简体中文裡沒有繁體字 \(kept)")

    // 程式用到的鍵。固定的從原始碼找，會變的照資料列出來
    var used = Set<String>(), left: [String] = []
    for f in try! FileManager.default.contentsOfDirectory(atPath: "Sources/CatCursor") where f.hasSuffix(".swift") {
        for (n, line) in try! String(contentsOfFile: "Sources/CatCursor/\(f)", encoding: .utf8).components(separatedBy: "\n").enumerated() {
            let code = line.replacing(#/(^|[^:])\/\/.*$/#, with: "")
            for m in code.matches(of: #/tr\(([^)]*)/#) { for k in String(m.1).matches(of: #/"([a-z][A-Za-z.]*)"/#) { used.insert(String(k.1)) } }
            if ["App.swift", "CatLibrary.swift", "ControlPanel.swift", "Desktop.swift", "Marker.swift", "Physique.swift", "Settings.swift"].contains(f) || f.hasPrefix("Panel"),
               code.contains(#/"[^"]*\p{Han}[^"]*"/#), !code.contains("麻糬") { left.append("\(f):\(n + 1)") }
        }
    }
    ok(left.isEmpty, "介面程式裡沒有寫死的中文 \(left)")
    for a in actions { used.formUnion(["action.\(a.mode.rawValue)", "trigger.\(a.mode.rawValue)"]) }
    func use(_ head: String, _ ids: [String]) { used.formUnion(ids.map { "\(head).\($0)" }) }
    use("row", PanelMotion.rows.map(\.id)); use("preset", PanelPreset.all.map(\.id)); use("shape", Physique.fields.map(\.id)); use("shape.group", Physique.groups.map(\.id))
    use("facing", PanelFacing.allCases.map(\.rawValue)); use("marker", MarkerStyle.allCases.map { "\($0)" }); use("tone", ["hue", "saturation", "brightness"])
    use("paint.view", PanelLook.allCases.map(\.rawValue)); use("eyes", EyeSide.allCases.map { "\($0)" }); use("swatch", ["bell"]); use("collar", CollarWear.allCases.map { "\($0)" }); use("edit", ["undo", "cut", "copy", "paste", "selectAll"])
    let pages = PanelPage.allCases.map(\.rawValue); use("tab", pages); use("hint", pages); use("hint", pages.map { $0 + ".paused" })
    use("coat", CoatTemplates.all.map(\.id)); use("marking", CoatTemplates.all.flatMap(\.groups)); use("swatch", (CoatTemplates.all + cats).flatMap(\.swatches).map(\.id))
    for tones in [CatPalette.fur, CatPalette.eye, CatPalette.skin, CatPalette.yarn] { use("color", tones.map(\.name)) }
    used.insert("meow")
    ok(used.subtracting(zh.keys).isEmpty, "\(used.count) 個用到的鍵都有翻譯 \(used.subtracting(zh.keys).sorted())")
    ok(Set(zh.keys).subtracting(used).isEmpty, "沒有用不到的翻譯 \(Set(zh.keys).subtracting(used).sorted())")

    // README：每種語言一份，名稱跟翻譯檔一樣，圖和連結沒有斷
    let base = URL(fileURLWithPath: "."), files = Language.allCases.map { $0 == .en ? "README.md" : "README.\($0.rawValue).md" }
    var shape: [String] = []   // 圖和檔案的順序，每份都要跟第一份一樣
    // 最上面的下載連結直接給檔案，網址有版本號：發新版時每一份都要改
    func version(_ f: String, _ r: Regex<(Substring, Substring)>) -> String { ((try? String(contentsOf: base.appendingPathComponent(f), encoding: .utf8)) ?? "").firstMatch(of: r).map { String($0.1) } ?? "?" }
    let mac = version("scripts/build.sh", #/VERSION="([^"]+)"/#), win = version("windows/Directory.Build.props", #/<Version>([^<]+)</#)
    let zips = ["/releases/download/v\(mac)/Meow-Cursor-\(mac).zip)", "/releases/download/v\(win)/Meow-Cursor-\(win)-Windows-x64.zip)"]
    for (l, f) in zip(Language.allCases, files) {
        let s = (try? String(contentsOf: base.appendingPathComponent(f), encoding: .utf8)) ?? "", t = L10n.tables[l]!, lines = s.components(separatedBy: "\n")
        let names = actions.map { "action.\($0.mode.rawValue)" } + CoatTemplates.all.map { "coat.\($0.id)" } + pages.map { "tab.\($0)" } + ["cat.add", "startup"]
        let gap = names.compactMap { t[$0] }.filter { !s.contains($0) }; ok(!s.isEmpty && gap.isEmpty, "\(f)：動作、毛色、分頁的名稱跟介面一樣 \(gap)")
        // GitHub 的標題連結：小寫，拿掉標點，空格換成 -
        let heads = Set(lines.filter { $0.hasPrefix("#") }.map { $0.replacing(#/^#+ /#, with: "").lowercased().replacing(#/[^\p{L}\p{M}\p{N}_\- ]/#, with: "").replacing(" ", with: "-") })
        let links = s.matches(of: #/(?:\]\(|src=")([^)"]+)[)"]/#).map { String($0.1) }.filter { !$0.hasPrefix("http") }
        let cut = links.filter { $0.hasPrefix("#") ? !heads.contains(String($0.dropFirst())) : !FileManager.default.fileExists(atPath: $0) }
        let plain = links.filter { !$0.hasPrefix("#") && !$0.hasPrefix("README") }.map { $0.replacing("panel/\(l.rawValue)-", with: "panel/").replacing("paint/\(l.rawValue).gif", with: "paint/") }
        if shape.isEmpty { shape = plain }
        ok(!plain.isEmpty && plain == shape && cut.isEmpty && Set(links).isSuperset(of: files.filter { $0 != f }) && lines[0].contains("**\(l.name)**"), "\(f)：圖和連結都在、順序跟其他份一樣，連得到其他 \(files.count - 1) 種語言 \(cut)")
        ok(zips.allSatisfy(s.contains), "\(f)：下載連結是現在的版本（Mac \(mac)、Windows \(win)）")
    }

    // 跟著系統
    let cases: [([String], Language)] = [(["zh-Hant-TW"], .zh), (["zh-TW"], .zh), (["zh-HK"], .zh), (["zh-Hans-CN"], .hans), (["zh-CN"], .hans), (["zh-Hans-HK", "en-HK"], .hans), (["en-GB"], .en), (["ja-JP"], .ja), (["th-TH"], .th), (["ko-KR"], .ko), (["es-MX"], .es), (["fr-FR", "es-ES"], .es), (["fr-FR"], .en), ([], .en)]
    let off = cases.filter { Language.match($0.0) != $0.1 }; ok(off.isEmpty, "\(cases.count) 種系統語言都對到該用的 \(off)")

    // 面板：從語言按鈕換，每一頁都看過
    let folder = temp.appendingPathComponent("cats"), library = CatLibrary(builtIn: cats, folder: folder), c = try! library.add(calico, name: "麻糬")
    let b = Bench(library), s = b.settings, han = #/[\u{4E00}-\u{9FFF}]/#; s.language = .zh; pump(0.1)
    func look(_ l: Language, _ page: String) {
        b.straight("\(l.rawValue)-\(page)")
        let all = b.parts.filter { !$0.label.isEmpty }, names = library.cats.map(\.name)
        let edge = all.filter { $0.frame.minX < -1 || $0.frame.maxX > PanelView.size.width + 1 || $0.frame.maxY > PanelView.size.height + 1 }.map(\.label)
        ok(edge.isEmpty, "\(l.name) \(page)：都在面板裡面 \(edge)")
        // 貓名是使用者取的，拿掉再看有沒有漏翻的中文
        guard l != .zh, l != .hans, l != .ja else { return }
        let missed = all.map { p in names.reduce(p.label) { $0.replacingOccurrences(of: $1, with: "") } }.filter { $0.contains(han) }
        ok(missed.isEmpty, "\(l.name) \(page)：沒有漏翻的字 \(missed)")
    }
    for l in Language.allCases.filter({ $0 != .zh }) + [.zh] {
        NSMenu.popped = nil; b.tap(tr("language"))
        guard let m = NSMenu.popped, let i = m.items.firstIndex(where: { $0.title == l.name }) else { ok(false, "語言選單沒有\(l.name)"); continue }
        ok(m.items.filter { $0.state == .on }.map(\.title) == [L10n.language.name], "語言選單勾在現在的語言")
        m.performActionForItem(at: i); ok(s.language == l && L10n.language == l && b.has(tr("tab.actions")) && b.has(tr("pause")), "換成\(l.name)，面板馬上跟著換")
        s.catID = "momo"; b.tap(tr("tab.actions")); look(l, tr("tab.actions"))
        // 記號占左欄的上面兩列，四個開關填滿其他格子。名稱或說明太長會換行，那一列就會變高。每列 44，量到的上下左右各多 3
        let flips = [["effects"], ["rest", "capture", "startup"]].map { $0.compactMap { b[tr($0)]?.frame } }, cells = flips.flatMap { $0 }
        ok(flips.map(\.count) == [1, 3] && cells.allSatisfy { $0.height < 51 && abs($0.width - cells[0].width) < 1 } && flips.allSatisfy { c in c.allSatisfy { abs($0.minX - c[0].minX) < 1 } } && flips[0].map(\.minY) == flips[1].dropFirst(2).map(\.minY),
           "\(l.name)：四個開關都放得下、對得齊 \(cells.map { "\(Int($0.minX)),\(Int($0.minY)) \(Int($0.width))×\(Int($0.height))" })")
        let high = b[tr("capture")]?.frame.height ?? 0; s.marker = .arrow; pump(0.1)
        ok(abs((b[tr("capture")]?.frame.height ?? 0) - high) < 1 && b.parts.contains { $0.label.contains(tr("capture.note.arrow")) || $0.label == tr("capture") }, "\(l.name)：選箭頭時，截圖的說明換一句，也放得下"); s.marker = .laser; pump(0.1)
        b.tap(tr("tab.shape")); look(l, tr("tab.shape"))
        s.catID = c.id; pump(0.1); b.tap(tr("tab.coat")); look(l, tr("tab.coat"))
        b.tap(tr("swatch.named", tr("swatch.eye"))); look(l, tr("swatch.eye"))
        let row = (EyeSide.allCases.map(\.spoken) + [tr("tone.reset")]).compactMap { b[$0]?.frame }
        ok(row.count == 4 && zip(row, row.dropFirst()).allSatisfy { $0.maxX <= $1.minX } && row.allSatisfy { $0.height < 60 }, "\(l.name)：兩眼、左眼、右眼、還原排成一列，沒有疊在一起 \(row.map { "\(Int($0.minX))–\(Int($0.maxX))×\(Int($0.height))" })")
        b.tap(tr("swatch.named", tr("swatch.collar"))); look(l, tr("swatch.collar"))
        let worn = (CollarWear.allCases.map(\.title) + [tr("tone.reset")]).compactMap { b[$0]?.frame }
        ok(worn.count == 4 && zip(worn, worn.dropFirst()).allSatisfy { $0.maxX <= $1.minX } && worn.allSatisfy { $0.height < 60 }, "\(l.name)：不戴、項圈、加鈴鐺、還原排成一列，沒有疊在一起 \(worn.map { "\(Int($0.minX))–\(Int($0.maxX))×\(Int($0.height))" })")
        b.tap(tr("delete.cat")); ok(b.has(tr("delete.named", c.name)), "\(l.name) 刪除會先問"); look(l, tr("delete")); b.tap(tr("cancel"))
        b.tap(tr("cat.add")); pump(0.1); look(l, tr("cat.add")); b.tap(tr("cancel")); b.tap(tr("tab.actions"))
    }
    NSMenu.popped = nil; b.tap(tr("language")); NSMenu.popped?.performActionForItem(at: 0); ok(s.language == nil && L10n.language == .system, "選跟隨系統"); b.close()

    // 選單列
    let t = Settings(store: nil), panel = ControlPanel(library: library, renderer: renderer, settings: t) { _ in }; t.language = .en; pump(0.1)
    let menu = FakeItem.last!.menu!; menu.delegate?.menuNeedsUpdate?(menu)
    ok(menu.items.suffix(6).map(\.title) == ["Pause and Use the Normal Pointer", "Open Control Panel…", "Open at Login", "Language", "", "Quit"], "選單列選單換成英文 \(menu.items.suffix(6).map(\.title))")
    ok(FakeItem.last!.fake.toolTip == "墨墨 is your pointer", "圖示說明換成英文，貓名不翻譯"); panel.show(); pump(0.2)
    let mine = { app.windows.filter(\.isVisible).map(\.title) }; ok(mine().contains("Meow Cursor"), "面板打開了")
    let sub = menu.items[menu.items.count - 3].submenu!; sub.performActionForItem(at: sub.items.firstIndex { $0.title == "日本語" }!); pump(0.1)
    ok(t.language == .ja && FakeItem.last!.fake.toolTip == L10n.tables[.ja]!["status.working"]!.replacingOccurrences(of: "%@", with: "墨墨") && mine().contains("Meow Cursor"), "從選單列換成日文，圖示說明跟著換，視窗還開著、名稱不變 \(FakeItem.last!.fake.toolTip ?? "")"); app.windows.forEach { if $0.title == "Meow Cursor" { $0.performClose(nil) } }
    let d = try! library.add(CoatTemplates.all[0], name: ""); ok(d.name == "白猫", "沒取名字的貓，用現在語言的毛色名稱：\(d.name)")

    // 存檔，用只放在記憶體的假設定
    let store = Memo()
    let e = Settings(store: store); e.language = .ko; ok(Settings(store: store).language == .ko && L10n.language == .ko, "選的語言會記住")
    e.language = nil; ok(Settings(store: store).language == nil && store.object(forKey: "language") == nil, "選跟隨系統就把紀錄拿掉")
    store.set("xx", forKey: "language"); ok(Settings(store: store).language == nil, "壞的語言紀錄當作跟隨系統")
}
