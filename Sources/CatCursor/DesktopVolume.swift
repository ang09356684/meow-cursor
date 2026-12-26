import AudioToolbox
import CoreAudio

/// 監聽系統音量與靜音；換輸出裝置時自動改掛到新裝置。回呼都在主執行緒。
final class DesktopVolume {
    private let changed: () -> Void
    private var device = AudioObjectID(kAudioObjectUnknown)
    private var level: Float = -1, muted: UInt32 = 0
    private var onDevice: AudioObjectPropertyListenerBlock?, onDefault: AudioObjectPropertyListenerBlock?
    /// 收到的系統通知次數（測試用）
    private(set) var notices = 0

    private static func address(_ s: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: s, mScope: scope, mElement: kAudioObjectPropertyElementMain)
    }
    private static let volume = address(kAudioHardwareServiceDeviceProperty_VirtualMainVolume, kAudioDevicePropertyScopeOutput)
    private static let mute = address(kAudioDevicePropertyMute, kAudioDevicePropertyScopeOutput)
    private static let output = address(kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal)

    init(changed: @escaping () -> Void) { self.changed = changed }
    deinit { stop() }

    func start() {
        guard onDefault == nil else { return }
        let b: AudioObjectPropertyListenerBlock = { [weak self] _, _ in self?.attach() }
        var a = Self.output
        AudioObjectAddPropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &a, .main, b)
        onDefault = b; attach()
    }
    func stop() {
        detach()
        if let b = onDefault { var a = Self.output; AudioObjectRemovePropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &a, .main, b) }
        onDefault = nil
    }
    var attached: Bool { onDevice != nil }

    private func attach() {
        let d: AudioObjectID = Self.get(AudioObjectID(kAudioObjectSystemObject), Self.output) ?? AudioObjectID(kAudioObjectUnknown)
        guard d != device || onDevice == nil else { return }
        detach(); device = d
        guard d != kAudioObjectUnknown else { return }
        read()   // 記下新裝置原本的音量，換裝置本身不算調音量
        let b: AudioObjectPropertyListenerBlock = { [weak self] _, _ in
            guard let s = self else { return }
            s.notices += 1; if s.read() { s.changed() }
        }
        for var a in [Self.volume, Self.mute] where AudioObjectHasProperty(d, &a) {
            if AudioObjectAddPropertyListenerBlock(d, &a, .main, b) == noErr { onDevice = b }
        }
    }
    private func detach() {
        if let b = onDevice { for var a in [Self.volume, Self.mute] where AudioObjectHasProperty(device, &a) { AudioObjectRemovePropertyListenerBlock(device, &a, .main, b) } }
        onDevice = nil; device = AudioObjectID(kAudioObjectUnknown)
    }
    /// 讀現在的值，回傳有沒有真的變（系統有時沒變也會通知）
    @discardableResult private func read() -> Bool {
        let v: Float = Self.get(device, Self.volume) ?? level, m: UInt32 = Self.get(device, Self.mute) ?? 0
        defer { level = v; muted = m }
        return abs(v - level) > 0.0005 || m != muted
    }
    private static func get<T: Numeric>(_ o: AudioObjectID, _ addr: AudioObjectPropertyAddress) -> T? {
        var a = addr, v: T = 0, n = UInt32(MemoryLayout<T>.size)
        guard AudioObjectHasProperty(o, &a) else { return nil }
        let err = withUnsafeMutableBytes(of: &v) { AudioObjectGetPropertyData(o, &a, 0, nil, &n, $0.baseAddress!) }
        return err == noErr ? v : nil
    }
}
