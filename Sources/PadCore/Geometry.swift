import CoreGraphics
import Foundation

/// Trackpad nuqtasi: 0...1, y yuqoriga qarab o'sadi.
public struct Pt: Equatable, Sendable {
    public var x: Double, y: Double
    public init(_ x: Double, _ y: Double) { self.x = x; self.y = y }
    public func distance(to o: Pt) -> Double { hypot(x - o.x, y - o.y) }
}

public enum Zone: String, Sendable, CaseIterable {
    case volume, brightness, seek, buttons, shape
}

public struct PadLayout: Equatable, Sendable {
    public var side = 0.155
    public var top = 0.22
    public var bottom = 0.20
    /// Ikkala slayder o'ngda, yonma-yon (yorqinlik ovozning chap yonida).
    public var slidersRight = false
    /// Tugmalar pastda, video chizig'i tepada.
    public var flipped = false
    /// Tugmalar butun eni bo'ylab, slayderlar ularning tagidan boshlanadi (eski joylashuv).
    public var wideButtons = false
    /// Trackpad eni / bo'yi.
    public var aspect = 1.625
    public var enabled: Set<Zone> = Set(Zone.allCases)
    public init() {}

    /// Zonaning to'rtburchagi (pastki chap burchakdan, normallashgan).
    public func rect(_ z: Zone) -> CGRect {
        let bri = enabled.contains(.brightness) ? side : 0, vol = enabled.contains(.volume) ? side : 0
        let l = slidersRight ? 0 : bri, w = 1 - bri - vol
        let (upper, lower): (Zone, Zone) = flipped ? (.seek, .buttons) : (.buttons, .seek)
        let size: (Zone) -> Double = { $0 == .buttons ? top : bottom }
        let t = enabled.contains(upper) ? size(upper) : 0, b = enabled.contains(lower) ? size(lower) : 0
        // Slayderlarning tik oralig'i
        let cut = wideButtons && enabled.contains(.buttons) ? top : 0, y0 = flipped ? cut : 0
        switch z {
        case .volume: return CGRect(x: 1 - side, y: y0, width: side, height: 1 - cut)
        case .brightness: return CGRect(x: slidersRight ? 1 - vol - side : 0, y: y0, width: side, height: 1 - cut)
        case .buttons where wideButtons: return CGRect(x: 0, y: flipped ? 0 : 1 - top, width: 1, height: top)
        case .buttons, .seek:
            let h = size(z)
            return CGRect(x: l, y: z == upper ? 1 - h : 0, width: w, height: h)
        case .shape: return CGRect(x: l, y: b, width: w, height: 1 - t - b)
        }
    }

    /// Trackpad chetidan biroz chiqib ketgan nuqta ham eng yaqin zonaga tegishli.
    public func zone(at p: Pt) -> Zone? {
        let q = Pt(min(1, max(0, p.x)), min(1, max(0, p.y)))
        return (wideButtons ? [Zone.buttons, .volume, .brightness, .seek, .shape] : [.volume, .brightness, .buttons, .seek, .shape]).first { z in
            guard enabled.contains(z) else { return false }
            let r = rect(z)
            return q.x >= r.minX && q.x <= r.maxX && q.y >= r.minY && q.y <= r.maxY
        }
    }
}
