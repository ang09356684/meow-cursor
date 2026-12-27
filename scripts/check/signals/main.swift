import AppKit
// 判斷「全螢幕看影片」和「遠端控制」的檢查，由 scripts/check.sh 編譯執行。不開視窗、不動滑鼠。
// 資料照 2026-12-27 在 macOS 26.6 上實際看到的格式寫
func ok(_ b: Bool, _ s: String) { print(b ? "OK" : "NG", s) }
func wake(_ type: String, _ who: String = "Google Chrome", for pid: Int? = nil, level: Int = 255) -> [String: Any] {
    var a: [String: Any] = ["AssertType": type, "Process Name": who, "AssertLevel": level]; if let p = pid { a["AssertionOnBehalfOfPID"] = p }; return a
}
func space(_ id: String, _ type: Int, _ pid: Any? = nil) -> [String: Any] { var c: [String: Any] = ["type": type]; if let p = pid { c["pid"] = p }; return ["Display Identifier": id, "Current Space": c] }

typealias V = DesktopVideo
ok(V.keepingAwake([10: [wake("PreventUserIdleDisplaySleep")]]) == [10], "播影片：記在播放的程式名下")
ok(V.keepingAwake([10: [wake("NoDisplaySleepAssertion")]]) == [10], "舊名稱也認得")
ok(V.keepingAwake([10: [wake("PreventUserIdleDisplaySleep", level: 0)]]).isEmpty, "已經關掉的不算")
ok(V.keepingAwake([1: [wake("PreventUserIdleSystemSleep", "caffeinate")], 2: [wake("InternalPreventDisplaySleep", "powerd")], 3: [wake("UserIsActive", "WindowServer")]]).isEmpty, "只是不讓電腦睡眠的不算")
ok(V.sounding([406: [wake("PreventUserIdleSystemSleep", "coreaudiod", for: 77)]]) == [77], "聲音服務代為登記：算在出聲音的程式頭上")
ok(V.owners([space("A", 4, 10), space("B", 0)], display: "A") == [10] && V.owners([space("A", 4, 10), space("B", 0)], display: "B").isEmpty, "兩個螢幕：只看滑鼠在的那一個")
ok(V.owners([space("Main", 4, 10)], display: "A") == [10], "螢幕共用空間：只有一筆 Main 也找得到")
ok(V.owners([space("A", 4, [10, 11])], display: "A") == [10, 11], "分割畫面：兩個程式都算")
ok(V.owners([space("A", 4)], display: "A").isEmpty && V.owners([], display: nil).isEmpty, "切換途中沒有程式、什麼都沒有：不收")
_ = V.playing(at: NSEvent.mouseLocation)   // 第一次要載入系統的東西，不算
let t0 = CFAbsoluteTimeGetCurrent(); var seen = false; for _ in 0..<100 { seen = V.playing(at: NSEvent.mouseLocation) }
let each = (CFAbsoluteTimeGetCurrent() - t0) * 10
ok(each < 2, String(format: "真的問系統：一次 %.2f ms，現在%@", each, seen ? "正在全螢幕播影片" : "沒有在全螢幕播影片"))

typealias R = DesktopRemote
ok(["UURemoteServer", "screensharingd", "ScreensharingAgent", "AnyDesk", "RustDesk", "TeamViewer_Desktop", "remoting_me2me_host"].allSatisfy(R.isHost), "認得常見的遠端軟體")
ok(!["ScreenSharingSubscriber", "Finder", "Meow Cursor", "LinearMouse", "BetterMouse", ""].contains(where: R.isHost), "一般程式和滑鼠工具不會誤認")
var log: [Bool] = []; var r: R!; r = R { log.append(r.active) }
let who: (pid_t) -> String = { $0 == 5 ? "UURemoteServer" : "LinearMouse" }
r.moved(by: 0, now: 1, name: who); r.moved(by: 6, now: 2, name: who); ok(!r.active && log.isEmpty, "自己的滑鼠、滑鼠工具：游標照樣藏著")
r.moved(by: 5, now: 3, name: who); r.moved(by: 5, now: 3.1, name: who); ok(r.active && log == [true], "遠端在動：游標要出現，只通知一次")
r.moved(by: 0, now: 3.3, name: who); ok(r.active, "剛動完馬上碰到自己的滑鼠：先不切換")
r.moved(by: 0, now: 4, name: who); ok(!r.active && log == [true, false], "回到自己的滑鼠：再藏起來")
r.moved(by: 5, now: 5, name: who); r.stop(); ok(!r.active, "停止後回到原狀")
let t1 = CFAbsoluteTimeGetCurrent(), all = R.running(), hosts = all.map(R.name).filter(R.isHost)
ok(all.count > 50 && all.map(R.name).contains { !$0.isEmpty }, String(format: "看一次執行中的程式：%d 個，%.1f ms，遠端軟體：%@", all.count, (CFAbsoluteTimeGetCurrent() - t1) * 1000, hosts.isEmpty ? "沒有" : hosts.joined(separator: "、")))
