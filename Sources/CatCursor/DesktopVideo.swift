import AppKit
import IOKit.pwr_mgt

/// 滑鼠所在的螢幕是不是正在全螢幕播影片。不需要權限，沒有全螢幕時問一次約 0.1 ms。
/// 要兩件事都成立：那個螢幕現在是某個程式的全螢幕，而且同一個程式正要求系統不要關螢幕。
/// 只看視窗大小不行：有瀏海的 Mac 上，最大化和全螢幕的視窗一樣大。
enum DesktopVideo {
    private typealias GetInt = @convention(c) () -> Int32
    private typealias CopySpaces = @convention(c) (Int32) -> Unmanaged<CFArray>?
    private static func sym<T>(_ n: String, _ t: T.Type) -> T? {
        dlsym(UnsafeMutableRawPointer(bitPattern: -2), n).map { unsafeBitCast($0, to: t) }
    }
    private static let connection = sym("CGSMainConnectionID", GetInt.self)
    private static let copySpaces = sym("CGSCopyManagedDisplaySpaces", CopySpaces.self)
    /// 系統的播放元件不會要求不要關螢幕，只查得到它在出聲音。這兩個 app 全螢幕又有聲音，就當作在播影片
    private static let players: Set<String> = ["com.apple.QuickTimePlayerX", "com.apple.TV"]

    static func playing(at p: CGPoint) -> Bool {
        // 大部分時候沒有全螢幕，問到這裡就結束
        guard let c = connection?(), let spaces = copySpaces?(c)?.takeRetainedValue() as? [[String: Any]], spaces.contains(where: full) else { return false }
        let here = owners(spaces, display: display(at: p))
        var d: Unmanaged<CFDictionary>?
        guard !here.isEmpty, IOPMCopyAssertionsByProcess(&d) == kIOReturnSuccess, let all = d?.takeRetainedValue() as? [NSNumber: [[String: Any]]] else { return false }
        let awake = keepingAwake(all), loud = sounding(all)
        return here.contains { pid in
            awake.contains(pid) || loud.contains(pid) && NSRunningApplication(processIdentifier: pid)?.bundleIdentifier.map(players.contains) == true
        }
    }

    // MARK: 看懂系統給的資料。跟系統分開，才能直接測

    /// 要求不要關螢幕的程式
    static func keepingAwake(_ all: [NSNumber: [[String: Any]]]) -> Set<pid_t> {
        pids(all) { ["PreventUserIdleDisplaySleep", "NoDisplaySleepAssertion"].contains($0["AssertType"] as? String) }
    }
    /// 正在出聲音的程式：由系統的聲音服務代為登記
    static func sounding(_ all: [NSNumber: [[String: Any]]]) -> Set<pid_t> {
        pids(all) { $0["Process Name"] as? String == "coreaudiod" && $0["AssertionOnBehalfOfPID"] != nil }
    }
    private static func pids(_ all: [NSNumber: [[String: Any]]], _ want: ([String: Any]) -> Bool) -> Set<pid_t> {
        var r = Set<pid_t>()
        for (pid, list) in all { for a in list where (a["AssertLevel"] as? Int ?? 255) != 0 && want(a) { r.insert((a["AssertionOnBehalfOfPID"] as? NSNumber ?? pid).int32Value) } }
        return r
    }
    private static func full(_ s: [String: Any]) -> Bool { (s["Current Space"] as? [String: Any])?["type"] as? Int == 4 }
    /// 那個螢幕現在是哪個程式的全螢幕；分割畫面會有兩個，一般桌面是空的
    static func owners(_ spaces: [[String: Any]], display: String?) -> [pid_t] {
        // 關掉「顯示器有單獨的空間」時只有一筆，名稱是 Main
        guard let s = spaces.first(where: { $0["Display Identifier"] as? String == display }) ?? spaces.first(where: { $0["Display Identifier"] as? String == "Main" }),
              full(s), let now = s["Current Space"] as? [String: Any] else { return [] }
        return (now["pid"] as? [NSNumber] ?? [now["pid"] as? NSNumber].compactMap { $0 }).map(\.int32Value)
    }
    private static func display(at p: CGPoint) -> String? {
        guard let s = NSScreen.screens.first(where: { NSMouseInRect(p, $0.frame, false) }),
              let n = s.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? CGDirectDisplayID,
              let u = CGDisplayCreateUUIDFromDisplayID(n)?.takeRetainedValue() else { return nil }
        return CFUUIDCreateString(nil, u) as String
    }
}
