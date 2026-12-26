import Foundation
import os

/// 卡死保護。主執行緒卡住時游標會一直藏著，使用者什麼都點不了；
/// 所以在背景每秒問一次，連續幾次沒回應就結束自己，程序一消失系統就會還原游標。
final class DesktopGuard {
    private let interval: Double, limit: Int, stuck: () -> Void
    private let queue = DispatchQueue(label: "local.catcursor.guard", qos: .userInteractive)
    // 以下只在 queue 上讀寫
    private var timer: DispatchSourceTimer?, answered = true, misses = 0

    /// 數「幾次沒回應」而不是量時間：睡眠或整個程序被暫停時計時器也跟著停，醒來才不會誤判
    init(interval: Double = 1, limit: Int = 5, stuck: @escaping () -> Void = DesktopGuard.quit) {
        self.interval = interval; self.limit = limit; self.stuck = stuck
    }
    func start() {
        queue.sync {
            guard timer == nil else { return }
            answered = true; misses = 0
            let t = DispatchSource.makeTimerSource(queue: queue)
            t.schedule(deadline: .now() + interval, repeating: interval, leeway: .milliseconds(Int(interval * 100)))
            t.setEventHandler { [weak self] in self?.tick() }
            t.resume(); timer = t
        }
    }
    func stop() { queue.sync { timer?.cancel(); timer = nil } }

    private func tick() {
        guard answered else {
            misses += 1
            if misses >= limit { timer?.cancel(); timer = nil; stuck() }
            return
        }
        answered = false; misses = 0
        DispatchQueue.main.async { [weak self] in self?.queue.async { self?.answered = true } }
    }

    /// 不走正常的結束流程：那要靠已經卡住的主執行緒
    static func quit() {
        Logger(subsystem: "local.catcursor", category: "guard").fault("main thread stuck, quitting to give the cursor back")
        kill(getpid(), SIGKILL)
    }
}
