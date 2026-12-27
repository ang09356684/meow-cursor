import AppKit
import SwiftUI

// 面板測試。由 scripts/check/panel.sh 執行：panel --cats <cats> <項目> <暫存資料夾>
setvbuf(stdout, nil, _IOLBF, 0)
alarm(120)   // 卡住就自己結束，panel.sh 會算成沒過
quiet()
RunLoop.main.add(watcher, forMode: .common)

L10n.choice = .zh   // 測試照中文名稱找按鈕，不管系統是什麼語言
let cats = Coat.loadAll(), renderer = try! Renderer()
MainActor.assumeIsolated {
    switch CommandLine.arguments[3] {
    case "actions": actionsPage()
    case "keys": keyboard()
    case "shape": shapePage()
    case "coat": coatPage()
    case "strip": manyCats()
    case "window": controlPanel()
    case "colors": colours()
    case "fit": framing()
    case "play": playback()
    case "language": languages()
    case "welcome": firstCat()
    case "share": sharing()
    case "paint": painting()
    case "zoom": zooming()
    case "brush": brushwork()
    case "eyes": oddEyes()
    case "collar": collar()
    case "startup": startingUp()
    default: ok(false, "沒有這個項目：\(CommandLine.arguments[3])")
    }
}
watch(); ok(seen.isEmpty, seen.isEmpty ? "畫面上沒有出現東西，沒有搶焦點" : "打擾到使用者：\(seen.sorted())")
print("完成")
