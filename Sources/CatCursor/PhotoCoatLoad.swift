import AppKit
import AVFoundation
import CryptoKit
import simd

/// 找檔案、讀照片與影片、認出主角
enum PhotoLoader {
    static let formats: Set<String> = ["jpg", "jpeg", "png", "heic", "heif", "webp", "tif", "tiff", "bmp", "gif", "avif"]
    static let films: Set<String> = ["mp4", "mov", "m4v"]
    struct Item { var url: URL, title: String, film: Bool }
    /// 同一張照片（或影格）裡的每隻貓
    private struct Shot { var title: String, views: [PhotoView], cats: Int, film: Int? }

    /// 找出照片與影片。可以用逗號分隔多個資料夾，也可以直接給檔案
    static func list(_ text: String) throws -> [Item] {
        let fm = FileManager.default; var all: [URL] = []
        for part in text.split(separator: ",").map({ $0.trimmingCharacters(in: .whitespaces) }) where !part.isEmpty {
            let path = (part as NSString).expandingTildeInPath; var dir: ObjCBool = false
            guard fm.fileExists(atPath: path, isDirectory: &dir) else { throw PhotoCoat.Stop("找不到資料夾 \(path)") }
            let items = dir.boolValue ? ((try? fm.contentsOfDirectory(atPath: path)) ?? []).filter { !$0.hasPrefix(".") }.sorted().map { URL(fileURLWithPath: path).appendingPathComponent($0) } : [URL(fileURLWithPath: path)]
            all += items.filter { formats.contains($0.pathExtension.lowercased()) || films.contains($0.pathExtension.lowercased()) }
        }
        guard !all.isEmpty else { throw PhotoCoat.Stop("資料夾裡沒有照片或影片（支援 jpg、png、heic、webp、tiff、mp4、mov）：\(text)") }
        let same = Dictionary(grouping: all, by: \.lastPathComponent)
        return all.map { u in Item(url: u, title: same[u.lastPathComponent]!.count > 1 ? "\(u.deletingLastPathComponent().lastPathComponent)/\(u.lastPathComponent)" : u.lastPathComponent, film: films.contains(u.pathExtension.lowercased())) }
    }

    static func load(_ items: [Item], _ skipped: inout [(String, String)]) throws -> [PhotoView] {
        var shots: [Shot] = [], seen: [SHA256Digest: String] = [:]
        func open(_ title: String, _ film: Int?, _ read: () throws -> [Photo]) throws {
            let p = try read(), v = p.map { PhotoView($0) }.filter { $0.fit.headOK || $0.fit.hasBody }; for x in v { x.title = title }
            if !v.isEmpty { shots.append(Shot(title: title, views: v, cats: p[0].cats, film: film)) } else if film == nil { throw Photo.LoadError.noCat }
        }
        for (n, f) in items.enumerated() { autoreleasepool {
            guard let d = try? Data(contentsOf: f.url, options: .mappedIfSafe) else { skipped.append((f.title, "讀不到檔案")); return }
            let h = SHA256.hash(data: d); if let s = seen[h] { skipped.append((f.title, "和 \(s) 是同一個檔案")); return }; seen[h] = f.title
            if f.film {
                let all = frames(f.url); if all.isEmpty { skipped.append((f.title, "影片打不開")) }
                for q in all { autoreleasepool { try? open(String(format: "%@ %.1f 秒", f.title, q.time), n) { try Photo.find(q.image, f.title) } } }
                return
            }
            do { try open(f.title, nil) { try Photo.load(f.url) } }
            catch Photo.LoadError.unreadable { skipped.append((f.title, "檔案打不開或格式不支援")) }
            catch { skipped.append((f.title, "找不到貓，或太模糊、被擋住")) }
        } }
        guard !shots.isEmpty else {
            for s in skipped { print("  略過 \(s.0)：\(s.1)") }
            throw PhotoCoat.Stop("沒有一張照片看得出貓。\(PhotoReport.howTo)")
        }

        // ---- 認主角：以只有一隻貓的照片為準 ----
        var sure = shots.indices.filter { shots[$0].cats == 1 && shots[$0].film == nil }
        if sure.isEmpty { sure = shots.indices.filter { shots[$0].cats == 1 } }
        guard !sure.isEmpty else { throw PhotoCoat.Stop("每張照片裡都有兩隻以上的貓，看不出要做哪一隻。請加入幾張只有主角的照片。") }
        let who = Identity(sure.map { shots[$0].views[0] })
        var keep: [PhotoView] = [], extra: [Int: [PhotoView]] = [:]
        for (i, s) in shots.enumerated() {
            let score = s.views.map { who.strange($0) }, order = score.indices.sorted { score[$0].total < score[$1].total }, best = order[0]
            let other = order.count > 1 ? score[order[1]].total : .infinity
            var why: String?
            if sure.contains(i) { if sure.count >= 4 && score[best].odd > 0.45 { why = "毛色和其他照片差太多，看起來是另一隻貓" } }
            else if score[best].odd > (s.cats > 1 ? 0.10 : 0.15) { why = s.cats > 1 ? "有兩隻以上的貓，主角被擋住或看不清楚" : "看起來是另一隻貓" }
            else if other - score[best].total < 0.10 { why = "有兩隻毛色很像的貓，分不出哪隻是主角" }
            if let why { if s.film == nil { skipped.append((s.title, why)) }; continue }
            if let f = s.film { extra[f, default: []].append(s.views[best]) } else { keep.append(s.views[best]) }
        }
        // ---- 影格：挑清楚、角度和現有照片不同的 ----
        func dir(_ v: PhotoView) -> [V3] { [v.fit.hasBody ? v.fit.pose.R.transpose * V3(0, 0, 1) : .zero, v.fit.headOK ? v.fit.pose.H.transpose * V3(0, 0, 1) : .zero] }
        func apart(_ a: [V3], _ b: [V3]) -> Float { // 身體或頭的視角差（度）
            func deg(_ x: V3, _ y: V3) -> Float { x == .zero || y == .zero ? 0 : acos(max(-1, min(1, simd_dot(x, y)))) * 180 / .pi }
            return max(deg(a[0], b[0]), deg(a[1], b[1]) * 0.8)
        }
        for (f, list) in extra.sorted(by: { $0.key < $1.key }) {
            var pool = list.filter { $0.fit.hasBody && $0.clarity > 0.4 && $0.photo.sharp > 0.12 }, mine: [[V3]] = [], n = 0
            while n < 4, !pool.isEmpty {
                func worth(_ v: PhotoView) -> Float { let d = dir(v); return v.clarity * (v.photo.fromBehind ? 1.6 : 1) * (0.4 + min(60, ((keep.map(dir) + mine).map { apart(d, $0) }.min() ?? 60)) / 60) }
                let k = pool.indices.max { worth(pool[$0]) < worth(pool[$1]) }!, v = pool.remove(at: k), d = dir(v)
                if let near = mine.map({ apart(d, $0) }).min(), near < 25 { continue }
                mine.append(d); keep.append(v); n += 1
            }
            if n == 0 { skipped.append((items[f].title, "影片裡沒有夠清楚的畫面")) }
        }
        guard !keep.isEmpty else { throw PhotoCoat.Stop("沒有一張照片看得清楚主角。\(PhotoReport.howTo)") }
        return keep
    }

    /// 影片切成小段，每段取最清楚的一格
    private static func frames(_ url: URL) -> [(image: CGImage, time: Double)] {
        let a = AVURLAsset(url: url), g = AVAssetImageGenerator(asset: a), done = DispatchSemaphore(value: 0)
        final class Box: @unchecked Sendable { var seconds = 0.0 }
        let box = Box(); Task.detached { box.seconds = (try? await a.load(.duration)).map(CMTimeGetSeconds) ?? 0; done.signal() }; done.wait()
        let len = box.seconds
        guard len.isFinite, len > 0 else { return [] }
        g.appliesPreferredTrackTransform = true; g.maximumSize = CGSize(width: 2000, height: 2000)
        let near = CMTime(seconds: 0.06, preferredTimescale: 600); g.requestedTimeToleranceBefore = near; g.requestedTimeToleranceAfter = near
        let n = max(3, min(14, Int(len / 0.8))); var out: [(CGImage, Double)] = []
        for i in 0..<n {
            var best: (CGImage, Double, Float)?
            for j in 0..<4 { autoreleasepool {
                let t = (Double(i) + (Double(j) + 0.5) / 4) * len / Double(n)
                guard let im = try? g.copyCGImage(at: CMTime(seconds: t, preferredTimescale: 600), actualTime: nil), let s = PhotoImage(im, width: 480, height: max(2, 480 * im.height / im.width)) else { return }
                var e: Float = 0; for y in stride(from: 1, to: s.h - 1, by: 2) { for x in stride(from: 1, to: s.w - 1, by: 2) { let c = s[x, y].y; e += abs(4 * c - s[x - 1, y].y - s[x + 1, y].y - s[x, y - 1].y - s[x, y + 1].y) } }
                if e > (best?.2 ?? -1) { best = (im, t, e) }
            } }
            if let b = best { out.append((b.0, b.1)) }
        }
        return out
    }

    /// 主角的毛色範圍：哪些顏色在幾張照片裡都出現過
    private struct Identity {
        private var count: [SIMD3<Int32>: Int] = [:], mean: [SIMD3<Int32>: Float] = [:], need = 1
        private static func cell(_ l: V3) -> SIMD3<Int32> { SIMD3(Int32((l.x / 12.5).rounded()), Int32((l.y / 10).rounded()), Int32((l.z / 10).rounded())) }
        private static func share(_ v: PhotoView) -> [SIMD3<Int32>: Float] {
            let x = v.furSamples(); var o: [SIMD3<Int32>: Float] = [:]; for l in x { o[cell(l), default: 0] += 1 / Float(x.count) }; return o
        }
        init(_ views: [PhotoView]) {
            need = views.count >= 4 ? 2 : 1
            for v in views {
                let s = Identity.share(v); var near = Set<SIMD3<Int32>>()
                for (c, n) in s { mean[c, default: 0] += n / Float(views.count); if n > 0.012 { for a in -1...1 { for b in -1...1 { for d in -1...1 { near.insert(c &+ SIMD3(Int32(a), Int32(b), Int32(d))) } } } } }
                for c in near { count[c, default: 0] += 1 }
            }
        }
        /// odd：主角身上沒有的顏色佔多少；total 再加上顏色比例差多少，用來分兩隻貓
        func strange(_ v: PhotoView) -> (odd: Float, total: Float) {
            let s = Identity.share(v); guard !s.isEmpty else { return (1, 2) }
            let odd = s.reduce(Float(0)) { $0 + (count[$1.key, default: 0] >= need ? 0 : $1.value) }
            let far = Set(s.keys).union(mean.keys).reduce(Float(0)) { $0 + abs(s[$1, default: 0] - mean[$1, default: 0]) } / 2
            return (odd, odd + 0.3 * far)
        }
    }
}
