import CoreGraphics
import Foundation

public struct Touch: Sendable {
    public var id: Int
    public var pos: Pt
    /// Barmoq aynan shu kadrda tegdi.
    public var isNew: Bool
    public init(id: Int, pos: Pt, isNew: Bool = false) { self.id = id; self.pos = pos; self.isNew = isNew }
}

public enum PadEvent: Equatable, Sendable {
    case began(Zone)
    case finger(Pt)
    /// Nisbiy o'zgarish (-1...1 ulushda).
    case levelDelta(Zone, Double)
    /// To'g'ridan-to'g'ri qiymat (0...1).
    case levelSet(Zone, Double)
    case seek(Int)
    case highlight(Int?)
    case trigger(Int)
    case stroke([Pt])
    case shape(PadShape?)
    case ended(Zone)
}

/// Trackpad kadrlarini hodisalarga aylantiradi. Tizimga bog'liq emas, shuning uchun to'liq testlanadi.
public struct PadEngine {
    public var layout = PadLayout()
    public var buttonCount = 5
    public var absoluteLevels = false
    public var sensitivity = 1.0
    public private(set) var isActive = false

    private struct Tracked {
        var device: Int, id: Int, zone: Zone
        var start: Pt, last: Pt, anchor: Pt
        var startTime: Double
        var maxTravel = 0.0
        var moving = false
        var highlight: Int?
        var stroke: [Pt] = []
    }
    private struct DeviceState { var down: Set<Int> = []; var ignored: Set<Int> = []; var time = -1.0 }

    private var devices: [Int: DeviceState] = [:]
    private var tracked: Tracked?

    static let seekStep = 0.07
    static let tapTravel = 0.03
    static let tapTime = 0.5
    static let deadZone = 0.012
    static let staleAfter = 0.15

    public init() {}

    /// Tugma bosilgunga qadar trackpad ustida turgan barmoqlar hisobga olinmaydi,
    /// aks holda kursorni yurgizayotgan barmoq tasodifan nimanidir ishga tushiradi.
    public mutating func activate(time: Double) {
        guard !isActive else { return }
        isActive = true
        tracked = nil
        for (k, d) in devices {
            var d = d
            d.ignored = time - d.time > Self.staleAfter ? [] : d.down
            devices[k] = d
        }
    }

    /// Tugma qo'yib yuborildi: tugallanmagan harakat bekor bo'ladi.
    public mutating func deactivate() -> [PadEvent] {
        isActive = false
        defer { tracked = nil }
        return tracked.map { [.ended($0.zone)] } ?? []
    }

    public mutating func process(device: Int, touches: [Touch], time: Double) -> [PadEvent] {
        var d = devices[device] ?? DeviceState()
        let ids = Set(touches.map(\.id))
        d.down = ids
        d.time = time
        d.ignored.formIntersection(ids)
        for t in touches where t.isNew { d.ignored.remove(t.id) }
        devices[device] = d
        guard isActive else { return [] }

        if var t = tracked {
            guard t.device == device else { return [] }
            guard let touch = touches.first(where: { $0.id == t.id }) else {
                tracked = nil
                // Qolgan barmoqlar yangi harakat boshlamasin.
                devices[device]?.ignored.formUnion(ids)
                return finish(t, time: time)
            }
            let events = move(&t, to: touch.pos)
            tracked = t
            return events
        }

        guard let touch = touches.first(where: { !d.ignored.contains($0.id) }) else { return [] }
        guard let zone = layout.zone(at: touch.pos) else {
            devices[device]?.ignored.insert(touch.id)
            return []
        }
        return begin(device: device, touch: touch, zone: zone, time: time)
    }

    private mutating func begin(device: Int, touch: Touch, zone: Zone, time: Double) -> [PadEvent] {
        var t = Tracked(device: device, id: touch.id, zone: zone, start: touch.pos, last: touch.pos,
                        anchor: touch.pos, startTime: time)
        var out: [PadEvent] = [.began(zone), .finger(touch.pos)]
        switch zone {
        case .buttons:
            t.highlight = button(at: touch.pos)
            out.append(.highlight(t.highlight))
        case .volume, .brightness:
            if absoluteLevels { out.append(.levelSet(zone, absolute(touch.pos))) }
        case .shape:
            t.stroke = [touch.pos]
            out.append(.stroke(t.stroke))
        case .seek: break
        }
        tracked = t
        return out
    }

    private func move(_ t: inout Tracked, to p: Pt) -> [PadEvent] {
        guard p != t.last else { return [] }
        var out: [PadEvent] = [.finger(p)]
        t.maxTravel = max(t.maxTravel, p.distance(to: t.start))
        switch t.zone {
        case .volume, .brightness:
            if absoluteLevels {
                out.append(.levelSet(t.zone, absolute(p)))
            } else if t.moving {
                let usable = max(0.1, layout.rect(t.zone).height)
                out.append(.levelDelta(t.zone, (p.y - t.last.y) / usable * sensitivity))
            } else if abs(p.y - t.start.y) > Self.deadZone {
                t.moving = true
            }
        case .seek:
            let steps = Int((p.x - t.anchor.x) / Self.seekStep)
            if steps != 0 {
                t.anchor.x += Double(steps) * Self.seekStep
                for _ in 0..<abs(steps) { out.append(.seek(steps > 0 ? 1 : -1)) }
            }
        case .buttons:
            let h = button(at: p)
            if h != t.highlight { t.highlight = h; out.append(.highlight(h)) }
        case .shape:
            if let l = t.stroke.last, l.distance(to: p) > 0.004, t.stroke.count < 4000 {
                t.stroke.append(p)
                out.append(.stroke(t.stroke))
            }
        }
        t.last = p
        return out
    }

    private func finish(_ t: Tracked, time: Double) -> [PadEvent] {
        var out: [PadEvent] = []
        switch t.zone {
        case .buttons: if let h = t.highlight { out.append(.trigger(h)) }
        case .seek:
            if t.maxTravel < Self.tapTravel, time - t.startTime < Self.tapTime {
                out.append(.seek(t.start.x >= layout.rect(.seek).midX ? 1 : -1))
            }
        case .shape:
            // Shunchaki tegib ketish shakl hisoblanmaydi.
            if t.maxTravel > 0.06 { out.append(.shape(ShapeRecognizer.recognize(t.stroke, aspect: layout.aspect))) }
        case .volume, .brightness: break
        }
        out.append(.ended(t.zone))
        return out
    }

    /// Tugmalar chizig'idan markazga surilsa, tanlov bekor bo'ladi.
    private func button(at p: Pt) -> Int? {
        let r = layout.rect(.buttons)
        guard buttonCount > 0, layout.flipped ? p.y <= r.maxY + 0.08 : p.y >= r.minY - 0.08 else { return nil }
        return min(buttonCount - 1, max(0, Int((p.x - r.minX) / r.width * Double(buttonCount))))
    }

    /// Chetlarda 0 va 100% ga oson yetish uchun 8% zaxira.
    private func absolute(_ p: Pt) -> Double {
        let r = layout.rect(.volume), m = 0.08
        return min(1, max(0, ((p.y - r.minY) / r.height - m) / (1 - 2 * m)))
    }
}
