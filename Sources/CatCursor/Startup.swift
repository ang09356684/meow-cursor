import AppKit
import ServiceManagement

/// 系統的「登入項目」裡有沒有這個 app。測試和截圖用假的，不會動到這台電腦
struct LoginItem {
    let isOn: () -> Bool, set: (Bool) throws -> Void
    /// 放在「應用程式」裡才算安裝好。自己編譯的、還在下載資料夾的，不會主動登記
    var installed = true
    /// 從下載資料夾直接打開時，macOS 會改從唯讀的暫存位置執行，登記了下次也找不到
    var misplaced = false

    /// 沒登記過時系統回報的是 notFound，不是錯誤
    static var system: LoginItem {
        let app = SMAppService.mainApp, path = Bundle.main.bundlePath
        return LoginItem(isOn: { app.status == .enabled }, set: { try $0 ? app.register() : app.unregister() },
                         installed: ["/Applications/", NSHomeDirectory() + "/Applications/"].contains { path.hasPrefix($0) },
                         misplaced: path.contains("/AppTranslocation/"))
    }
    static func pretend(_ on: Bool) -> LoginItem { var now = on; return LoginItem(isOn: { now }, set: { now = $0 }) }
}

/// 開機自動啟動。使用者也能在系統設定裡移除，所以狀態一律問系統，不自己記。
final class Startup: ObservableObject {
    enum Trouble { case refused, misplaced }
    static let askedKey = "startupAsked"

    @Published private(set) var on: Bool
    /// 沒改成功的原因，面板會顯示出來
    @Published var trouble: Trouble?
    private let item: LoginItem
    /// 問系統要跨程序，平常 2 毫秒左右。萬一卡住，游標不能跟著停，所以不在主執行緒問
    private let queue = DispatchQueue(label: "startup")

    init(_ item: LoginItem) { self.item = item; on = false }
    /// 截圖與測試用
    init(pretend: Bool = true) { item = .pretend(pretend); on = pretend }

    /// app 啟動時叫一次。第一次會自動登記，只做這一次：之後不管在哪裡關掉，都不會自己再打開
    func begin(_ store: UserDefaults) {
        queue.async { [self] in
            if item.installed, !store.bool(forKey: Self.askedKey) { store.set(true, forKey: Self.askedKey); try? item.set(true) }
            read()
        }
    }
    /// 使用者可能剛在系統設定裡改過
    func refresh() { queue.async { [self] in read() } }
    private func read() { let now = item.isOn(); DispatchQueue.main.async { [self] in if on != now { on = now } } }

    /// 使用者按了開關。有沒有成功看系統最後的狀態，不看錯誤：本來就關著的再關一次也會回報錯誤
    func set(_ want: Bool) {
        trouble = nil
        if want, item.misplaced { trouble = .misplaced; return }
        on = want
        queue.async { [self] in
            try? item.set(want); let now = item.isOn()
            DispatchQueue.main.async { [self] in on = now; if now != want { trouble = .refused } }
        }
    }

    /// 是不是登入時由系統打開的，不是使用者自己打開。只有在 applicationDidFinishLaunching 裡問才準
    static var openedAtLogin: Bool {
        let e = NSAppleEventManager.shared().currentAppleEvent
        return e?.eventID == kAEOpenApplication && e?.paramDescriptor(forKeyword: keyAEPropData)?.enumCodeValue == keyAELaunchedAsLogInItem
    }
}

extension Startup.Trouble {
    var text: String { self == .misplaced ? tr("startup.move") : tr("startup.failed") }
}
