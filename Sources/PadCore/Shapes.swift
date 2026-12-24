import Foundation

public enum PadShape: String, Codable, CaseIterable, Sendable {
    case circle, triangle, square, check, caret, zed, left, right, up, down
}

/// Bir chiziqli shakllarni shablonlar bilan solishtirib taniydi.
public enum ShapeRecognizer {
    static let n = 64
    static let maxDistance = 0.105
    static let minLength = 0.22

    static let closed: [(PadShape, [Pt])] = {
        let circle = (0..<n).map { i -> Pt in
            let a = Double(i) / Double(n) * 2 * .pi
            return Pt(cos(a), sin(a))
        }
        func poly(_ v: [Pt]) -> [Pt] { Array(resample(v + [v[0]], n + 1).dropLast()) }
        let tri = [Pt(0, 1), Pt(1, -0.73), Pt(-1, -0.73)]
        let all: [(PadShape, [Pt])] = [(.circle, circle),
                (.square, poly([Pt(-1, -1), Pt(1, -1), Pt(1, 1), Pt(-1, 1)])),
                (.triangle, poly(tri)),
                (.triangle, poly(tri.map { Pt($0.x, -$0.y) }))]
        return all.map { ($0.0, normalize($0.1)) }
    }()

    static let open: [(PadShape, [Pt])] = {
        let v = [Pt(-1, 1), Pt(0, -1), Pt(1, 1)]
        let tick = [Pt(-1, 0), Pt(-0.4, -1), Pt(1, 1)]
        let z = [Pt(-1, 1), Pt(1, 1), Pt(-1, -1), Pt(1, -1)]
        let all: [(PadShape, [Pt])] = [(.check, v), (.check, tick), (.caret, v.map { Pt($0.x, -$0.y) }), (.zed, z)]
        return all.map { ($0.0, normalize(resample($0.1, n))) }
    }()

    public static func recognize(_ raw: [Pt], aspect: Double) -> PadShape? {
        guard raw.count >= 2 else { return nil }
        let pts = raw.map { Pt($0.x * aspect, $0.y) }
        let len = length(pts)
        guard len >= minLength else { return nil }

        let a = pts.first!, b = pts.last!
        if isStraight(pts) { return line(a, b) }

        let base = resample(pts, n)
        let isClosed = a.distance(to: b) < 0.22 * len
        var best: (PadShape, Double)?
        for deg in stride(from: -20.0, through: 20, by: 10) {
            let c = normalize(rotate(base, deg * .pi / 180))
            if isClosed {
                for (s, t) in closed {
                    let d = cyclicDistance(c, t)
                    if d < best?.1 ?? .infinity { best = (s, d) }
                }
            } else {
                for (s, t) in open {
                    let d = min(mean(c, t), mean(c.reversed(), t))
                    if d < best?.1 ?? .infinity { best = (s, d) }
                }
            }
        }
        guard let best, best.1 < maxDistance else { return nil }
        // Aylana va kvadrat shabloni bir-biriga yaqin: burchaklar borligi bilan ajratiladi.
        if best.0 == .circle || best.0 == .square { return cornerRatio(base) > 1.17 ? .square : .circle }
        return best.0
    }

    /// Nuqtalar vatardan uzoqlashmasa va orqaga qaytmasa — to'g'ri chiziq. Titrash ta'sir qilmaydi.
    static func isStraight(_ p: [Pt]) -> Bool {
        let a = p.first!, b = p.last!, c = a.distance(to: b)
        guard c >= minLength else { return false }
        let ux = (b.x - a.x) / c, uy = (b.y - a.y) / c
        return p.allSatisfy {
            let dx = $0.x - a.x, dy = $0.y - a.y
            let along = dx * ux + dy * uy
            return abs(dx * uy - dy * ux) < 0.12 * c && along > -0.08 * c && along < 1.08 * c
        }
    }

    /// Ellips aylanaga keltirilgach (whitening) markazdan masofalar tarqoqligi: aylana ~1, kvadrat ~1.35.
    static func cornerRatio(_ p: [Pt]) -> Double {
        let k = Double(p.count)
        let mx = p.reduce(0) { $0 + $1.x } / k, my = p.reduce(0) { $0 + $1.y } / k
        var xx = 0.0, yy = 0.0, xy = 0.0
        for q in p { xx += (q.x - mx) * (q.x - mx); yy += (q.y - my) * (q.y - my); xy += (q.x - mx) * (q.y - my) }
        let det = xx * yy - xy * xy
        guard det > 1e-12 else { return .infinity }
        let r = p.map { q -> Double in
            let x = q.x - mx, y = q.y - my
            return ((yy * x * x - 2 * xy * x * y + xx * y * y) / det).squareRoot()
        }.sorted()
        return r[Int(k * 0.9)] / max(r[Int(k * 0.1)], 1e-9)
    }

    static func line(_ a: Pt, _ b: Pt) -> PadShape? {
        let dx = b.x - a.x, dy = b.y - a.y
        let ratio = 0.47 // ~25°
        if abs(dy) < abs(dx) * ratio { return dx > 0 ? .right : .left }
        if abs(dx) < abs(dy) * ratio { return dy > 0 ? .up : .down }
        return nil
    }

    static func length(_ p: [Pt]) -> Double { zip(p, p.dropFirst()).reduce(0) { $0 + $1.0.distance(to: $1.1) } }

    static func resample(_ p: [Pt], _ count: Int) -> [Pt] {
        let total = length(p)
        guard total > 0, p.count > 1 else { return Array(repeating: p[0], count: count) }
        var out = [p[0]], seg = 1, walked = 0.0
        for i in 1..<count {
            let target = total * Double(i) / Double(count - 1)
            while seg < p.count - 1, walked + p[seg - 1].distance(to: p[seg]) < target {
                walked += p[seg - 1].distance(to: p[seg]); seg += 1
            }
            let d = p[seg - 1].distance(to: p[seg])
            let f = d > 0 ? min(1, (target - walked) / d) : 0
            out.append(Pt(p[seg - 1].x + (p[seg].x - p[seg - 1].x) * f, p[seg - 1].y + (p[seg].y - p[seg - 1].y) * f))
        }
        return out
    }

    static func rotate(_ p: [Pt], _ a: Double) -> [Pt] {
        p.map { Pt($0.x * cos(a) - $0.y * sin(a), $0.x * sin(a) + $0.y * cos(a)) }
    }

    /// 1x1 qutiga keltiradi; juda cho'ziq shakllarda nisbat saqlanadi.
    static func normalize(_ p: [Pt]) -> [Pt] {
        let xs = p.map(\.x), ys = p.map(\.y)
        var w = max(xs.max()! - xs.min()!, 1e-9), h = max(ys.max()! - ys.min()!, 1e-9)
        if min(w, h) / max(w, h) < 0.35 { w = max(w, h); h = w }
        let cx = (xs.max()! + xs.min()!) / 2, cy = (ys.max()! + ys.min()!) / 2
        return p.map { Pt(($0.x - cx) / w, ($0.y - cy) / h) }
    }

    static func mean(_ a: [Pt], _ b: [Pt]) -> Double {
        zip(a, b).reduce(0) { $0 + $1.0.distance(to: $1.1) } / Double(a.count)
    }

    static func cyclicDistance(_ c: [Pt], _ t: [Pt]) -> Double {
        var best = Double.infinity
        let rev = Array(c.reversed())
        for shift in stride(from: 0, to: n, by: 2) {
            var d1 = 0.0, d2 = 0.0
            for i in 0..<n {
                let q = t[(i + shift) % n]
                d1 += c[i].distance(to: q); d2 += rev[i].distance(to: q)
            }
            best = min(best, d1, d2)
        }
        return best / Double(n)
    }
}
