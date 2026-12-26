import AppKit
// 卡死保護的檢查，由 scripts/check.sh 編譯執行。不藏游標、不開視窗。
// 重點是兩件事：真的卡住一定會結束；沒有卡住絕對不能誤判。
if CommandLine.arguments.contains("--hang") {   // 子程序：用正式的設定，故意卡死
    let g = DesktopGuard(); g.start()
    DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { while true { usleep(100_000) } }
    RunLoop.main.run()
}
func ok(_ b: Bool, _ s: String) { print(b ? "OK" : "NG", s) }
_ = NSApplication.shared   // 選單與對話框的執行模式要先登記
final class Flag { private let l = NSLock(); private var n = 0; func hit() { l.lock(); n += 1; l.unlock() }; var count: Int { l.lock(); defer { l.unlock() }; return n } }
func trial(_ body: (DesktopGuard) -> Void) -> Int { let f = Flag(), g = DesktopGuard(interval: 0.1, limit: 5) { f.hit() }; g.start(); body(g); g.stop(); return f.count }
func spin(_ sec: Double, _ mode: RunLoop.Mode = .default) {
    let end = Date().addingTimeInterval(sec), t = Timer(timeInterval: 0.02, repeats: true) { _ in }; RunLoop.main.add(t, forMode: mode)
    while Date() < end { RunLoop.main.run(mode: mode, before: end) }; t.invalidate()
}
ok(trial { _ in spin(2) } == 0, "正常執行：不會誤判")
ok(trial { _ in spin(1.5, .eventTracking) } == 0, "開著選單：不會誤判")
ok(trial { _ in spin(1.5, .modalPanel) } == 0, "開著對話框：不會誤判")
ok(trial { _ in for _ in 0..<5 { usleep(300_000); spin(0.25) } } == 0, "反覆卡頓但會恢復：不會誤判")
ok(trial { _ in usleep(1_000_000) } == 1, "一直卡住：會觸發，而且只觸發一次")
ok(trial { g in g.stop(); usleep(1_000_000) } == 0, "游標已經還原（暫停、鎖定）：不監看")
ok(trial { g in g.stop(); g.start(); g.start(); spin(1) } == 0, "停止後再開始、重複開始：正常")

// 整個程序被暫停再恢復，跟睡眠喚醒一樣：不能誤判
let me = getpid(), waker = Process(); waker.executableURL = URL(fileURLWithPath: "/bin/sh")
waker.arguments = ["-c", "sleep 0.3; kill -STOP \(me); sleep 2; kill -CONT \(me)"]
let t0 = Date(); ok(trial { _ in try! waker.run(); spin(3.5) } == 0, String(format: "整個程序暫停 2 秒再恢復：不會誤判（共 %.1f 秒）", Date().timeIntervalSince(t0)))

// 正式設定：真的卡死，看多久會結束
let p = Process(); p.executableURL = URL(fileURLWithPath: CommandLine.arguments[0]); p.arguments = ["--hang"]
let t1 = Date(); try! p.run()
while p.isRunning, Date().timeIntervalSince(t1) < 15 { usleep(50_000) }
let sec = Date().timeIntervalSince(t1), ended = !p.isRunning
if p.isRunning { kill(p.processIdentifier, SIGKILL) }
p.waitUntilExit()
ok(ended && p.terminationReason == .uncaughtSignal && p.terminationStatus == 9 && sec < 8, String(format: "真的卡死：%.1f 秒後自己結束", sec))
