import AppKit

/// 貓看得到嗎。有些系統畫面會把貓藏起來或蓋住，例如編輯控制中心、鑰匙圈的密碼視窗，這時要把系統游標還原，不然什麼都看不到。
/// 只問系統視窗的順序和範圍，不看內容，不需要權限。一次約 0.3 ms，每 0.5 秒問一次。
enum DesktopCover {
    /// id 是標記的視窗，也就是我們最上面的那一個
    static func covered(_ id: Int, at p: CGPoint) -> Bool {
        guard id > 0 else { return false }
        let window = CGWindowID(id), q = CGPoint(x: p.x, y: CGDisplayBounds(CGMainDisplayID()).height - p.y)
        guard let own = list(.optionIncludingWindow, window), let above = list(.optionOnScreenAboveWindow, window) else { return false }
        return covered(own: own.first, above: above, at: q, me: getpid())
    }
    private static func list(_ o: CGWindowListOption, _ id: CGWindowID) -> [[String: Any]]? { CGWindowListCopyWindowInfo(o, id) as? [[String: Any]] }

    /// own 是我們的視窗，above 是蓋在它上面的，p 的 y 往下。幾乎透明的視窗不算
    static func covered(own: [String: Any]?, above: [[String: Any]], at p: CGPoint, me: pid_t) -> Bool {
        guard own?[kCGWindowIsOnscreen as String] as? Bool == true else { return true }
        return above.contains { w in
            guard w[kCGWindowOwnerPID as String] as? pid_t != me, w[kCGWindowAlpha as String] as? Double ?? 1 > 0.05,
                  let b = w[kCGWindowBounds as String] as? NSDictionary, let r = CGRect(dictionaryRepresentation: b) else { return false }
            return r.contains(p)
        }
    }
}
