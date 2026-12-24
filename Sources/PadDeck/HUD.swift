import AppKit
import PadCore
import SwiftUI

extension Zone {
    var color: Color {
        switch self {
        case .volume: Color(red: 0.30, green: 0.62, blue: 1.00)
        case .brightness: Color(red: 1.00, green: 0.66, blue: 0.32)
        case .seek: Color(red: 0.32, green: 0.86, blue: 0.80)
        case .buttons: Color(red: 0.45, green: 0.50, blue: 1.00)
        case .shape: Color(red: 0.72, green: 0.52, blue: 1.00)
        }
    }
    var title: String {
        switch self {
        case .volume: T("Ovoz", "Громкость", "Volume")
        case .brightness: T("Yorqinlik", "Яркость", "Brightness")
        case .seek: T("Video", "Видео", "Video")
        case .buttons: T("Tugmalar", "Кнопки", "Buttons")
        case .shape: T("Shakllar", "Фигуры", "Shapes")
        }
    }
    var symbol: String {
        switch self {
        case .volume: "speaker.wave.2.fill"
        case .brightness: "sun.max.fill"
        case .seek: "forward.fill"
        case .buttons: "square.grid.3x1.below.line.grid.1x2"
        case .shape: "scribble.variable"
        }
    }
}

extension PadShape {
    var title: String {
        switch self {
        case .circle: T("Aylana", "Круг", "Circle")
        case .triangle: T("Uchburchak", "Треугольник", "Triangle")
        case .square: T("Kvadrat", "Квадрат", "Square")
        case .check: T("V belgisi", "Галочка V", "V mark")
        case .caret: T("Tepa burchak", "Уголок вверх", "Caret")
        case .zed: T("Z harfi", "Буква Z", "Letter Z")
        case .left: T("Chapga chiziq", "Линия влево", "Line left")
        case .right: T("O‘ngga chiziq", "Линия вправо", "Line right")
        case .up: T("Tepaga chiziq", "Линия вверх", "Line up")
        case .down: T("Pastga chiziq", "Линия вниз", "Line down")
        }
    }
    var symbol: String {
        switch self {
        case .circle: "circle"
        case .triangle: "triangle"
        case .square: "square"
        case .check: "chevron.down"
        case .caret: "chevron.up"
        case .zed: "z.square"
        case .left: "arrow.left"
        case .right: "arrow.right"
        case .up: "arrow.up"
        case .down: "arrow.down"
        }
    }
}

enum HUDContent: Equatable {
    case none
    case level(Zone, Double)
    case buttons(Int?)
    case seek(Int)
    case message(symbol: String, text: String, ok: Bool)
}

final class HUDModel: ObservableObject {
    @Published var mapVisible = false
    @Published var content = HUDContent.none
    @Published var zone: Zone?
    @Published var finger: Pt?
    @Published var stroke: [Pt] = []
    @Published var highlight: Int?
    @Published var levels: [Zone: Double] = [:]
    @Published var settings = Settings()
}

struct ActionIcon: View {
    let action: PadAction
    var size: CGFloat = 16
    var symbol: String?
    var body: some View {
        if let icon = action.appIcon {
            Image(nsImage: icon).resizable().frame(width: size * 1.35, height: size * 1.35)
        } else {
            Image(systemName: symbol ?? action.kind.symbol).font(.system(size: size, weight: .semibold)).frame(height: size * 1.35)
        }
    }
}

extension Zone {
    func levelSymbol(_ v: Double) -> String {
        guard self == .volume else { return v < 0.5 ? "sun.min.fill" : "sun.max.fill" }
        return v <= 0.001 ? "speaker.slash.fill" : v < 0.34 ? "speaker.wave.1.fill" : v < 0.67 ? "speaker.wave.2.fill" : "speaker.wave.3.fill"
    }
}

/// Suv yuzasi: sath `level`, to'lqin `phase` bo'yicha suriladi. 0 va 100% da yuza tekislanadi.
struct Water: Shape {
    var level: Double, phase: Double, amp: CGFloat
    var closed = true
    var animatableData: Double { get { level } set { level = newValue } }
    func path(in r: CGRect) -> Path {
        let v = min(1, max(0, level)), a = amp * CGFloat(min(1, 12 * min(v, 1 - v))), y = r.maxY - r.height * v
        return Path { p in
            if closed, v <= 0 { return }
            for i in 0...32 { let q = Double(i) / 32, c = CGPoint(x: r.minX + r.width * q, y: y + a * CGFloat(sin(q * 6.6 + phase)))
                if i == 0 { p.move(to: c) } else { p.addLine(to: c) } }
            if closed { p.addLine(to: CGPoint(x: r.maxX, y: r.maxY)); p.addLine(to: CGPoint(x: r.minX, y: r.maxY)); p.closeSubpath() }
        }
    }
}

/// Trackpadning nusxasi. Ko'rinishi `settings.style`, ranglari `settings.color` dan olinadi.
/// O'lchamlar 600 birlik enga nisbatan berilgan. Shisha alohida qatlamda: konteyner ustiga chizilgan hoshiyani yutib yuboradi.
struct PadMapView: View {
    let settings: Settings
    var zone: Zone?
    var finger: Pt?
    var stroke: [Pt] = []
    var highlight: Int?
    var content = HUDContent.none
    var levels: [Zone: Double] = [.volume: 0.72, .brightness: 0.55]
    /// Suv faqat panel ochiq turganda to'lqinlanadi.
    var animated = false
    var phase = 0.6
    var onTap: ((Zone) -> Void)?
    @Environment(\.accessibilityReduceMotion) private var calm

    private struct Piece: Identifiable { let id: String; let zone: Zone; var index: Int?; let shape: AnyShape; let frame: CGRect }
    private struct Metrics { let size: CGSize, k: CGFloat, layout: PadLayout }

    private var style: PadStyle { settings.style }
    private var palette: Palette { .of(settings.color, settings.style) }
    private static let order: [Zone] = [.shape, .seek, .buttons, .brightness, .volume]
    // Halqa bo'laklari
    private static let band: CGFloat = 62
    private static let arcs: [Zone: (Double, Double)] = [.buttons: (-130, -50), .volume: (-30, 32), .brightness: (148, 210), .seek: (54, 126)]

    var body: some View {
        GeometryReader { geo in
            let m = Metrics(size: geo.size, k: geo.size.width / 600, layout: settings.layout)
            let all = pieces(m)
            ZStack(alignment: .topLeading) {
                GlassEffectContainer(spacing: 0) {
                    ZStack(alignment: .topLeading) {
                        // Tiniq shisha oq fonda matnni yutib yuboradi, yengil to'q qatlam uni o'qiladigan qiladi.
                        ForEach(all) { p in ground(p).glassEffect(.clear, in: p.shape).placed(p.frame) }
                    }.frame(width: m.size.width, height: m.size.height, alignment: .topLeading)
                }
                ForEach(Self.order, id: \.self) { z in if z == .shape || settings.isOn(z) { zoneView(z, m, all) } }
                ForEach(all) { rim($0, m.k) }
                if stroke.count > 1 { strokePath(m) }
                if let finger, zone != .seek || ticks { glow(finger, m) }
            }
        }
        .aspectRatio(1.625, contentMode: .fit)
        .environment(\.colorScheme, .dark)
        .animation(.easeOut(duration: 0.18), value: zone)
    }

    /// Shisha ustidagi rang. Panel faol oyna bo'lmagani uchun macOS shisha tusini (tint) o'chiradi, rang shu qatlam bilan beriladi.
    private func ground(_ p: Piece) -> some View {
        let c = palette.colors(p.zone)[0], on = isOn(p)
        let wash: [Color] = style != .klassik || p.zone == .shape ? [.clear, .clear] : [c.opacity(on ? 0.85 : 0.5), c.opacity(on ? 0.6 : 0.28)]
        let dark = switch style { case .kontur, .ekvalayzer: 0.62; case .minimal: 0.46; case .klassik: 0.24; default: 0.34 }
        return p.shape.fill(.black.opacity(dark)).overlay(p.shape.fill(LinearGradient(colors: wash, startPoint: .top, endPoint: .bottom)))
    }

    // MARK: Joylashuv

    private func frame(_ z: Zone, _ m: Metrics) -> CGRect {
        let r = m.layout.rect(z), s = m.size
        return CGRect(x: r.minX * s.width, y: (1 - r.maxY) * s.height, width: r.width * s.width, height: r.height * s.height).insetBy(dx: 4 * m.k, dy: 4 * m.k)
    }
    private func cell(_ i: Int, _ m: Metrics) -> CGRect {
        let f = frame(.buttons, m), w = f.width / 5
        return CGRect(x: f.minX + CGFloat(i) * w, y: f.minY, width: w, height: f.height)
    }
    /// Dokdagi naycha: tagida belgi uchun joy qoladi.
    private func tube(_ z: Zone, _ m: Metrics) -> CGRect {
        let f = frame(z, m), w = (zone == z ? 46 : 32) * m.k
        return CGRect(x: f.midX - w / 2, y: f.minY, width: w, height: f.height - 52 * m.k)
    }
    private func ball(_ z: Zone, _ m: Metrics) -> CGRect {
        let f = frame(z, m), d = min(f.width, f.height), c = frame(.shape, m).midY
        return CGRect(x: f.midX - d / 2, y: c - d / 2, width: d, height: d)
    }
    private func ringPoint(_ i: Int, _ m: Metrics) -> CGPoint {
        // Belgilar tugma sezish joylarining o'rtasiga to'g'ri kelsin.
        let b = Self.band * m.k, x = (cell(i, m).midX - m.size.width / 2) / ((m.size.width - b) / 2)
        return RingArc.point(-acos(min(1, max(-1, Double(x)))) * 180 / .pi, m.size, b)
    }

    private func pieces(_ m: Metrics) -> [Piece] {
        let k = m.k, whole = CGRect(origin: .zero, size: m.size)
        func rr(_ r: CGFloat, _ f: CGRect) -> AnyShape { AnyShape(RoundedRectangle(cornerRadius: min(r * k, min(f.width, f.height) / 2), style: .continuous)) }
        if style.isSlab { return [Piece(id: "slab", zone: .shape, shape: rr(44, whole), frame: whole)] }
        return Self.order.filter { $0 == .shape || settings.isOn($0) }.flatMap { z -> [Piece] in
            let f = frame(z, m), id = z.rawValue
            if style == .halqa, let a = Self.arcs[z] {
                return [Piece(id: id, zone: z, shape: AnyShape(RingArc(a: a.0, b: a.1, w: Self.band * k, band: Self.band * k)), frame: whole)]
            }
            switch z {
            case .volume, .brightness:
                if style == .dok { return [Piece(id: id, zone: z, shape: AnyShape(Capsule()), frame: tube(z, m))] }
                if style == .sharlar { return [Piece(id: id, zone: z, shape: AnyShape(Circle()), frame: ball(z, m))] }
            case .buttons where style.separateButtons:
                return (0..<5).map { i in
                    let c = cell(i, m).insetBy(dx: 3 * k, dy: 0)
                    if style == .tomchiA || style == .ekvalayzer { return Piece(id: "\(id)\(i)", zone: z, index: i, shape: rr(style == .tomchiA ? 28 : 16, c), frame: c) }
                    let d = min(c.width, c.height)
                    return Piece(id: "\(id)\(i)", zone: z, index: i, shape: AnyShape(Circle()), frame: CGRect(x: c.midX - d / 2, y: c.midY - d / 2, width: d, height: d))
                }
            default: break
            }
            return [Piece(id: id, zone: z, shape: rr(radius, f), frame: f)]
        }
    }

    /// Yorug'lik rangi. Ekvalayzerda gradientning tepasi qizil, shuning uchun pastki rangi olinadi.
    private func accent(_ z: Zone) -> Color { let c = palette.colors(z); return style == .ekvalayzer ? c.last! : c[0] }
    private var radius: CGFloat {
        switch style { case .markaz, .dok: 34; case .klassik: 23; case .kontur: 26; case .ekvalayzer: 18; default: 40 }
    }

    private func isOn(_ p: Piece) -> Bool { p.index.map { highlight == $0 } ?? (zone == p.zone && !style.isSlab) }

    private func rim(_ p: Piece, _ k: CGFloat) -> some View {
        let on = isOn(p), line = style == .kontur || (style == .klassik && p.zone != .shape), w = (on ? 3 : style == .kontur ? 2.4 : style.isTomchi ? 1.4 : 1) * k
        let paint = line ? AnyShapeStyle(palette.fill(p.zone)) : style.isTomchi || on ? AnyShapeStyle(AngularGradient(colors: palette.rim, center: .center))
            : AnyShapeStyle(LinearGradient(colors: [.white.opacity(0.7), .white.opacity(0.1), .white.opacity(0.35)], startPoint: .topLeading, endPoint: .bottomTrailing))
        return p.shape.stroke(paint, lineWidth: w).opacity(on || style == .kontur ? 1 : 0.65)
            .shadow(color: accent(p.zone).opacity(on && p.zone != .shape ? 0.8 : style == .kontur ? 0.55 : 0), radius: (on ? 12 : 6) * k)
            .placed(p.frame).allowsHitTesting(false)
    }

    // MARK: Zonalar

    /// Ovoz o'chgan paytda shu tugma uni yoqadi: belgisi va yozuvi ham shuni aytadi.
    private func unmutes(_ a: PadAction) -> Bool { a.kind == .mute && levels[.volume].map { $0 < 0.005 } == true }
    private func icon(_ a: PadAction, _ size: CGFloat) -> ActionIcon { ActionIcon(action: a, size: size, symbol: unmutes(a) ? "speaker.wave.2.fill" : nil) }
    private func title(_ a: PadAction) -> String { unmutes(a) ? T("Ovozni yoqish", "Включить звук", "Unmute") : a.title }

    private func zoneView(_ z: Zone, _ m: Metrics, _ all: [Piece]) -> some View {
        let f = frame(z, m)
        return ZStack(alignment: .topLeading) {
            switch z {
            case .volume, .brightness: slider(z, m, all.first { $0.zone == z })
            case .buttons: buttons(m, all)
            case .seek: seek(m)
            case .shape: center(m.k).foregroundStyle(.white).legible(m.k).placed(f)
            }
            Color.clear.contentShape(Rectangle()).onTapGesture { onTap?(z) }.placed(f).allowsHitTesting(onTap != nil)
                .accessibilityLabel(z.title)
        }
        .frame(width: m.size.width, height: m.size.height, alignment: .topLeading)
    }

    @ViewBuilder private func slider(_ z: Zone, _ m: Metrics, _ p: Piece?) -> some View {
        let k = m.k, on = zone == z, level = levels[z], v = level ?? 0, f = p?.zone == z ? p!.frame : frame(z, m)
        let icon = Image(systemName: z.levelSymbol(v)), num = Text(level.map { "\(Int(($0 * 100).rounded()))" } ?? "–")
        let bold = { (s: CGFloat) in Font.system(size: s * k, weight: .bold, design: .rounded).monospacedDigit() }
        switch style {
        case .halqa:
            let a = Self.arcs[z]!, up = z == .volume
            if v > 0 {
                RingArc(a: up ? a.1 - (a.1 - a.0) * v : a.0, b: up ? a.1 : a.0 + (a.1 - a.0) * v, w: (Self.band - 14) * k, band: Self.band * k)
                    .fill(palette.fill(z)).opacity(on ? 1 : 0.7).placed(CGRect(origin: .zero, size: m.size))
            }
            icon.font(.system(size: 19 * k, weight: .semibold)).foregroundStyle(palette.ink(onFill: v > 0)).legible(palette.light && v > 0 ? 0 : k)
                .position(RingArc.point(up ? a.1 - 1 : a.0 + 1, m.size, Self.band * k))
        case .dok:
            let h = (f.height - 10 * k) * v
            if v > 0 {
                Capsule().fill(palette.fill(z)).opacity(on ? 1 : 0.85).frame(width: f.width - 10 * k, height: max(h, f.width - 10 * k))
                    .placed(CGRect(x: f.minX + 5 * k, y: f.maxY - 5 * k - max(h, f.width - 10 * k), width: f.width - 10 * k, height: max(h, f.width - 10 * k)))
            }
            // Belgi shishadan tashqarida, shuning uchun oq fonda ham ko'rinadigan to'q doira ustida.
            icon.font(.system(size: 18 * k, weight: .semibold)).foregroundStyle(.white).frame(width: 40 * k, height: 40 * k)
                .background(Circle().fill(.black.opacity(0.45))).position(x: f.midX, y: f.maxY + 28 * k)
        case .kristall:
            if on {
                ZStack(alignment: .topLeading) {
                    Color.clear
                    palette.fill(z).opacity(0.85).placed(CGRect(x: f.minX - 4 * k, y: m.size.height * (1 - v), width: f.width + 8 * k, height: m.size.height * v))
                }
                .frame(width: m.size.width, height: m.size.height).clipShape(RoundedRectangle(cornerRadius: 44 * k, style: .continuous))
            }
            Rectangle().fill(LinearGradient(colors: [.clear, .white.opacity(0.35), .clear], startPoint: .top, endPoint: .bottom))
                .placed(CGRect(x: z == .volume ? f.minX - 4 * k : f.maxX + 4 * k, y: 16 * k, width: 1, height: m.size.height - 32 * k))
            num.font(.system(size: 19 * k, weight: .light)).monospacedDigit().foregroundStyle(palette.ink(onFill: on && v > 0.9)).legible(palette.light && on && v > 0.9 ? 0 : k).position(x: f.midX, y: 40 * k)
            icon.font(.system(size: 22 * k, weight: .light)).foregroundStyle(palette.ink(onFill: on && v > 0.12)).legible(palette.light && on && v > 0.12 ? 0 : k).position(x: f.midX, y: f.maxY - 34 * k)
        case .klassik:
            Image(systemName: "chevron.up").font(.system(size: 15 * k, weight: .semibold)).foregroundStyle(.white.opacity(0.6)).legible(k).position(x: f.midX, y: f.minY + 22 * k)
            icon.font(.system(size: 18 * k, weight: .semibold)).foregroundStyle(.white).legible(k).position(x: f.midX, y: f.maxY - 24 * k)
        case .minimal:
            let w = (on ? 12 : 6) * k, top = f.minY + 26 * k, h = f.height - 86 * k
            Capsule().fill(.white.opacity(0.22)).placed(CGRect(x: f.midX - w / 2, y: top, width: w, height: h))
            if v > 0 { Capsule().fill(palette.fill(z)).placed(CGRect(x: f.midX - w / 2, y: top + h - max(w, h * v), width: w, height: max(w, h * v))) }
            icon.font(.system(size: 18 * k, weight: .medium)).foregroundStyle(.white).legible(k).position(x: f.midX, y: f.maxY - 30 * k)
        default:
            let shape = p?.shape ?? AnyShape(Rectangle()), round = style == .sharlar
            Group {
                if level == nil { Color.clear }
                else if style == .markaz { VStack(spacing: 0) { Spacer(minLength: 0); palette.fill(z).opacity(on ? 0.97 : 0.8).frame(height: f.height * v) } }
                else if style == .kontur {
                    VStack(spacing: 0) {
                        Spacer(minLength: 0)
                        if v > 0 { palette.fill(z).opacity(on ? 0.6 : 0.3).frame(height: f.height * v).overlay(alignment: .top) { palette.colors(z)[0].frame(height: 3 * k) } }
                    }
                } else if style == .ekvalayzer {
                    // Chiroqlar belgi va raqam orasida joylashadi.
                    let n = 14, lit = v > 0 ? max(1, Int((v * Double(n)).rounded())) : 0
                    let lamps = { (from: Int) in VStack(spacing: 4 * k) { ForEach(0..<n, id: \.self) { i in RoundedRectangle(cornerRadius: 3 * k).fill(.white.opacity(i >= from ? 1 : 0)) } } }
                    ZStack { lamps(0).opacity(0.12); palette.fill(z).mask { lamps(n - lit) }.opacity(on ? 1 : 0.85) }
                        .padding(.horizontal, 16 * k).padding(.top, 56 * k).padding(.bottom, 62 * k)
                } else {
                    TimelineView(.animation(minimumInterval: 1 / 30, paused: !animated || calm)) { t in
                        let q = animated && !calm ? t.date.timeIntervalSinceReferenceDate.truncatingRemainder(dividingBy: 1000) * (on ? 4 : 1.6) : phase
                        ZStack {
                            Water(level: v, phase: q, amp: 7 * k).fill(palette.fill(z)).opacity(on ? 0.96 : 0.78)
                            if v > 0, v < 1 { Water(level: v, phase: q, amp: 7 * k, closed: false).stroke(.white.opacity(0.6), lineWidth: 1.5 * k) }
                        }
                    }
                }
            }.frame(width: f.width, height: f.height).clipShape(shape).placed(f)
            if round {
                let dark = palette.light && v > 0.55
                VStack(spacing: 2 * k) { icon.font(.system(size: 26 * k, weight: .semibold)); num.font(bold(21)) }
                    .foregroundStyle(palette.ink(onFill: v > 0.55)).legible(dark ? 0 : k).placed(f)
            } else {
                // Ekvalayzer va konturda belgi ostida to'liq rang yo'q: doim oq.
                let covered = style != .ekvalayzer && style != .kontur
                num.font(bold(21)).foregroundStyle(palette.ink(onFill: covered && v > 0.88)).legible(palette.light && covered && v > 0.88 ? 0 : k).position(x: f.midX, y: f.minY + 34 * k)
                icon.font(.system(size: 26 * k, weight: .semibold)).foregroundStyle(palette.ink(onFill: covered && v > 0.13)).legible(palette.light && covered && v > 0.13 ? 0 : k).position(x: f.midX, y: f.maxY - 37 * k)
            }
        }
    }

    private func buttons(_ m: Metrics, _ all: [Piece]) -> some View {
        let k = m.k, f = frame(.buttons, m)
        return ZStack(alignment: .topLeading) {
            if style == .kristall {
                Rectangle().fill(LinearGradient(colors: [.clear, .white.opacity(0.35), .clear], startPoint: .leading, endPoint: .trailing))
                    .placed(CGRect(x: f.minX, y: f.maxY + 4 * k, width: f.width, height: 1))
            }
            if let h = highlight, style != .dok {
                let c = cell(h, m), g = style == .halqa ? CGRect(x: ringPoint(h, m).x - 25 * k, y: ringPoint(h, m).y - 25 * k, width: 50 * k, height: 50 * k)
                    : c.insetBy(dx: 3 * k, dy: 6 * k).offsetBy(dx: (h == 0 ? 2 : h == 4 ? -2 : 0) * k, dy: 0)
                if let p = all.first(where: { $0.index == h }) { p.shape.fill(palette.fill(.buttons)).placed(p.frame) }
                else { RoundedRectangle(cornerRadius: style.isSlab ? 22 * k : style == .klassik || style == .kontur ? 16 * k : g.height / 2, style: .continuous)
                    .fill(style == .klassik ? AnyShapeStyle(.white.opacity(0.32)) : AnyShapeStyle(palette.fill(.buttons))).placed(g)
                    .shadow(color: palette.pick[0].opacity(style == .klassik ? 0 : 0.7), radius: 10 * k) }
            }
            ForEach(Array(settings.buttons.enumerated()), id: \.offset) { i, a in
                let on = highlight == i, c = cell(i, m)
                Group {
                    switch style {
                    case .halqa: icon(a, 21 * k).position(ringPoint(i, m))
                    case .markaz, .sharlar: icon(a, (style == .markaz ? 25 : 21) * k).placed(c)
                    case .minimal: icon(a, 24 * k).placed(c)
                    case .dok: tile(a, i, k).scaleEffect(on ? 1.28 : 1, anchor: .bottom).placed(c)
                    default:
                        let end: CGFloat = [.tomchiB, .tomchiC].contains(style) ? 8 : 0
                        VStack(spacing: 4 * k) {
                            icon(a, 20 * k)
                            Text(title(a)).font(.system(size: 11.5 * k, weight: style == .kristall ? .regular : .semibold)).lineLimit(1).minimumScaleFactor(0.7)
                        }
                        .padding(.leading, (i == 0 ? 4 + end : 5) * k).padding(.trailing, (i == 4 ? 4 + end : 5) * k).placed(c)
                    }
                }
                .foregroundStyle(palette.ink(onFill: on && style != .dok)).legible(palette.light && on && style != .dok ? 0 : k)
            }
        }.animation(.snappy(duration: 0.18), value: highlight)
    }

    private static let tiles: [[Color]] = [[.yellow, .orange], [.cyan, .blue], [.indigo, .purple], [.pink, .red], [Color(white: 0.55), Color(white: 0.2)]]
    @ViewBuilder private func tile(_ a: PadAction, _ i: Int, _ k: CGFloat) -> some View {
        if a.appIcon != nil { icon(a, 58 * k) }
        else {
            let shape = RoundedRectangle(cornerRadius: 15 * k, style: .continuous)
            let c = settings.color == .asl ? Self.tiles[i % 5] : palette.pick
            icon(a, 25 * k).foregroundStyle(settings.color == .asl ? .white : palette.ink(onFill: true))
                .frame(width: 58 * k, height: 58 * k).background(shape.fill(LinearGradient(colors: c, startPoint: .top, endPoint: .bottom))).overlay(shape.strokeBorder(.white.opacity(0.35), lineWidth: k))
        }
    }

    private var ticks: Bool { style == .kristall || style == .ekvalayzer }
    /// Tutqich tinch holatda o'rtada, surilganda barmoq ostida.
    private func seek(_ m: Metrics) -> some View {
        let k = m.k, f = frame(.seek, m), r = m.layout.rect(.seek), q = zone == .seek ? min(1, max(0, finger.map { ($0.x - r.minX) / r.width } ?? 0.5)) : 0.5
        let arrows = Font.system(size: 20 * k, weight: style == .kristall ? .light : .semibold)
        let ends: (CGPoint, CGPoint), knob: CGPoint
        if style == .halqa {
            let a = Self.arcs[.seek]!, b = Self.band * k
            ends = (RingArc.point(a.1 - 1, m.size, b), RingArc.point(a.0 + 1, m.size, b))
            knob = RingArc.point(a.1 - 10 - (a.1 - a.0 - 20) * q, m.size, b)
        } else {
            ends = (CGPoint(x: f.minX + 36 * k, y: f.midY), CGPoint(x: f.maxX - 36 * k, y: f.midY))
            knob = CGPoint(x: min(f.maxX - 28 * k, max(f.minX + 28 * k, f.minX + f.width * q)), y: f.midY)
        }
        return ZStack(alignment: .topLeading) {
            if ticks {
                let n = 31, w = f.width - 130 * k, sel = Int((q * Double(n - 1)).rounded())
                ForEach(0..<n, id: \.self) { i in
                    Capsule().fill(i == sel ? AnyShapeStyle(palette.fill(.seek)) : AnyShapeStyle(.white.opacity(0.45))).frame(width: (i == sel ? 3 : 2) * k, height: (i == sel ? 28 : i % 5 == 0 ? 15 : 8) * k)
                        .position(x: f.midX - w / 2 + w * CGFloat(i) / CGFloat(n - 1), y: f.midY)
                }
            } else if style == .dok || style == .minimal {
                let h = (style == .dok ? 8 : 4) * k
                Capsule().fill(.white.opacity(0.3)).placed(CGRect(x: f.minX + 66 * k, y: f.midY - h / 2, width: f.width - 132 * k, height: h))
            }
            Image(systemName: "backward.fill").font(arrows).position(ends.0)
            Image(systemName: "forward.fill").font(arrows).position(ends.1)
            if !ticks, style != .klassik {
                let d: CGFloat = style == .dok ? 28 : style == .minimal ? 20 : style == .kontur ? 34 : 40, w = style == .markaz ? 62 : d
                Capsule().fill(palette.fill(.seek)).overlay(Capsule().strokeBorder(.white.opacity(0.7), lineWidth: 1.5 * k)).frame(width: w * k, height: d * k).position(knob)
            }
        }.foregroundStyle(.white).legible(k)
    }

    @ViewBuilder private func center(_ k: CGFloat) -> some View {
        Group {
            switch content {
            case .level(let z, let v):
                VStack(spacing: 0) {
                    Text("\(Int((v * 100).rounded()))").font(.system(size: 76 * k, weight: style == .kristall ? .thin : .bold, design: style == .kristall ? .default : .rounded)).monospacedDigit()
                    Text(z.title).font(.system(size: 17 * k, weight: .medium)).opacity(0.85)
                }
            case .buttons(let i?) where settings.buttons.indices.contains(i):
                note(k) { icon(settings.buttons[i], 40 * k) } text: { Text(title(settings.buttons[i])) }
            case .seek(let dir):
                note(k) { Image(systemName: dir > 0 ? "forward.fill" : "backward.fill").font(.system(size: 42 * k, weight: .semibold)).foregroundStyle(palette.fill(.seek)) } text: { Text(dir > 0 ? T("Oldinga", "Вперёд", "Forward") : T("Orqaga", "Назад", "Back")) }
            case .message(let symbol, let text, let ok):
                note(k) { Image(systemName: symbol).font(.system(size: 38 * k, weight: .semibold)).foregroundStyle(ok ? Color.white : .orange) } text: { Text(text) }
            default:
                if stroke.isEmpty, settings.isOn(.shape) {
                    VStack(spacing: 8 * k) {
                        Image(systemName: Zone.shape.symbol).font(.system(size: 34 * k, weight: .light))
                        Text(T("Shakl chizing", "Нарисуйте фигуру", "Draw a shape")).font(.system(size: 14 * k, weight: .medium))
                    }.opacity(0.8)
                }
            }
        }
    }
    private func note(_ k: CGFloat, @ViewBuilder icon: () -> some View, @ViewBuilder text: () -> Text) -> some View {
        VStack(spacing: 12 * k) { icon().frame(height: 54 * k); text().font(.system(size: 19 * k, weight: .semibold)).multilineTextAlignment(.center).lineLimit(2).minimumScaleFactor(0.7) }.padding(.horizontal, 20 * k)
    }

    private func strokePath(_ m: Metrics) -> some View {
        let k = m.k, p = Path { p in p.addLines(stroke.map { CGPoint(x: $0.x * m.size.width, y: (1 - $0.y) * m.size.height) }) }
        return p.stroke(.white, style: StrokeStyle(lineWidth: 6 * k, lineCap: .round, lineJoin: .round))
            .shadow(color: palette.pick.last!, radius: 9 * k).shadow(color: palette.pick[0], radius: 3 * k)
    }

    private func glow(_ p: Pt, _ m: Metrics) -> some View {
        let k = m.k, c = accent(zone ?? .shape)
        return Circle().fill(RadialGradient(colors: [.white.opacity(0.95), c.opacity(0.7), c.opacity(0)], center: .center, startRadius: 1, endRadius: 30 * k))
            .frame(width: 60 * k, height: 60 * k).position(x: p.x * m.size.width, y: (1 - p.y) * m.size.height).allowsHitTesting(false)
            // Tanlangan tugma o'zi yorishadi, belgisi to'silib qolmasin.
            .opacity(zone == .buttons ? 0.35 : 1)
    }
}

private extension View {
    func placed(_ f: CGRect) -> some View { frame(width: max(0, f.width), height: max(0, f.height)).offset(x: f.minX, y: f.minY) }
    /// Oq yozuv har qanday fonda o'qilishi uchun soya; qora yozuvga soya kerak emas (k = 0).
    func legible(_ k: CGFloat) -> some View { shadow(color: .black.opacity(k > 0 ? 0.5 : 0), radius: 2.5 * k, y: 0.5) }
}

struct HUDView: View {
    @ObservedObject var model: HUDModel

    var body: some View {
        VStack(spacing: 18) {
            Spacer(minLength: 0)
            if model.settings.showMap {
                PadMapView(settings: model.settings, zone: model.zone, finger: model.finger, stroke: model.stroke, highlight: model.highlight,
                           content: model.content, levels: model.levels, animated: model.mapVisible)
                    .frame(width: 520)
                    // Natija chiqqan bo'lsa, tugma qo'yib yuborilgach ham bir lahza ko'rinib turadi.
                    .opacity(model.mapVisible || model.content != .none ? 1 : 0)
                    .scaleEffect(model.mapVisible || model.content != .none ? 1 : 0.95, anchor: .bottom)
            } else {
                pill.frame(height: 74, alignment: .bottom)
            }
        }
        .padding(.bottom, 40)
        .frame(width: HUDPanel.size.width, height: HUDPanel.size.height)
        .animation(.smooth(duration: 0.2), value: model.mapVisible)
        .environment(\.colorScheme, .dark)
    }

    @ViewBuilder private var pill: some View {
        switch model.content {
        case .none: Color.clear
        case .level(let z, let v):
            HStack(spacing: 14) {
                Image(systemName: z.levelSymbol(v)).font(.system(size: 17, weight: .semibold)).frame(width: 26)
                GeometryReader { g in
                    ZStack(alignment: .leading) {
                        Capsule().fill(.white.opacity(0.22))
                        Capsule().fill(z.color).frame(width: max(8, g.size.width * v)).shadow(color: z.color.opacity(0.7), radius: 5)
                    }
                }.frame(width: 210, height: 8)
                Text("\(Int((v * 100).rounded()))").font(.system(size: 15, weight: .semibold)).monospacedDigit().frame(width: 34, alignment: .trailing)
            }
            .modifier(GlassPill())
        case .buttons(let sel):
            HStack(spacing: 6) {
                ForEach(Array(model.settings.buttons.enumerated()), id: \.offset) { i, a in
                    VStack(spacing: 5) {
                        ActionIcon(action: a, size: 17)
                        Text(a.title).font(.system(size: 11, weight: .semibold)).lineLimit(1).minimumScaleFactor(0.75)
                    }
                    .padding(.horizontal, 4)
                    .frame(width: 92, height: 54)
                    .background(RoundedRectangle(cornerRadius: 14, style: .continuous).fill(sel == i ? AnyShapeStyle(Color.accentColor) : AnyShapeStyle(.clear)))
                }
            }
            .padding(8)
            .modifier(GlassPill(padded: false, radius: 22))
        case .seek(let dir):
            HStack(spacing: 12) {
                Image(systemName: dir > 0 ? "forward.fill" : "backward.fill").foregroundStyle(Zone.seek.color)
                Text(dir > 0 ? T("Oldinga", "Вперёд", "Forward") : T("Orqaga", "Назад", "Back")).font(.system(size: 15, weight: .semibold))
            }.font(.system(size: 17, weight: .semibold)).modifier(GlassPill())
        case .message(let symbol, let text, let ok):
            HStack(spacing: 10) {
                Image(systemName: symbol).font(.system(size: 17, weight: .semibold)).foregroundStyle(ok ? Color.white : .orange)
                Text(text).font(.system(size: 15, weight: .semibold)).lineLimit(1)
            }.modifier(GlassPill())
        }
    }

}

/// Suzib turuvchi Liquid Glass yorliq. Yengil to'q tus matnni oq fonda ham o'qiladigan qiladi.
struct GlassPill: ViewModifier {
    var padded = true
    var radius: CGFloat = 26
    func body(content: Content) -> some View {
        let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
        content
            .foregroundStyle(.white)
            .padding(.horizontal, padded ? 20 : 0).padding(.vertical, padded ? 15 : 0)
            .shadow(color: .black.opacity(0.4), radius: 2, y: 0.5)
            .background(shape.fill(.black.opacity(0.3)))
            .glassEffect(.regular, in: shape)
            .fixedSize()
    }
}

final class HUDPanel: NSPanel {
    static let size = CGSize(width: 640, height: 460)
    init(model: HUDModel) {
        super.init(contentRect: CGRect(origin: .zero, size: Self.size), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false; backgroundColor = .clear; hasShadow = false
        level = .screenSaver
        ignoresMouseEvents = true
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
        animationBehavior = .none
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        let host = NSHostingView(rootView: HUDView(model: model))
        host.sizingOptions = []
        contentView = host
    }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func place() {
        let p = NSEvent.mouseLocation
        guard let s = NSScreen.screens.first(where: { NSMouseInRect(p, $0.frame, false) }) ?? NSScreen.main ?? NSScreen.screens.first else { return }
        setFrameOrigin(CGPoint(x: s.frame.midX - Self.size.width / 2, y: s.visibleFrame.minY + 8))
    }
}
