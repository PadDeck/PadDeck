import AppKit
import PadCore
import SwiftUI

extension Zone {
    var color: Color {
        switch self {
        case .volume: Color(red: 0.10, green: 0.88, blue: 0.80)
        case .brightness: Color(red: 1.00, green: 0.80, blue: 0.16)
        case .seek: Color(red: 0.22, green: 0.90, blue: 0.42)
        case .buttons: Color(red: 1.00, green: 0.50, blue: 0.16)
        case .shape: Color(red: 0.42, green: 0.62, blue: 1.00)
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
    @Published var settings = Settings()
}

struct ActionIcon: View {
    let action: PadAction
    var size: CGFloat = 16
    var body: some View {
        if let icon = action.appIcon {
            Image(nsImage: icon).resizable().frame(width: size * 1.35, height: size * 1.35)
        } else {
            Image(systemName: action.kind.symbol).font(.system(size: size, weight: .semibold)).frame(height: size * 1.35)
        }
    }
}

/// Trackpadning nusxasi: har bir zona alohida rangli shisha, barmoq va chizilayotgan shakl ustida.
/// Shisha shishani "ko'rmaydi", shuning uchun ostida umumiy shisha qatlam yo'q va hammasi bitta konteynerda.
struct PadMapView: View {
    let settings: Settings
    var zone: Zone?
    var finger: Pt?
    var stroke: [Pt] = []
    var highlight: Int?
    var onTap: ((Zone) -> Void)?

    var body: some View {
        GeometryReader { geo in
            let size = geo.size, layout = settings.layout
            ZStack(alignment: .topLeading) {
                GlassEffectContainer(spacing: 0) {
                    ZStack(alignment: .topLeading) {
                        ForEach([Zone.shape, .seek, .brightness, .volume, .buttons], id: \.self) { z in
                            if settings.isOn(z) { zoneView(z, frame(layout.rect(z), size)) }
                        }
                    }
                    .frame(width: size.width, height: size.height, alignment: .topLeading)
                }
                if stroke.count > 1 { strokePath(size) }
                if let finger {
                    let c = (zone ?? .shape).color
                    Circle().fill(RadialGradient(colors: [.white.opacity(0.95), c.opacity(0.75), c.opacity(0)], center: .center, startRadius: 1, endRadius: 26))
                        .frame(width: 52, height: 52)
                        .position(x: finger.x * size.width, y: (1 - finger.y) * size.height)
                        .allowsHitTesting(false)
                }
            }
        }
        .aspectRatio(1.625, contentMode: .fit)
        .environment(\.colorScheme, .dark)
    }

    private func frame(_ r: CGRect, _ s: CGSize) -> CGRect {
        CGRect(x: r.minX * s.width, y: (1 - r.maxY) * s.height, width: r.width * s.width, height: r.height * s.height).insetBy(dx: 4, dy: 4)
    }

    /// Panel hech qachon faol oyna bo'lmaydi, macOS esa bunday oynada shisha tusini (tint) o'chiradi.
    /// Shuning uchun rang shisha ustidagi shaffof qatlam bilan beriladi.
    private func colorWash(_ z: Zone, on: Bool) -> LinearGradient {
        let c = z == .shape ? Color.black : z.color
        let (top, bottom) = z == .shape ? (0.10, 0.18) : on ? (0.85, 0.55) : (0.42, 0.20)
        return LinearGradient(colors: [c.opacity(top), c.opacity(bottom)], startPoint: .top, endPoint: .bottom)
    }

    private func zoneView(_ z: Zone, _ f: CGRect) -> some View {
        let on = zone == z
        let shape = RoundedRectangle(cornerRadius: min(20, min(f.width, f.height) / 2), style: .continuous)
        return ZStack {
            if z == .shape {
                if stroke.isEmpty {
                    VStack(spacing: 6) {
                        Image(systemName: z.symbol).font(.system(size: 20, weight: .medium))
                        Text(T("Shakl chizing", "Нарисуйте фигуру", "Draw a shape")).font(.system(size: 11.5, weight: .medium))
                    }.opacity(on ? 1 : 0.8)
                }
            } else { label(z) }
        }
        .foregroundStyle(.white)
        .shadow(color: .black.opacity(0.55), radius: 2, y: 0.5)
        .frame(width: f.width, height: f.height)
        .background(shape.fill(colorWash(z, on: on)))
        .glassEffect(.regular, in: shape)
        .overlay(shape.strokeBorder(z == .shape ? .white.opacity(0.14) : z.color.opacity(on ? 1 : 0.55), lineWidth: on ? 1.6 : 1))
        .shadow(color: z == .shape ? .clear : z.color.opacity(on ? 0.7 : 0), radius: 12)
        .contentShape(shape)
        .onTapGesture { onTap?(z) }
        .accessibilityLabel(z.title)
        .offset(x: f.minX, y: f.minY)
        .animation(.easeOut(duration: 0.18), value: on)
    }

    @ViewBuilder private func label(_ z: Zone) -> some View {
        switch z {
        case .buttons:
            HStack(spacing: 0) {
                ForEach(Array(settings.buttons.enumerated()), id: \.offset) { i, a in
                    VStack(spacing: 3) {
                        ActionIcon(action: a, size: 13)
                        Text(a.title).font(.system(size: 9.5, weight: .semibold)).lineLimit(1).minimumScaleFactor(0.8)
                    }
                    .padding(.horizontal, 3)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(.white.opacity(highlight == i ? 0.28 : 0)).padding(3))
                }
            }
        case .volume, .brightness:
            VStack { Image(systemName: "chevron.up").opacity(0.55); Spacer(); Image(systemName: z.symbol) }
                .font(.system(size: 13, weight: .semibold)).padding(.vertical, 12)
        case .seek:
            HStack { Image(systemName: "backward.fill"); Spacer(); Image(systemName: "forward.fill") }
                .font(.system(size: 13, weight: .semibold)).padding(.horizontal, 16)
        case .shape: EmptyView()
        }
    }

    private func strokePath(_ s: CGSize) -> some View {
        let p = Path { p in p.addLines(stroke.map { CGPoint(x: $0.x * s.width, y: (1 - $0.y) * s.height) }) }
        let style = StrokeStyle(lineWidth: 5, lineCap: .round, lineJoin: .round)
        return p.stroke(.white, style: style).shadow(color: Zone.shape.color, radius: 8).shadow(color: Zone.shape.color, radius: 3)
    }
}

struct HUDView: View {
    @ObservedObject var model: HUDModel

    var body: some View {
        VStack(spacing: 18) {
            Spacer(minLength: 0)
            pill.frame(height: 74, alignment: .bottom)
            if model.settings.showMap {
                PadMapView(settings: model.settings, zone: model.zone, finger: model.finger, stroke: model.stroke, highlight: model.highlight)
                    .frame(width: 430)
                    .opacity(model.mapVisible ? 1 : 0)
                    .scaleEffect(model.mapVisible ? 1 : 0.95, anchor: .bottom)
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
                Image(systemName: levelSymbol(z, v)).font(.system(size: 17, weight: .semibold)).frame(width: 26)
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

    private func levelSymbol(_ z: Zone, _ v: Double) -> String {
        guard z == .volume else { return v < 0.5 ? "sun.min.fill" : "sun.max.fill" }
        return v <= 0.001 ? "speaker.slash.fill" : v < 0.34 ? "speaker.wave.1.fill" : v < 0.67 ? "speaker.wave.2.fill" : "speaker.wave.3.fill"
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
