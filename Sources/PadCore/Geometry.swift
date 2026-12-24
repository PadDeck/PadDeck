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
    public var side = 0.12
    public var top = 0.21
    public var bottom = 0.20
    /// Trackpad eni / bo'yi.
    public var aspect = 1.625
    public var enabled: Set<Zone> = Set(Zone.allCases)
    public init() {}

    /// Zonaning to'rtburchagi (pastki chap burchakdan, normallashgan).
    public func rect(_ z: Zone) -> CGRect {
        let t = enabled.contains(.buttons) ? top : 0
        let l = enabled.contains(.brightness) ? side : 0
        let r = enabled.contains(.volume) ? side : 0
        let b = enabled.contains(.seek) ? bottom : 0
        switch z {
        case .buttons: return CGRect(x: 0, y: 1 - top, width: 1, height: top)
        case .brightness: return CGRect(x: 0, y: 0, width: side, height: 1 - t)
        case .volume: return CGRect(x: 1 - side, y: 0, width: side, height: 1 - t)
        case .seek: return CGRect(x: l, y: 0, width: 1 - l - r, height: bottom)
        case .shape: return CGRect(x: l, y: b, width: 1 - l - r, height: 1 - t - b)
        }
    }

    public func zone(at p: Pt) -> Zone? {
        if enabled.contains(.buttons), p.y >= 1 - top { return .buttons }
        if enabled.contains(.brightness), p.x <= side { return .brightness }
        if enabled.contains(.volume), p.x >= 1 - side { return .volume }
        if enabled.contains(.seek), p.y <= bottom { return .seek }
        return enabled.contains(.shape) ? .shape : nil
    }
}
