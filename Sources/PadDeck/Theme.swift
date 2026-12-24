import PadCore
import SwiftUI

/// Panel dizayni. Har biri o'z joylashuviga ega: sezish joylari ham rasm bilan birga ko'chadi.
enum PadStyle: String, Codable, CaseIterable, Identifiable {
    case tomchiB, tomchiA, tomchiC, sharlar, kristall, markaz, halqa, dok, klassik, kontur, ekvalayzer, minimal
    var id: String { rawValue }
    var title: String {
        switch self {
        case .tomchiB: T("Tomchi B", "Капля B", "Droplet B")
        case .tomchiA: T("Tomchi A", "Капля A", "Droplet A")
        case .tomchiC: T("Tomchi C", "Капля C", "Droplet C")
        case .sharlar: T("Sharlar", "Шары", "Spheres")
        case .kristall: T("Kristall", "Кристалл", "Crystal")
        case .markaz: T("Markaz", "Пункт", "Center")
        case .halqa: T("Halqa", "Кольцо", "Ring")
        case .dok: T("Dok", "Док", "Dock")
        case .klassik: T("Klassik", "Классика", "Classic")
        case .kontur: T("Kontur", "Контур", "Outline")
        case .ekvalayzer: T("Ekvalayzer", "Эквалайзер", "Equalizer")
        case .minimal: T("Minimal", "Минимал", "Minimal")
        }
    }
    var layout: PadLayout {
        var l = PadLayout()
        switch self {
        case .tomchiA, .tomchiC, .markaz: l.slidersRight = true
        case .sharlar: l.side = 0.235
        case .halqa: l.top = 0.30; l.bottom = 0.25
        case .dok: l.flipped = true; l.top = 0.25; l.bottom = 0.18
        case .klassik: l.wideButtons = true; l.side = 0.12; l.top = 0.21
        case .tomchiB, .kristall, .kontur, .ekvalayzer, .minimal: break
        }
        return l
    }
    var isTomchi: Bool { [.tomchiA, .tomchiB, .tomchiC, .sharlar].contains(self) }
    /// 5 ta tugma alohida-alohida shishada.
    var separateButtons: Bool { [.tomchiA, .markaz, .sharlar, .ekvalayzer].contains(self) }
    /// Hamma narsa bitta yaxlit shisha ustida.
    var isSlab: Bool { self == .kristall || self == .minimal }
}

/// Panel ranglari. `asl` — har bir dizaynning o'z rangi.
enum PadColor: String, Codable, CaseIterable, Identifiable {
    case asl, okean, shafaq, zumrad, sakura, neon, oltin, oqqora
    var id: String { rawValue }
    var title: String {
        switch self {
        case .asl: T("Asl rangi", "Исходный", "Original")
        case .okean: T("Okean", "Океан", "Ocean")
        case .shafaq: T("Shafaq", "Закат", "Sunset")
        case .zumrad: T("Zumrad", "Изумруд", "Emerald")
        case .sakura: T("Gilos guli", "Сакура", "Blossom")
        case .neon: T("Neon", "Неон", "Neon")
        case .oltin: T("Oltin", "Золото", "Gold")
        case .oqqora: T("Oq-qora", "Чёрно-белый", "Mono")
        }
    }
}

struct Palette {
    var vol: [Color], bri: [Color], seek: [Color], pick: [Color], rim: [Color]
    /// To'ldirish rangi och: ustidagi belgi qora bo'lishi kerak.
    var light = false

    func colors(_ z: Zone) -> [Color] {
        switch z { case .volume: vol; case .brightness: bri; case .seek: seek; case .buttons, .shape: pick }
    }
    func fill(_ z: Zone) -> LinearGradient { LinearGradient(colors: colors(z), startPoint: .top, endPoint: .bottom) }
    func ink(onFill: Bool) -> Color { light && onFill ? Color(white: 0.12) : .white }

    private static func c(_ h: UInt32) -> Color {
        Color(red: Double(h >> 16 & 255) / 255, green: Double(h >> 8 & 255) / 255, blue: Double(h & 255) / 255)
    }
    static func of(_ p: PadColor, _ s: PadStyle) -> Palette {
        switch p {
        case .asl:
            switch s {
            case .kristall, .markaz, .minimal: return of(.oqqora, s)
            case .kontur: return of(.neon, s)
            case .klassik:
                func two(_ v: UInt32) -> [Color] { [c(v), c(v)] }
                return Palette(vol: two(0x1AE0CC), bri: two(0xFFCC29), seek: two(0x38E66B), pick: two(0xFF8029), rim: two(0xFFFFFF))
            case .ekvalayzer:
                return Palette(vol: [c(0xFF4D4D), c(0xFFD23F), c(0x3DDC84), c(0x3DDC84)], bri: [c(0xFFF1C9), c(0xFFB13D), c(0xFF8A1F)], seek: [c(0x7CFFB2), c(0x3DDC84)], pick: [c(0x3DDC84), c(0x14A05A)], rim: [c(0x3DDC84), c(0xFFD23F), c(0x3DDC84)])
            case .halqa:
                let v = [c(0x8CD9FF), c(0x8C73FF)]
                return Palette(vol: v, bri: v, seek: v, pick: v, rim: [c(0x8CD9FF), c(0x8C73FF), c(0x8CD9FF)])
            case .dok:
                let v = [c(0xFF73BF), c(0xA666FF), c(0x4D99FF)]
                return Palette(vol: v, bri: v, seek: v, pick: v, rim: [c(0xFF73BF), c(0xA666FF), c(0x4D99FF), c(0xFF73BF)])
            default:
                return Palette(vol: [c(0x59D9FF), c(0x4059FF)], bri: [c(0xFFCC59), c(0xFF734D)], seek: [c(0x8CFFD9), c(0x33B3E6)], pick: [c(0x59D9FF), c(0x4059FF)],
                               rim: [.cyan, .blue, .purple, .pink, .orange, .yellow, .mint, .cyan])
            }
        case .okean: return Palette(vol: [c(0x3FE0E8), c(0x0B5FC4)], bri: [c(0x9BF2E0), c(0x189BB4)], seek: [c(0xB9F6FF), c(0x2E9FE0)], pick: [c(0x3FD0F0), c(0x0B5FC4)], rim: [c(0x3FE0E8), c(0x0B5FC4), c(0x9BF2E0), c(0x3FE0E8)])
        case .shafaq: return Palette(vol: [c(0xFF8A5C), c(0xD6246E)], bri: [c(0xFFD166), c(0xF4743B)], seek: [c(0xFFC59E), c(0xF0527A)], pick: [c(0xFF8A5C), c(0xD6246E)], rim: [c(0xFFD166), c(0xF4743B), c(0xD6246E), c(0x7A2E9E), c(0xFFD166)])
        case .zumrad: return Palette(vol: [c(0x4BE3A0), c(0x087F5B)], bri: [c(0xD3F36B), c(0x5C9E1F)], seek: [c(0xB6FFD8), c(0x1FB57A)], pick: [c(0x3DD594), c(0x087F5B)], rim: [c(0x4BE3A0), c(0x087F5B), c(0xD3F36B), c(0x4BE3A0)])
        case .sakura: return Palette(vol: [c(0xFF9EC7), c(0xE0457B)], bri: [c(0xFFD3B8), c(0xF27E93)], seek: [c(0xFFDCEB), c(0xF078A8)], pick: [c(0xFF8FBD), c(0xD93A74)], rim: [c(0xFF9EC7), c(0xFFFFFF), c(0xE0457B), c(0xFFD3B8), c(0xFF9EC7)])
        case .neon: return Palette(vol: [c(0xFF3DF2), c(0x7A1CFF)], bri: [c(0x2BFFF1), c(0x0085FF)], seek: [c(0xC8FF3D), c(0x14D98B)], pick: [c(0xFF3DF2), c(0x7A1CFF)], rim: [c(0xFF3DF2), c(0x7A1CFF), c(0x2BFFF1), c(0xC8FF3D), c(0xFF3DF2)])
        case .oltin: return Palette(vol: [c(0xFFE29A), c(0xB8791B)], bri: [c(0xFFF1C9), c(0xD9A441)], seek: [c(0xFFF1C9), c(0xD9A441)], pick: [c(0xE8B04A), c(0x9A6210)], rim: [c(0xFFF1C9), c(0xB8791B), c(0xFFE29A), c(0x8A5A12), c(0xFFF1C9)])
        case .oqqora:
            let v = [Color.white, Color(white: 0.80)]
            return Palette(vol: v, bri: v, seek: v, pick: v, rim: [.white, .white.opacity(0.25), .white.opacity(0.7), .white], light: true)
        }
    }
}

/// Halqa bo'lagi: burchaklar gradusda, soat mili bo'yicha (0 — o'ng, 90 — past).
struct RingArc: Shape {
    var a: Double, b: Double, w: CGFloat, band: CGFloat
    static func point(_ d: Double, _ s: CGSize, _ band: CGFloat) -> CGPoint {
        let t = d * .pi / 180
        return CGPoint(x: s.width / 2 + (s.width - band) / 2 * cos(t), y: s.height / 2 + (s.height - band) / 2 * sin(t))
    }
    func path(in r: CGRect) -> Path {
        Path { p in for i in 0...60 { let c = Self.point(a + (b - a) * Double(i) / 60, r.size, band); if i == 0 { p.move(to: c) } else { p.addLine(to: c) } } }
            .strokedPath(StrokeStyle(lineWidth: w, lineCap: .round, lineJoin: .round))
            // Chiziqning ichki kesishmalari hoshiyada ko'rinib qolmasin.
            .normalized(eoFill: false)
    }
}
