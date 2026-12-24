import AppKit
import SwiftUI
// Ilova belgisi: shisha trackpad, unda bitta harakatda chizilgan shakl, yonida suvli ustun (ovoz).
// swift scripts/icon.swift <iconset papkasi>
func h(_ v: UInt32) -> Color { Color(red: Double(v >> 16 & 255) / 255, green: Double(v >> 8 & 255) / 255, blue: Double(v & 255) / 255) }
func rr(_ r: CGFloat) -> RoundedRectangle { RoundedRectangle(cornerRadius: r, style: .continuous) }
func lg(_ c: [Color], _ a: UnitPoint = .top, _ b: UnitPoint = .bottom) -> LinearGradient { LinearGradient(colors: c, startPoint: a, endPoint: b) }
extension View {
    func at(_ f: CGRect) -> some View { frame(width: f.width, height: f.height).position(x: f.midX, y: f.midY) }
}
struct Wave: Shape {
    var v: CGFloat, ph: Double
    func path(in r: CGRect) -> Path {
        Path { p in
            p.move(to: CGPoint(x: r.minX, y: r.maxY))
            for i in 0...60 { let q = Double(i) / 60; p.addLine(to: CGPoint(x: r.minX + r.width * q, y: r.maxY - r.height * v + 15 * sin(q * 6 + ph))) }
            p.addLine(to: CGPoint(x: r.maxX, y: r.maxY)); p.closeSubpath()
        }
    }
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
struct Logo: View {
    /// Kichik o'lchamda shakllar yirikroq, chiziq qalinroq va shisha chetlari to'qroq: belgi har o'lchamda bir xil taniladi.
    let small: Bool
    let ink = h(0x1C3A78), water = [h(0xC79BFF), h(0x7B35E8)]
    var pad: CGRect { small ? CGRect(x: 58, y: 142, width: 512, height: 540) : CGRect(x: 72, y: 167, width: 494, height: 490) }
    var bar: CGRect { small ? CGRect(x: 602, y: 142, width: 164, height: 540) : CGRect(x: 598, y: 167, width: 154, height: 490) }
    var barRadius: CGFloat { bar.width / 2 }

    func glass(_ r: CGFloat, _ f: CGRect) -> some View {
        rr(r).fill(.white.opacity(0.62)).shadow(color: ink.opacity(0.30), radius: 26, y: 18)
            .overlay(rr(r).fill(lg([.white.opacity(small ? 0.4 : 0.9), .white.opacity(0)], .top, .center)))
            .overlay(rr(r).strokeBorder(lg([.white, .white.opacity(0.35), .white.opacity(0.9)], .topLeading, .bottomTrailing), lineWidth: small ? 0 : 5))
            .background(rr(r).inset(by: small ? -8 : -3).fill(ink.opacity(small ? 0.34 : 0.16)))
            .at(f)
    }
    var body: some View {
        ZStack {
            rr(186).fill(lg([.white, h(0xE6EAF6)])).frame(width: 824, height: 824).shadow(color: .black.opacity(0.28), radius: 20, y: 12)
            ZStack {
                glass(124, pad)
                Curl().stroke(lg([h(0xFF9F0A), h(0xFF375F), h(0xBF5AF2)], .bottomLeading, .topTrailing), style: StrokeStyle(lineWidth: small ? 58 : 43, lineCap: .round, lineJoin: .round))
                    .at(pad.insetBy(dx: small ? 58 : 66, dy: 50))
                glass(barRadius, bar)
                ZStack {
                    ink.opacity(0.10)
                    Wave(v: 0.595, ph: 5.4).fill(water[0].opacity(0.45))
                    Wave(v: 0.56, ph: 2.6).fill(lg(water, UnitPoint(x: 0.5, y: 0.4), .bottom))
                    if !small { Capsule().fill(lg([.white.opacity(0.75), .white.opacity(0.1)])).frame(width: 16, height: 310).offset(x: -43, y: -12).blur(radius: 3) }
                }.clipShape(rr(barRadius)).at(bar)
                if !small { rr(barRadius).strokeBorder(.white.opacity(0.85), lineWidth: 5).at(bar) }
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
