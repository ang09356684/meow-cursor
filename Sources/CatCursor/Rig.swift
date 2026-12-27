import simd

/// 把姿勢算成 shader 要的骨架點。
struct Rig {
    static let camPitch: Float = 27 * .pi / 180
    static let sinB = sin(camPitch), cosB = cos(camPitch)
    /// 畫布中心在貓腳底上方多少（單位）
    static let canvasCenter = V2(0, 0.58)
    static let canvasSpan: Float = 2.5

    var uniforms = [V4](repeating: .zero, count: 56)
    /// 頭頂在螢幕上的位置（相對腳底，單位）
    private(set) var headScreen = V2(0, 0)

    /// 世界座標（x 右、y 遠、z 高）投影到螢幕
    static func project(_ w: V3) -> V2 { V2(w.x, w.y * sinB + w.z * cosB) }

    /// 第 i 個骨架點在螢幕上的位置（相對腳底，單位）
    func screen(_ i: Int) -> V2 {
        func v(_ i: Int) -> V3 { V3(uniforms[i].x, uniforms[i].y, uniforms[i].z) }
        return Rig.project(simd_float3x3(v(2), v(3), v(4)).transpose * (v(i) - v(5)))
    }

    static func ik(_ s: V3, _ p: V3, _ l1: Float, _ l2: Float, _ bend: V3) -> V3 {
        let d = p - s, len = max(simd_length(d), 1e-4), dir = d / len
        if len >= (l1 + l2) * 0.999 { return s + d * (l1 / (l1 + l2)) }
        let a = max(-l1, min(l1, (l1 * l1 - l2 * l2 + len * len) / (2 * len)))
        let h = sqrt(max(0, l1 * l1 - a * a))
        var n = bend - dir * simd_dot(bend, dir)
        n = simd_length(n) < 1e-4 ? V3(0, 0, 1) : simd_normalize(n)
        return s + dir * a + n * h
    }

    /// 跟另一個骨架比，畫面上最多差幾個單位（寧可多算）。同一隻貓、同樣大小才能比；時間不算，只有暈眩的眼睛用到
    func shift(from o: Rig) -> Float {
        var m: Float = 0
        for i in uniforms.indices where i > 0 {
            // 頭的方向乘上頭的半徑才是距離
            m = max(m, simd_reduce_max(abs(uniforms[i] - o.uniforms[i]) * (10...12 ~= i ? V4(0.36, 0.36, 0.36, 1) : V4(repeating: 1))))
        }
        return m
    }

    init(pose p: Pose, yaw: Float, coat: Coat, pixels: V2, unitsPerPixel upp: Float,
         ink: Float, border: Float, time: Float) {
        // ---- 整體旋轉：world = Rz(yaw) * (Rpr * (p - c) + c) + lift ----
        let c = V3(0, 0, 0.27)
        let ry = simd_quatf(angle: p.pitch, axis: V3(0, 1, 0)), rx = simd_quatf(angle: p.roll, axis: V3(1, 0, 0))
        let rpr = simd_float3x3(ry * rx)
        let rz = simd_float3x3(simd_quatf(angle: yaw + p.yaw, axis: V3(0, 0, 1)))
        let inv = rpr.transpose * rz.transpose
        let lift = V3(0, 0, p.lift)
        let t0 = c - rpr.transpose * c - inv * lift

        var u = uniforms
        u[0] = V4(pixels.x, pixels.y, upp, time)
        u[1] = V4(Rig.sinB, Rig.cosB, Rig.canvasCenter.x, Rig.canvasCenter.y)
        u[2] = V4(inv.columns.0, ink); u[3] = V4(inv.columns.1, border); u[4] = V4(inv.columns.2, 0.26)
        u[5] = V4(t0, p.eyeOpen)

        // ---- 體型（Physique）：動作照標準骨架寫，這裡換算成這隻貓的比例；全部是 1 時不改任何點 ----
        let g = p.girth, b = coat.physique ?? Physique(), ball = clamp01(g / 0.10)
        /// 縮成球時各部位的差異收回去，球才會圓；keep 是球狀時保留多少差異
        func fit(_ v: Float, _ keep: Float = 0) -> Float { 1 + (v - 1) * (1 - ball * (1 - keep)) }
        let H = fit(b.head, 0.3), W = fit(b.girth, 0.4), L = fit(b.leg), B = fit(b.length), N = fit(b.neck), TH = b.legThick
        let source = p; var p = source
        // 腿長、胖瘦：站著時身體跟著升降，趴著時只讓開變胖的厚度
        func rise(_ z: Float, _ top: Float) -> Float { (L - 1) * max(0, min(z, top) - 0.06) * smooth(0.13, 0.17, z) + 0.12 * (W - 1) * (1 - smooth(0.16, 0.32, z)) }
        p.hip.z += rise(p.hip.z, 0.45); p.chest.z += rise(p.chest.z, 0.42)
        // 身體長度：前半身不動（手要拍得到點擊點），往後、往上延伸
        let longer = (source.chest - source.hip) * (B - 1)
        p.hip.x -= longer.x; p.hip.y -= longer.y
        if longer.z > 0 { p.chest.z += longer.z } else { p.hip.z -= longer.z }
        let dHip = p.hip - source.hip, dChest = p.chest - source.chest, free = 1 - clamp01(p.pin)
        // 腳掌：踩地的不動，舉起來的跟著身體；胖的貓腳站開一點
        func paw(_ q: V3, _ d: V3, _ free: Float, _ side: Float) -> V3 {
            q + V3(d.x, d.y + side * 0.04 * (W - 1) * free, d.z * smooth(0.10, 0.35, q.z) * free)
        }
        p.pawFL = paw(p.pawFL, dChest, free, 1); p.pawFR = paw(p.pawFR, dChest, free, -1)
        p.pawHL = paw(p.pawHL, dHip, 1, 1); p.pawHR = paw(p.pawHR, dHip, 1, -1)
        // 脖子拉長一點，後頸的花紋才不會被頭擋住；縮成球時不拉。頭變大時也往外移，下巴才不會埋進胸口
        let neckDir = simd_normalize(source.head - source.chest + V3(1e-4, 0, 0))
        let neck = neckDir * (0.045 * clamp01(1 - g * 12) + 0.35 * (N - 1) + 0.12 * (H - 1))
        p.head += dChest + V3(0, 0, 0.17 * (H - 1) * (1 - smooth(0.25, 0.45, source.head.z)))

        // ---- 脊椎 ----
        var mid = (p.hip + p.chest) * 0.5
        let sd = simd_normalize(p.chest - p.hip + V3(1e-4, 0, 0))
        let up = simd_normalize(simd_cross(sd, V3(0, 1, 0))), left = simd_cross(up, sd)
        mid += up * p.arch
        u[6] = V4(p.hip, 0.120 * W + g); u[7] = V4(mid, 0.114 * W + g); u[8] = V4(p.chest, 0.118 * W + g)

        // ---- 頭 ----
        let hq = simd_quatf(angle: p.headYaw, axis: V3(0, 0, 1)) * simd_quatf(angle: -p.headPitch, axis: V3(0, 1, 0))
            * simd_quatf(angle: p.headRoll, axis: V3(1, 0, 0))
        let hm = simd_float3x3(hq)
        let hf = hm.columns.0, hl = hm.columns.1, hu = hm.columns.2
        let head = p.head + neck
        u[9] = V4(head, 0.196 * H)
        u[10] = V4(hf, p.eyeHappy); u[11] = V4(hl, p.mouth); u[12] = V4(hu, p.earBack)
        u[13] = V4(p.lookY, p.lookZ, p.dizzy, 0)

        // ---- 腿 ----
        let fs = p.chest + sd * 0.02 - up * 0.05, hs = p.hip - sd * 0.02 - up * 0.04
        let hindBend = simd_normalize(V3(1, 0, 0) + V3(-0.4, 0, 1.4) * p.kneeUp)
        let paws = [p.pawFL, p.pawFR, p.pawHL, p.pawHR]
        // 手肘和膝蓋不會彎到地面以下，趴著時前臂才會平貼地面；翻身、滾動時不管
        let level = (1 - smooth(0.25, 0.6, abs(p.roll))) * (1 - smooth(0.2, 0.5, abs(p.pitch)))
        for i in 0..<4 {
            let side: Float = i % 2 == 0 ? 1 : -1, front = i < 2
            let s = (front ? fs : hs) + left * (side * (front ? 0.070 : 0.075) * (1 + 0.6 * (W - 1)))
            var k = Rig.ik(s, paws[i], (front ? 0.18 : 0.19) * L, (front ? 0.18 : 0.19) * L, front ? V3(-1, 0, 0) : hindBend)
            let ground = (front ? 0.045 : 0.054) * TH - p.lift
            if k.z < ground { k.z = lerp(k.z, ground, level) }
            u[14 + i * 3] = V4(s, (front ? 0.060 : 0.086) * TH)
            u[15 + i * 3] = V4(k, (front ? 0.045 : 0.054) * TH)
            u[16 + i * 3] = V4(paws[i], 0.041 * TH)
        }

        // ---- 尾巴 ----
        let segment = 0.088 * fit(b.tail), tailRoot = p.hip - sd * 0.09 + up * (0.055 * W)
        var tp = tailRoot
        var pi = p.tailPitch, ya = p.tailYaw
        let upright = abs(p.roll) < 0.6 && abs(p.pitch) < 0.4
        // 長身體加長尾巴往後伸直時會超出畫布，超過的部分縮短
        var flat = V2(tailRoot.x, tailRoot.y), a = pi, w = ya
        for _ in 0..<7 { flat += V2(-cos(a) * cos(w), cos(a) * sin(w)) * segment; a += p.tailCurl; w += p.tailYawCurl }
        let start = simd_length(V2(tailRoot.x, tailRoot.y)), room = Rig.canvasSpan / 2 - 0.04 - 0.05 * b.tailThick
        let shrink = simd_length(flat) > room ? max(0.3, (room - start) / (simd_length(flat) - start)) : 1
        for i in 0..<8 {
            u[26 + i] = V4(tp, (i == 0 ? 0.046 : lerp(0.043, 0.034, Float(i) / 7)) * b.tailThick)
            tp += V3(-cos(pi) * cos(ya), cos(pi) * sin(ya), sin(pi)) * (segment * shrink)
            if upright { tp.z = max(tp.z, 0.045 * b.tailThick) }
            pi += p.tailCurl; ya += p.tailYawCurl
        }

        // ---- 顏色 ----
        u[42] = V4(Coat.rgb(coat.eye), 1); u[43] = V4(Coat.rgb(coat.nose), 1); u[54] = V4(Coat.rgb(coat.eyeR ?? coat.eye), 1)
        u[44] = V4(Coat.rgb(coat.earInner), 1); u[45] = V4(0.20, 0.16, 0.16, 1)

        // ---- 耳朵（左、右各三點：內側根、外側根、尖）----
        func headPt(_ x: Float, _ y: Float, _ z: Float) -> V3 { head + (hf * x + hl * y + hu * z) * H }
        let E = fit(b.ear, 0.5), open = fit(b.earSpread) - 1
        var tipReach: Float = 0
        for s in 0..<2 {
            let k: Float = s == 0 ? 1 : -1, e = p.earBack
            // 大耳朵、開口朝外側，從側面看也有寬度
            let pts = [V3(0.046, 0.050, 0.142), V3(-0.056, 0.170, 0.074), V3(-0.020 - 0.19 * e, 0.206 + 0.04 * e + 0.16 * open, 0.314 - 0.10 * e - 0.10 * max(0, open))]
            for (j, q) in pts.enumerated() {
                let root = V3(-0.005, 0.110, 0.108), w = E == 1 ? q : root + (q - root) * E   // 以耳根為中心放大
                u[46 + s * 3 + j] = V4(headPt(w.x, w.y * k, w.z), 0); tipReach = max(tipReach, simd_length(w) * H)
            }
        }
        // ---- 給 shader 的體型：頭與眼睛倍率、整隻與頭的外接球（光線行進提早跳過用）、耳朵與脖子倍率 ----
        let far = (Array(26..<34) + [6, 16, 19, 22, 25, 48, 51]).map { simd_length(V3(u[$0].x, u[$0].y, u[$0].z) - V3(0.03, 0, 0.38)) }.max()!
        u[52] = V4(H, b.eye, max(0.95, far + 0.08), TH)
        u[53] = V4(max(0.46 * H, tipReach + 0.09), H * E, 1 + (W - 1) * 0.6, 0)
        uniforms = u

        let hw = rz * (rpr * (head - c) + c) + lift
        headScreen = Rig.project(hw)
    }
}
