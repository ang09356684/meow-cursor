import AppKit
import simd

/// 檢查圖裡的骨架：程式認為貓的頭、身體、四肢在哪裡
enum PhotoCheck {
    static func skeleton(_ p: Photo, _ f: CatFit) -> CGImage? {
        guard let im = p.img.cgImage(), let c = PhotoImage.context(p.img.w, p.img.h) else { return nil }
        let H = CGFloat(p.img.h)
        c.draw(im, in: CGRect(x: 0, y: 0, width: CGFloat(p.img.w), height: H))
        func pt(_ v: V3) -> CGPoint { CGPoint(x: CGFloat(v.x), y: H + CGFloat(v.y)) }
        let col: [CGColor] = [CGColor(red: 1, green: 0.9, blue: 0, alpha: 1), CGColor(gray: 1, alpha: 1), CGColor(red: 0, green: 0.9, blue: 1, alpha: 1), CGColor(red: 1, green: 0.4, blue: 0.7, alpha: 1),
                              CGColor(red: 0, green: 0.6, blue: 1, alpha: 1), CGColor(red: 1, green: 0.2, blue: 0.4, alpha: 1), CGColor(red: 0.4, green: 1, blue: 0.4, alpha: 1)]
        for b in f.body.bones where f.hasBody {
            c.setStrokeColor(col[b.part]); c.setLineWidth(1.5)
            for (q, r) in [(b.a, b.ra), (b.b, b.rb)] { let o = pt(q); c.strokeEllipse(in: CGRect(x: o.x - CGFloat(r), y: o.y - CGFloat(r), width: CGFloat(r) * 2, height: CGFloat(r) * 2)) }
            c.setLineWidth(3); c.move(to: pt(b.a)); c.addLine(to: pt(b.b)); c.strokePath()
        }
        c.setLineWidth(1.5); c.setStrokeColor(col[1])
        for (q, r) in CatBody.headBalls { let o = pt(f.body.headPoint(q)), k = CGFloat(r * f.body.hs); c.strokeEllipse(in: CGRect(x: o.x - k, y: o.y - k, width: k * 2, height: k * 2)) }
        for m: Float in [1, -1] {
            c.move(to: pt(f.body.headPoint(CatBody.earIn * V3(1, m, 1)))); c.addLine(to: pt(f.body.headPoint(CatBody.earTip * V3(1, m, 1)))); c.addLine(to: pt(f.body.headPoint(CatBody.earOut * V3(1, m, 1)))); c.strokePath()
        }
        for j in 0..<25 where p.conf[j] > 0.15 { let q = p.joints[j]; c.setFillColor(CGColor(red: 1, green: 0, blue: 0.3, alpha: CGFloat(p.conf[j]))); c.fillEllipse(in: CGRect(x: CGFloat(q.x) - 4, y: H - CGFloat(q.y) - 4, width: 8, height: 8)) }
        return c.makeImage()
    }
}
