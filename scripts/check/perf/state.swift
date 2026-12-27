import AppKit

extension Same {
    /// 桌面層該收起、該還原游標時有沒有做到。貓放在螢幕外，畫面上看不到東西；用法：scripts/check/perf.sh same state（約 12 秒）
    static func state(_ start: Same, _ coat: Coat) throws -> Never {
        var s = start
        // 測的時候會藏系統游標。貓正在跑、游標本來就藏著才測，使用者才不會突然找不到滑鼠
        guard DesktopCursor.visible == false else { print("請先打開 Meow Cursor 再測，免得系統游標突然不見"); exit(2) }
        let app = NSApplication.shared; app.setActivationPolicy(.accessory)
        func spin(_ sec: Double) { RunLoop.main.run(until: Date().addingTimeInterval(sec)) }
        let d = Desktop(renderer: try Renderer(), brain: Brain()); d.coat = coat
        var watching = false
        d.readPointer = { CGPoint(x: -9000, y: -9000) }; d.pointerOnly = true; d.isBlocked = { false }; d.isWatching = { _ in watching }
        DispatchQueue.main.asyncAfter(deadline: .now() + 30) { print("NG 逾時"); exit(3) }
        d.start(); spin(0.3); s.ok(!d.suspended && d.cursor.hidden, "平常：貓在，系統游標藏著")
        s.ok(!d.cursor.meddles, "藏好之後，不能再改別的程式的游標")
        watching = true; spin(0.8); s.ok(d.suspended && !d.cursor.hidden, "全螢幕播影片：貓收起，系統游標還原")
        watching = false; spin(0.8); s.ok(!d.suspended && d.cursor.hidden, "影片停了：貓回來")

        let far: (pid_t) -> String = { _ in "UURemoteServer" }
        d.remote.moved(by: 5, now: 1, name: far); spin(0.7); s.ok(!d.suspended && !d.cursor.hidden, "遠端控制：系統游標看得到，貓還在")
        d.remote.moved(by: 0, now: 9, name: far); s.ok(d.cursor.hidden, "換回自己的滑鼠：再藏起來")

        var over = false
        d.isCovered = { id, p in over || DesktopCover.covered(id, at: p) }; spin(0.7); s.ok(d.cursor.hidden, "沒被蓋住：系統游標藏著")
        over = true; spin(0.7); s.ok(!d.suspended && !d.cursor.hidden, "貓被蓋住：系統游標看得到")
        over = false; spin(0.7); s.ok(d.cursor.hidden, "沒被蓋住了：再藏起來")
        d.markerStyle = .arrow; s.ok(!d.suspended && !d.cursor.hidden, "選「箭頭」：系統游標看得到，貓還在")
        spin(0.7); s.ok(!d.cursor.hidden, "過一會兒還是看得到")
        d.markerStyle = .laser; s.ok(d.cursor.hidden, "換回雷射點：再藏起來"); s.ok(!d.cursor.meddles, "再藏一次之後也一樣")

        // 不看 sharingType：改回來之後系統讀到的還是舊的，要真的拍一張才準
        let wins = app.windows.compactMap { $0 as? DesktopWindow }
        for w in wins { w.backgroundColor = .systemRed }
        func seen() -> [Bool] { spin(0.3); return wins.map(Self.shot) }
        s.ok(seen() == [true, true], "預設：貓和標記都拍得到")
        d.hiddenFromCapture = true; s.ok(seen() == [false, false], "開關打開：都拍不到")
        d.hiddenFromCapture = false; s.ok(seen() == [true, true], "再關掉：又拍得到")

        s.ok(!Desktop.delicate(.arrow, own: false) && !Desktop.delicate(.busy, own: false), "一般箭頭：有毛線球")
        s.ok(Desktop.delicate(.hand, own: false) && Desktop.delicate(.image, own: false) && Desktop.delicate(.arrow, own: true), "手指、文字、自己的面板：沒有毛線球")
        s.ok(Desktop.ringed(.hand, .move) && Desktop.ringed(.hand, .pawL) && !Desktop.ringed(.hand, .drag) && !Desktop.ringed(.arrow, .move), "手指：移動和點一下時外面有一圈，推滑桿時沒有")
        // 角落放一個幾乎透明的小視窗，約半秒：在自己的視窗裡拖不畫毛線球
        let b = NSScreen.main!.visibleFrame, corner = CGPoint(x: b.minX + 20, y: b.minY + 20), box = NSRect(x: b.minX, y: b.minY, width: 40, height: 40)
        s.ok(!Desktop.ownWindow(at: corner), "別人的視窗、桌面：不算自己的")
        let own = NSPanel(contentRect: box, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        own.backgroundColor = NSColor(white: 0.5, alpha: 0.06); own.isOpaque = false; own.hasShadow = false; own.level = .floating; own.ignoresMouseEvents = false
        own.orderFrontRegardless(); spin(0.4); s.ok(Desktop.ownWindow(at: corner), "控制面板這種自己的視窗：認得")
        let cat = DesktopWindow(above: 0); cat.setFrame(box, display: false); cat.orderFrontRegardless(); own.orderOut(nil); spin(0.2)
        s.ok(!Desktop.ownWindow(at: corner), "貓的視窗：不算")
        s.ok(!DesktopCover.covered(cat.windowNumber, at: corner), "真的問系統：在最上面"); cat.orderOut(nil); spin(0.2)
        s.ok(DesktopCover.covered(cat.windowNumber, at: corner), "真的問系統：視窗被藏起來")

        d.remote.moved(by: 5, now: 20, name: far); d.stop(); s.ok(!d.cursor.hidden && !d.remote.active, "停止：系統游標還原")
        finish(s)
    }
    /// 拍自己的視窗，看左上角有沒有顏色。拍自己的不需要螢幕錄製權限
    private static func shot(_ w: NSWindow) -> Bool {
        typealias Shot = @convention(c) (CGRect, UInt32, UInt32, UInt32) -> Unmanaged<CGImage>?
        guard let f = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGWindowListCreateImage"),
              let im = unsafeBitCast(f, to: Shot.self)(.null, 8, UInt32(w.windowNumber), 1)?.takeRetainedValue() else { return false }
        return bytes(im)[3] > 0
    }
}
