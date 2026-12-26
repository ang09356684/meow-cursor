import Foundation

/// 動作試播：每個動作叫什麼、怎麼觸發、演多久、預覽用的姿勢。Animations.swift 有改時只要改這個檔。
struct PanelAction: Identifiable {
    let mode: Mode, title: String, trigger: String
    /// 預覽演幾秒
    let length: Float
    /// 貼紙縮圖取第幾秒、貓朝哪
    let still: Float, yaw: Float
    var id: Mode { mode }
}

enum PanelMotion {
    struct Row: Identifiable { let title: String; let actions: [PanelAction]; var id: String { title } }

    private static func deg(_ d: Float) -> Float { d * .pi / 180 }
    static let rows: [Row] = [
        Row(title: "按一下", actions: [
            PanelAction(mode: .pawL, title: "左手拍", trigger: "左鍵", length: 0.9, still: 0.2, yaw: deg(-52)),
            PanelAction(mode: .pawR, title: "右手拍", trigger: "右鍵", length: 0.9, still: 0.2, yaw: deg(-128)),
            PanelAction(mode: .both, title: "張開雙手", trigger: "中鍵", length: 1.4, still: 0.5, yaw: deg(-78)),
            PanelAction(mode: .drag, title: "推毛線球", trigger: "按住拖曳", length: 2.6, still: 0.4, yaw: deg(-35)),
        ]),
        Row(title: "動一動", actions: [
            PanelAction(mode: .roll, title: "滾成球", trigger: "滾輪", length: 1.8, still: 0.80, yaw: deg(-62)),
            PanelAction(mode: .meow, title: "喵一聲", trigger: "調音量", length: 0.9, still: 0.4, yaw: deg(-65)),
            PanelAction(mode: .purr, title: "呼嚕轉圈", trigger: "輕輕晃", length: 2.1, still: 0.3, yaw: deg(-110)),
            PanelAction(mode: .dizzy, title: "轉暈倒下", trigger: "用力晃", length: 2.7, still: 1.3, yaw: deg(-120)),
            PanelAction(mode: .load, title: "眼睛轉圈", trigger: "系統忙碌", length: 3.2, still: 0.1, yaw: deg(-80)),
        ]),
        Row(title: "放著不動", actions: [
            PanelAction(mode: .sit, title: "坐下", trigger: "停下來", length: 2.6, still: 0, yaw: deg(-60)),
            PanelAction(mode: .groom, title: "理毛", trigger: "坐一會兒", length: 3.0, still: 1.0, yaw: deg(-55)),
            PanelAction(mode: .lie, title: "趴下", trigger: "再久一點", length: 2.6, still: 0, yaw: deg(-130)),
            PanelAction(mode: .sleep, title: "睡著", trigger: "放著不管", length: 3.6, still: 0, yaw: deg(-55)),
            PanelAction(mode: .stretch, title: "伸懶腰", trigger: "睡醒時", length: 1.4, still: 0.6, yaw: deg(-150)),
        ]),
    ]
    /// 沒在演的時候：站著
    static let idle = PanelAction(mode: .move, title: "站著", trigger: "", length: 0, still: 0, yaw: deg(-36))
    static func action(_ m: Mode) -> PanelAction? { rows.lazy.flatMap(\.actions).first { $0.mode == m } }

    /// 某個動作演到第 t 秒的姿勢
    static func pose(_ mode: Mode, t: Float, time: Float, blink: Float = 0) -> Pose {
        var c = AnimContext(); c.time = time; c.blink = blink
        switch mode {
        case .move: return Anim.stand(c)
        case .pawL, .pawR: c.press = 1; return Anim.paw(c, t: t, left: mode == .pawL)
        case .both: return Anim.both(c, t: t)
        case .drag: c.moving = 1; c.gait = t * 1.8; return Anim.drag(c)
        case .load: return Anim.load(c)
        case .roll: c.spin = t * 7; return Anim.roll(c)
        case .meow: return Anim.meow(c, t: t)
        case .purr: return Anim.purr(c, t: t)
        case .dizzy: return Anim.dizzy(c, t: t)
        case .sit: return Anim.sit(c)
        case .groom: return Anim.groom(c, t: t)
        case .lie: return Anim.lie(c)
        case .sleep: return Anim.sleep(c)
        case .stretch: return Anim.stretch(c, t: t)
        }
    }
    /// 拖曳時毛線球的位置（貓座標）
    static let ballAt = AnimContext().target + V3(0.12, 0, 0)

    static func effect(_ mode: Mode) -> Effect.Kind? {
        switch mode {
        case .purr: return .hearts
        case .sleep: return .zzz
        case .meow: return .meow
        case .dizzy: return .stars
        case .load: return .loadDots
        default: return nil
        }
    }
}
