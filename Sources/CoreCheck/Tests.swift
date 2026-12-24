import Foundation
@testable import PadCore

struct RNG: RandomNumberGenerator {
    var s: UInt64
    mutating func next() -> UInt64 { s ^= s << 13; s ^= s >> 7; s ^= s << 17; return s }
}

func engine(_ f: (inout PadEngine) -> Void = { _ in }) -> PadEngine {
    var e = PadEngine(); f(&e); e.activate(time: 0); return e
}
/// Barmoqni nuqtalar bo'ylab yurgizib, oxirida ko'taradi.
func drag(_ e: inout PadEngine, _ pts: [Pt], id: Int = 1, dt: Double = 0.01, lift: Bool = true) -> [PadEvent] {
    var out: [PadEvent] = [], t = 1.0
    for (i, p) in pts.enumerated() { out += e.process(device: 0, touches: [Touch(id: id, pos: p, isNew: i == 0)], time: t); t += dt }
    if lift { out += e.process(device: 0, touches: [], time: t) }
    return out
}
func line(_ a: Pt, _ b: Pt, _ n: Int = 40) -> [Pt] {
    (0...n).map { let f = Double($0) / Double(n); return Pt(a.x + (b.x - a.x) * f, a.y + (b.y - a.y) * f) }
}
func total(_ ev: [PadEvent]) -> Double { ev.reduce(0) { if case .levelDelta(_, let d) = $1 { return $0 + d }; return $0 } }
func seeks(_ ev: [PadEvent]) -> [Int] { ev.compactMap { if case .seek(let d) = $0 { return d }; return nil } }
func triggers(_ ev: [PadEvent]) -> [Int] { ev.compactMap { if case .trigger(let d) = $0 { return d }; return nil } }

struct ZoneTests {
    func zones() {
        let l = PadLayout()
        check(l.zone(at: Pt(0.95, 0.5)) == .volume)
        check(l.zone(at: Pt(0.05, 0.5)) == .brightness)
        check(l.zone(at: Pt(0.5, 0.1)) == .seek)
        check(l.zone(at: Pt(0.5, 0.95)) == .buttons)
        // Slayderlar to'liq bo'yga: burchaklar ham ularniki.
        check(l.zone(at: Pt(0.99, 0.95)) == .volume && l.zone(at: Pt(0.01, 0.99)) == .brightness)
        check(l.zone(at: Pt(0.5, 0.5)) == .shape)
    }
    /// Chizilgan to'rtburchaklar bilan barmoq tegadigan joy har doim mos bo'lsin.
    func rectsMatchHitTest() {
        for variant in 0..<8 { for mask in 0..<32 {
            var l = PadLayout()
            l.slidersRight = variant & 1 == 1; l.flipped = variant & 2 == 2; l.wideButtons = variant & 4 == 4
            if variant == 3 { l.side = 0.235; l.top = 0.3 }
            l.enabled = Set(Zone.allCases.enumerated().filter { mask >> $0.offset & 1 == 1 }.map(\.element))
            for i in 0..<50 { for j in 0..<50 {
                let p = Pt((Double(i) + 0.5) / 50, (Double(j) + 0.5) / 50)
                let hits = l.enabled.filter { l.rect($0).contains(CGPoint(x: p.x, y: p.y)) }
                check(hits.count <= 1)
                check(hits.first == l.zone(at: p))
            } }
        } }
    }
}

struct EngineTests {
    func volumeUpAndDown() {
        var e = engine()
        let up = total(drag(&e, line(Pt(0.95, 0.1), Pt(0.95, 0.7))))
        check(up > 0.52 && up < 0.62)
        check(total(drag(&e, line(Pt(0.95, 0.7), Pt(0.95, 0.1)))) < -0.52)
    }
    func tapDoesNotChangeLevel() {
        var e = engine()
        check(total(drag(&e, [Pt(0.95, 0.5), Pt(0.951, 0.505), Pt(0.95, 0.5)])) == 0)
    }
    func volumeStaysCapturedOutsideZone() {
        var e = engine()
        let ev = drag(&e, line(Pt(0.95, 0.3), Pt(0.4, 0.9)))
        check(triggers(ev).isEmpty && total(ev) > 0.5)
        check(ev.last == .ended(.volume))
    }
    func absolute() {
        var e = engine { $0.absoluteLevels = true }
        let v = drag(&e, line(Pt(0.95, 0.0), Pt(0.95, 0.95))).compactMap { x -> Double? in
            if case .levelSet(.volume, let v) = x { return v }; return nil }
        check(v.first == 0 && v.last == 1)
    }
    func seekSwipeAndTap() {
        var e = engine()
        let r = seeks(drag(&e, line(Pt(0.2, 0.1), Pt(0.7, 0.1))))
        check(r.count == 7 && r.allSatisfy { $0 == 1 })
        check(seeks(drag(&e, line(Pt(0.7, 0.1), Pt(0.2, 0.1)))).allSatisfy { $0 == -1 })
        check(seeks(drag(&e, [Pt(0.8, 0.1), Pt(0.8, 0.101)])) == [1])
        check(seeks(drag(&e, [Pt(0.2, 0.1), Pt(0.2, 0.101)])) == [-1])
        check(seeks(drag(&e, [Pt(0.8, 0.1), Pt(0.8, 0.101)], dt: 0.5)).isEmpty)
    }
    func buttons() {
        var e = engine()
        for i in 0..<5 { check(triggers(drag(&e, [Pt(0.155 + 0.69 * (Double(i) + 0.5) / 5, 0.9)])) == [i]) }
        check(triggers(drag(&e, line(Pt(0.2, 0.9), Pt(0.99, 0.9)))) == [4])
        check(triggers(drag(&e, line(Pt(0.5, 0.9), Pt(0.5, 0.4)))).isEmpty)
        check(triggers(drag(&e, [Pt(1.0, 1.0)])).isEmpty)
        // Slayder o'chirilsa, tugmalar bo'shagan joyga yoyiladi.
        e.layout.enabled = [.buttons]
        check(triggers(drag(&e, [Pt(1.0, 1.0)])) == [4] && triggers(drag(&e, [Pt(0.0, 0.9)])) == [0])
    }
    /// Dok: tugmalar pastda, video tepada. Markaz: ikkala slayder o'ngda.
    func otherLayouts() {
        var e = engine { $0.layout.flipped = true }
        check(triggers(drag(&e, [Pt(0.5, 0.1)])) == [2] && triggers(drag(&e, line(Pt(0.5, 0.1), Pt(0.5, 0.6)))).isEmpty)
        check(seeks(drag(&e, [Pt(0.8, 0.95), Pt(0.8, 0.951)])) == [1])
        e = engine { $0.layout.slidersRight = true }
        check(drag(&e, line(Pt(0.77, 0.3), Pt(0.77, 0.6))).first == .began(.brightness))
        check(drag(&e, line(Pt(0.95, 0.3), Pt(0.95, 0.6))).first == .began(.volume))
        check(drag(&e, line(Pt(0.05, 0.3), Pt(0.05, 0.6))).first == .began(.shape))
        check(seeks(drag(&e, [Pt(0.4, 0.1), Pt(0.4, 0.101)])) == [1] && seeks(drag(&e, [Pt(0.3, 0.1), Pt(0.3, 0.101)])) == [-1])
        check(drag(&e, [Pt(1.05, 1.05)]).first == .began(.volume))
        // Klassik: burchaklar tugmalarniki, slayderlar pastroqdan boshlanadi.
        e = engine { $0.layout.wideButtons = true; $0.absoluteLevels = true }
        check(triggers(drag(&e, [Pt(0.99, 0.95)])) == [4] && triggers(drag(&e, [Pt(0.01, 0.95)])) == [0])
        check(drag(&e, [Pt(0.95, 0.77)]).contains(.levelSet(.volume, 1)) && drag(&e, [Pt(0.95, 0.01)]).contains(.levelSet(.volume, 0)))
    }
    func releaseCancels() {
        var e = engine()
        _ = drag(&e, [Pt(0.5, 0.9)], lift: false)
        check(e.deactivate() == [.ended(.buttons)])
        check(e.process(device: 0, touches: [], time: 3).isEmpty)
    }
    func inactiveIsSilent() {
        var e = PadEngine()
        check(drag(&e, line(Pt(0.95, 0), Pt(0.95, 1))).isEmpty)
    }
    func restingFingerIgnored() {
        var e = PadEngine()
        _ = e.process(device: 0, touches: [Touch(id: 3, pos: Pt(0.5, 0.9))], time: 1)
        e.activate(time: 1.01)
        check(e.process(device: 0, touches: [Touch(id: 3, pos: Pt(0.6, 0.9))], time: 1.02).isEmpty)
        check(e.process(device: 0, touches: [], time: 1.03).isEmpty)
        check(triggers(drag(&e, [Pt(0.5, 0.9)], id: 3)) == [2])
    }
    func staleTouchNotIgnored() {
        var e = PadEngine()
        _ = e.process(device: 0, touches: [Touch(id: 3, pos: Pt(0.5, 0.9))], time: 1)
        e.activate(time: 5)
        check(!e.process(device: 0, touches: [Touch(id: 3, pos: Pt(0.5, 0.9))], time: 5.1).isEmpty)
    }
    func secondFingerAndDeviceIgnored() {
        var e = engine()
        _ = e.process(device: 0, touches: [Touch(id: 1, pos: Pt(0.95, 0.3), isNew: true)], time: 1)
        check(e.process(device: 9, touches: [Touch(id: 1, pos: Pt(0.5, 0.9), isNew: true)], time: 1).isEmpty)
        let ev = e.process(device: 0, touches: [Touch(id: 2, pos: Pt(0.5, 0.9), isNew: true)], time: 1.1)
        check(ev == [.ended(.volume)])
        check(e.process(device: 0, touches: [Touch(id: 2, pos: Pt(0.55, 0.9))], time: 1.2).isEmpty)
        check(e.process(device: 0, touches: [], time: 1.3).isEmpty)
    }
    func tapInCenterIsNotShape() {
        var e = engine()
        check(!drag(&e, [Pt(0.5, 0.5), Pt(0.505, 0.5)]).contains { if case .shape = $0 { return true }; return false })
    }
    /// Tasodifiy kadrlar: har bir began uchun aynan bitta ended.
    func fuzz() {
        var r = RNG(s: 42), e = PadEngine(), open = 0
        func note(_ ev: [PadEvent]) {
            for x in ev { if case .began = x { open += 1 }; if case .ended = x { open -= 1 }
                check(open == 0 || open == 1) }
        }
        for i in 0..<100_000 {
            let t = Double(i) * 0.01
            if Int.random(in: 0..<40, using: &r) == 0 { if e.isActive { note(e.deactivate()) } else { e.activate(time: t) } }
            let touches = (0..<Int.random(in: 0...3, using: &r)).map { _ in
                Touch(id: Int.random(in: 0...4, using: &r),
                      pos: Pt(.random(in: -0.1...1.1, using: &r), .random(in: -0.1...1.1, using: &r)), isNew: .random(using: &r)) }
            note(e.process(device: Int.random(in: 0...1, using: &r), touches: touches, time: t))
        }
        note(e.deactivate()); check(open == 0)
    }
}

struct ShapeTests {
    static let aspect = 1.625
    static func path(_ s: PadShape, _ r: inout RNG) -> [Pt] {
        var v: [Pt]
        switch s {
        case .circle:
            let a0 = Double.random(in: 0...6.28, using: &r), over = Double.random(in: -0.35...0.35, using: &r)
            v = (0...60).map { let a = a0 + Double($0) / 60 * (2 * .pi + over); return Pt(cos(a), sin(a)) }
        case .triangle: v = [Pt(0, 1), Pt(1, -0.73), Pt(-1, -0.73), Pt(0, 1)]
        case .square: v = [Pt(-1, 1), Pt(1, 1), Pt(1, -1), Pt(-1, -1), Pt(-1, 1)]
        case .check: v = [Pt(-1, 1), Pt(0, -1), Pt(1, 1)]
        case .caret: v = [Pt(-1, -1), Pt(0, 1), Pt(1, -1)]
        case .zed: v = [Pt(-1, 1), Pt(1, 1), Pt(-1, -1), Pt(1, -1)]
        case .left: v = [Pt(1, 0), Pt(-1, 0)]
        case .right: v = [Pt(-1, 0), Pt(1, 0)]
        case .up: v = [Pt(0, -1), Pt(0, 1)]
        case .down: v = [Pt(0, 1), Pt(0, -1)]
        }
        if .random(using: &r), ![.left, .right, .up, .down].contains(s) { v.reverse() }
        v = v.map { Pt($0.x + .random(in: -0.08...0.08, using: &r) * (s == .circle ? 0 : 1),
                       $0.y + .random(in: -0.08...0.08, using: &r) * (s == .circle ? 0 : 1)) }
        let ang = Double.random(in: -0.2...0.2, using: &r), sx = Double.random(in: 0.15...0.26, using: &r)
        let sy = sx * Double.random(in: 0.8...1.25, using: &r)
        v = ShapeRecognizer.rotate(v, ang)
        // Qo'l titrashi va burchaklarning yumaloqlanishi
        var p = ShapeRecognizer.resample(v, 90).map { Pt($0.x * sx, $0.y * sy) }
        for _ in 0..<4 { for i in 1..<(p.count - 1) { p[i] = Pt((p[i-1].x + p[i].x + p[i+1].x) / 3, (p[i-1].y + p[i].y + p[i+1].y) / 3) } }
        return p.map { Pt(($0.x + .random(in: -0.003...0.003, using: &r)) / aspect + 0.5, $0.y + .random(in: -0.003...0.003, using: &r) + 0.5) }
    }
    func accuracy(_ s: PadShape) {
        var r = RNG(s: 7 &+ UInt64(s.rawValue.utf8.reduce(0) { $0 &* 31 &+ UInt64($1) }))
        var hist: [String: Int] = [:]
        for _ in 0..<400 { hist[ShapeRecognizer.recognize(Self.path(s, &r), aspect: Self.aspect)?.rawValue ?? "nil", default: 0] += 1 }
        print(s, hist)
        check(hist[s.rawValue, default: 0] >= 388)
    }
    func scribbleRejected() {
        var r = RNG(s: 99), accepted = 0
        for _ in 0..<300 {
            let v = (0..<12).map { _ in Pt(.random(in: 0.2...0.8, using: &r), .random(in: 0.25...0.75, using: &r)) }
            if ShapeRecognizer.recognize(v, aspect: Self.aspect) != nil { accepted += 1 }
        }
        print("scribble accepted", accepted); check(accepted < 10)
    }
    func degenerate() {
        check(ShapeRecognizer.recognize([], aspect: 1.6) == nil)
        check(ShapeRecognizer.recognize([Pt(0.5, 0.5), Pt(0.5, 0.5)], aspect: 1.6) == nil)
    }
}
