import AppKit
import SwiftUI
// App icon: a white trackpad with one hand-drawn stroke and a hand-drawn open circle in the corner.
// swift scripts/icon.swift <iconset papkasi>
func h(_ v: UInt32) -> Color { Color(red: Double(v >> 16 & 255) / 255, green: Double(v >> 8 & 255) / 255, blue: Double(v & 255) / 255) }
func rr(_ r: CGFloat) -> RoundedRectangle { RoundedRectangle(cornerRadius: r, style: .continuous) }
func lg(_ c: [Color], _ a: UnitPoint = .top, _ b: UnitPoint = .bottom) -> LinearGradient { LinearGradient(colors: c, startPoint: a, endPoint: b) }
extension View {
    func at(_ f: CGRect) -> some View { frame(width: f.width, height: f.height).position(x: f.midX, y: f.midY) }
}
/// Ikki halqali chiziq. Egrilik silliq o'zgaradi: dum, halqa, yoy, halqa, dum (jami ikki aylanish).
struct Curl: Shape {
    func path(in r: CGRect) -> Path {
        let parts: [(length: Double, turn: Double)] = [(3.4, 8), (6.3, 312), (7.0, 80), (6.3, 312), (3.4, 8)]
        let n = 1200, ds = parts.map(\.length).reduce(0, +) / Double(n)
        var bend = (0..<n).map { i -> Double in
            var s = (Double(i) + 0.5) * ds
            for p in parts { if s < p.length { return p.turn / p.length }; s -= p.length }
            return 0
        }
        for _ in 0..<2 {
            let w = 34, o = bend
            bend = (0..<n).map { i in (i - w...i + w).reduce(0.0) { $0 + o[min(n - 1, max(0, $1))] } / Double(2 * w + 1) }
        }
        var th = -40.0, x = 0.0, y = 0.0, pts = [CGPoint.zero]
        for b in bend { th -= b * ds; x += cos(th * .pi / 180) * ds; y += sin(th * .pi / 180) * ds; pts.append(CGPoint(x: x, y: y)) }
        let xs = pts.map(\.x), ys = pts.map(\.y), x0 = xs.min()!, x1 = xs.max()!, y0 = ys.min()!, y1 = ys.max()!
        let k = min(r.width / (x1 - x0), r.height / (y1 - y0))
        return Path { $0.addLines(pts.map { CGPoint(x: r.midX + ($0.x - (x0 + x1) / 2) * k, y: r.midY + ($0.y - (y0 + y1) / 2) * k) }) }
    }
}
/// A slightly uneven circle whose ends don't meet, as if drawn in one motion.
struct OpenCircle: Shape {
    func path(in r: CGRect) -> Path {
        Path { p in
            p.addLines((0...240).map { i in
                let a = (-52 + 318 * Double(i) / 240) * .pi / 180
                let k = (1 + 0.045 * sin(2 * a + 0.6) + 0.025 * sin(3 * a + 1.9)) * r.width / 2
                return CGPoint(x: r.midX + k * cos(a) * 1.02, y: r.midY + k * sin(a) * 0.98)
            })
        }
    }
}
struct Logo: View {
    /// Strokes are thicker at small sizes so the icon stays recognisable.
    let small: Bool
    func pen(_ w: CGFloat) -> StrokeStyle { StrokeStyle(lineWidth: small ? w + 10 : w, lineCap: .round, lineJoin: .round) }

    var body: some View {
        ZStack {
            rr(186).fill(lg([.white, h(0xE6EAF6)])).frame(width: 824, height: 824).shadow(color: .black.opacity(0.28), radius: 20, y: 12)
            ZStack {
                Curl().stroke(lg([h(0xFF9F0A), h(0xFF375F), h(0xBF5AF2)], .bottomLeading, .topTrailing), style: pen(58))
                    .at(CGRect(x: 92, y: 96, width: 610, height: 560))
                OpenCircle().stroke(lg([h(0xC79BFF), h(0x7B35E8)], .topLeading, .bottomTrailing), style: pen(48))
                    .at(CGRect(x: 517, y: 515, width: 190, height: 190))
            }.frame(width: 824, height: 824).clipShape(rr(186))
            rr(186).strokeBorder(lg([.white, .white.opacity(0.2)]), lineWidth: 4).frame(width: 824, height: 824)
        }.frame(width: 1024, height: 1024)
    }
}
MainActor.assumeIsolated {
    let out = CommandLine.arguments[1]
    @MainActor func save(_ px: Int, _ name: String) {
        let r = ImageRenderer(content: Logo(small: px <= 64)); r.scale = CGFloat(px) / 1024
        let img = r.cgImage!
        precondition(img.width == px && img.height == px, "o'lcham noto'g'ri: \(img.width)")
        try! NSBitmapImageRep(cgImage: img).representation(using: .png, properties: [:])!.write(to: URL(filePath: "\(out)/\(name).png"))
    }
    for s in [16, 32, 128, 256, 512] { save(s, "icon_\(s)x\(s)"); save(s * 2, "icon_\(s)x\(s)@2x") }
}
