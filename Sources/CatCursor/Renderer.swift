import CoreGraphics
import Metal
import QuartzCore

final class Renderer {
    let device: MTLDevice
    private let queue: MTLCommandQueue
    private let pipeline: MTLRenderPipelineState
    private(set) var lastGPUms: Double = 0
    private var coats: [String: (look: Coat.Look, texture: MTLTexture)] = [:]

    init() throws {
        guard let d = MTLCreateSystemDefaultDevice(), let q = d.makeCommandQueue() else {
            throw NSError(domain: "CatCursor", code: 1, userInfo: [NSLocalizedDescriptionKey: "這台電腦沒有可用的 Metal GPU"])
        }
        device = d; queue = q
        let lib = try d.makeLibrary(source: shaderSource, options: nil)
        let desc = MTLRenderPipelineDescriptor()
        desc.vertexFunction = lib.makeFunction(name: "vmain")
        desc.fragmentFunction = lib.makeFunction(name: "fmain")
        desc.colorAttachments[0].pixelFormat = .bgra8Unorm
        pipeline = try d.makeRenderPipelineState(descriptor: desc)
    }

    /// 花紋貼圖只畫一次，顏色或開關的部位變了才重畫；重新載入設定後呼叫 forgetCoats()
    private func coatTexture(_ c: Coat) -> MTLTexture? {
        let look = c.look
        if recent.last != c.id { keep(c.id) }
        if let k = coats[c.id], k.look == look { return k.texture }
        // 顏色全變就重做一張，只有幾塊花紋變了就改那幾個部位（畫筆一秒要改很多次）
        if let k = coats[c.id] {
            let parts = look.parts(since: k.look)
            if parts.count < Coat.parts.count, c.repaint(k.texture, parts, device, queue) { coats[c.id] = (look, k.texture); return k.texture }
        }
        guard let t = c.texture(device, queue) else { return coats[c.id]?.texture }
        coats[c.id] = (look, t); return t
    }
    /// 一隻貓的貼圖約 50 MB，只留最近畫過的幾隻
    private static let coatLimit = 4
    private var recent: [String] = []
    private func keep(_ id: String) {
        recent.removeAll { $0 == id }; recent.append(id)
        while recent.count > Renderer.coatLimit { coats[recent.removeFirst()] = nil }
    }
    var cachedCoats: Int { coats.count }
    func forgetCoats() { coats.removeAll(); recent.removeAll() }

    private func encode(_ rig: Rig, _ coat: Coat, to tex: MTLTexture, _ cb: MTLCommandBuffer) {
        let rp = MTLRenderPassDescriptor()
        rp.colorAttachments[0].texture = tex
        rp.colorAttachments[0].loadAction = .clear
        rp.colorAttachments[0].storeAction = .store
        rp.colorAttachments[0].clearColor = MTLClearColor(red: 0, green: 0, blue: 0, alpha: 0)
        guard let e = cb.makeRenderCommandEncoder(descriptor: rp) else { return }
        e.setRenderPipelineState(pipeline)
        let stride = MemoryLayout<V4>.stride
        e.setFragmentBytes(rig.uniforms, length: rig.uniforms.count * stride, index: 0)
        e.setFragmentTexture(coatTexture(coat), index: 0)
        e.drawPrimitives(type: .triangle, vertexStart: 0, vertexCount: 3)
        e.endEncoding()
    }

    func draw(_ rig: Rig, coat: Coat, layer: CAMetalLayer) {
        guard let dr = layer.nextDrawable(), let cb = queue.makeCommandBuffer() else { return }
        encode(rig, coat, to: dr.texture, cb)
        cb.present(dr)
        cb.addCompletedHandler { [weak self] b in
            let ms = (b.gpuEndTime - b.gpuStartTime) * 1000
            DispatchQueue.main.async { self?.lastGPUms = ms }
        }
        cb.commit()
    }

    /// 離屏渲染，給預覽圖與模擬影片用。
    func image(_ rig: Rig, coat: Coat, size: Int) -> CGImage? {
        let td = MTLTextureDescriptor.texture2DDescriptor(pixelFormat: .bgra8Unorm, width: size, height: size, mipmapped: false)
        td.usage = [.renderTarget]; td.storageMode = .shared
        guard let tex = device.makeTexture(descriptor: td), let cb = queue.makeCommandBuffer() else { return nil }
        encode(rig, coat, to: tex, cb)
        cb.commit(); cb.waitUntilCompleted()
        lastGPUms = (cb.gpuEndTime - cb.gpuStartTime) * 1000
        var bytes = [UInt8](repeating: 0, count: size * size * 4)
        tex.getBytes(&bytes, bytesPerRow: size * 4, from: MTLRegionMake2D(0, 0, size, size), mipmapLevel: 0)
        guard let p = CGDataProvider(data: Data(bytes) as CFData) else { return nil }
        return CGImage(width: size, height: size, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: size * 4,
                       space: CGColorSpace(name: CGColorSpace.sRGB)!,
                       bitmapInfo: CGBitmapInfo(rawValue: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue),
                       provider: p, decode: nil, shouldInterpolate: false, intent: .defaultIntent)
    }
}
