import simd

typealias V2 = SIMD2<Float>
typealias V3 = SIMD3<Float>
typealias V4 = SIMD4<Float>

/// 貓的座標系：+x 往前（頭）、+y 往左、+z 往上，地面 z = 0。1 單位約等於貓的站高。
/// 一個姿勢就是一排數字，所以任意兩個姿勢都能直接相減、相加做過場。
struct Pose {
    var v = SIMD64<Float>(repeating: 0)

    private func get3(_ i: Int) -> V3 { V3(v[i], v[i + 1], v[i + 2]) }
    private mutating func set3(_ i: Int, _ n: V3) { v[i] = n.x; v[i + 1] = n.y; v[i + 2] = n.z }

    var hip: V3 { get { get3(0) } set { set3(0, newValue) } }
    var chest: V3 { get { get3(3) } set { set3(3, newValue) } }
    var head: V3 { get { get3(6) } set { set3(6, newValue) } }
    var pawFL: V3 { get { get3(9) } set { set3(9, newValue) } }
    var pawFR: V3 { get { get3(12) } set { set3(12, newValue) } }
    var pawHL: V3 { get { get3(15) } set { set3(15, newValue) } }
    var pawHR: V3 { get { get3(18) } set { set3(18, newValue) } }
    /// 頭：左右轉（+左）、抬頭（+上）、歪頭
    var headYaw: Float { get { v[21] } set { v[21] = newValue } }
    var headPitch: Float { get { v[22] } set { v[22] = newValue } }
    var headRoll: Float { get { v[23] } set { v[23] = newValue } }
    /// 尾巴：起始仰角、每節增加的仰角、起始左右角、每節增加的左右角
    var tailPitch: Float { get { v[24] } set { v[24] = newValue } }
    var tailCurl: Float { get { v[25] } set { v[25] = newValue } }
    var tailYaw: Float { get { v[26] } set { v[26] = newValue } }
    var tailYawCurl: Float { get { v[27] } set { v[27] = newValue } }
    var eyeOpen: Float { get { v[28] } set { v[28] = newValue } }
    var eyeHappy: Float { get { v[29] } set { v[29] = newValue } }
    var mouth: Float { get { v[30] } set { v[30] = newValue } }
    var earBack: Float { get { v[31] } set { v[31] = newValue } }
    var lookY: Float { get { v[32] } set { v[32] = newValue } }
    var lookZ: Float { get { v[33] } set { v[33] = newValue } }
    var dizzy: Float { get { v[34] } set { v[34] = newValue } }
    /// 整隻貓：離地高度、翻身、前後滾、原地轉
    var lift: Float { get { v[35] } set { v[35] = newValue } }
    var roll: Float { get { v[36] } set { v[36] = newValue } }
    var pitch: Float { get { v[37] } set { v[37] = newValue } }
    var yaw: Float { get { v[38] } set { v[38] = newValue } }
    /// 背拱起（+）或下凹（-）；後腿膝蓋朝上的程度（坐、趴用）；身體胖瘦
    var arch: Float { get { v[39] } set { v[39] = newValue } }
    var kneeUp: Float { get { v[40] } set { v[40] = newValue } }
    var girth: Float { get { v[41] } set { v[41] = newValue } }
    /// 1 = 前掌要停在指定位置（拍點擊點、推毛線球），體型改變時不跟著身體移動
    var pin: Float { get { v[42] } set { v[42] = newValue } }
    /// 每隻腳掌繞著身體中心多轉幾度（左前、右前、左後、右後）。原地轉圈時用，腳才能踩在原地不跟著身體轉
    var pawTurn: SIMD4<Float> { get { SIMD4(v[43], v[44], v[45], v[46]) } set { for i in 0..<4 { v[43 + i] = newValue[i] } } }

    static func + (a: Pose, b: Pose) -> Pose { Pose(v: a.v + b.v) }
    static func - (a: Pose, b: Pose) -> Pose { Pose(v: a.v - b.v) }
    static func * (a: Pose, k: Float) -> Pose { Pose(v: a.v * k) }
    static func mix(_ a: Pose, _ b: Pose, _ t: Float) -> Pose { Pose(v: a.v + (b.v - a.v) * t) }
}

func clamp01(_ x: Float) -> Float { min(1, max(0, x)) }
func smooth(_ a: Float, _ b: Float, _ x: Float) -> Float {
    let t = clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t)
}
func lerp(_ a: Float, _ b: Float, _ t: Float) -> Float { a + (b - a) * t }
/// 0→1→0 的一次性彈起
func bump(_ x: Float) -> Float { x <= 0 || x >= 1 ? 0 : sin(x * .pi) }
let tau = Float.pi * 2
