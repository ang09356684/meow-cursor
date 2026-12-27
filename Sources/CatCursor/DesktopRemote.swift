import AppKit

/// 有人用遠端桌面控制這台 Mac 時，系統游標不能藏：有些遠端軟體看到游標藏著，就不送滑鼠位置了。
/// 看的是「移動滑鼠的是哪個程式」，只有裝了遠端軟體、而且它正在執行時才會監聽。不需要權限。
final class DesktopRemote {
    /// 被控制的那一端的程式名稱，小寫，比對開頭
    static let hosts = ["uuremote", "screensharingd", "screensharingagent", "remoting_", "chromeremotedesktop", "teamviewer", "anydesk", "rustdesk",
                        "todesk", "sunlogin", "awesun", "parsec", "splashtop", "srstreamer", "sunshine", "jump desktop connect", "nxnode", "vncserver", "vncagent"]
    static func isHost(_ name: String) -> Bool { let n = name.lowercased(); return hosts.contains { n.hasPrefix($0) } }

    /// 現在是遠端在移動滑鼠
    private(set) var active = false { didSet { if active != oldValue { changed() } } }
    private let changed: () -> Void
    private var monitor: Any?, lastRemote = -Double.infinity, lastLook = -Double.infinity, names: [pid_t: Bool] = [:]

    init(changed: @escaping () -> Void) { self.changed = changed }
    func stop() { if let m = monitor { NSEvent.removeMonitor(m) }; monitor = nil; names = [:]; lastLook = -Double.infinity; active = false }

    /// 每 5 秒看一次有沒有遠端軟體在執行，有才監聽滑鼠
    func look(now: Double) {
        guard now - lastLook >= 5 else { return }
        lastLook = now; names = [:]
        let here = Self.running().contains { Self.isHost(Self.name($0)) }
        if here, monitor == nil {
            monitor = NSEvent.addGlobalMonitorForEvents(matching: [.mouseMoved, .leftMouseDragged]) { [weak self] e in
                guard let s = self, let g = e.cgEvent else { return }
                s.moved(by: pid_t(truncatingIfNeeded: g.getIntegerValueField(.eventSourceUnixProcessID)), now: e.timestamp)
            }
        } else if !here, monitor != nil { stop(); lastLook = now }
    }
    /// 滑鼠動了一次。pid 是 0 表示真的滑鼠或觸控板
    func moved(by pid: pid_t, now: Double, name: (pid_t) -> String = DesktopRemote.name) {
        if pid > 0 {
            let host = names[pid] ?? Self.isHost(name(pid)); names[pid] = host
            if host { lastRemote = now; active = true }
        } else if active, now - lastRemote > 0.5 { active = false }   // 兩邊同時在動時不要一直切換
    }

    static func running() -> [pid_t] {
        var l = [pid_t](repeating: 0, count: Int(proc_listallpids(nil, 0)) + 64)
        let n = proc_listallpids(&l, Int32(l.count * MemoryLayout<pid_t>.size))
        return Array(l.prefix(Int(max(0, n))))
    }
    static func name(_ pid: pid_t) -> String {
        var b = [CChar](repeating: 0, count: Int(MAXPATHLEN) * 4)
        guard proc_name(pid, &b, 64) > 0 else { return "" }
        let n = String(cString: b)
        // macOS 自己的 Siri 服務也叫 parsecd，每台 Mac 都有，不是遠端軟體 Parsec
        if n == "parsecd", proc_pidpath(pid, &b, UInt32(b.count)) > 0, String(cString: b).hasPrefix("/System/") { return "" }
        return n
    }
}
