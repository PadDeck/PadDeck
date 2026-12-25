import AppKit
import PadCore

enum TriggerKey: String, Codable, CaseIterable, Identifiable {
    case rightCommand, rightOption, leftCommand, leftOption, leftControl
    var id: String { rawValue }
    var title: String {
        switch self {
        case .rightCommand: T("O‘ng ⌘ Command", "Правый ⌘ Command", "Right ⌘ Command")
        case .rightOption: T("O‘ng ⌥ Option", "Правый ⌥ Option", "Right ⌥ Option")
        case .leftCommand: T("Chap ⌘ Command", "Левый ⌘ Command", "Left ⌘ Command")
        case .leftOption: T("Chap ⌥ Option", "Левый ⌥ Option", "Left ⌥ Option")
        case .leftControl: T("Chap ⌃ Control", "Левый ⌃ Control", "Left ⌃ Control")
        }
    }
    /// Chap tugmalar kundalik birikmalarda band, sozlamada ogohlantiriladi.
    var isLeft: Bool { [.leftCommand, .leftOption, .leftControl].contains(self) }
    var symbol: String {
        switch self { case .rightCommand, .leftCommand: "command"; case .rightOption, .leftOption: "option"; case .leftControl: "control" }
    }
    var glyph: String {
        switch self { case .rightCommand, .leftCommand: "⌘"; case .rightOption, .leftOption: "⌥"; case .leftControl: "⌃" }
    }
    var keyCode: Int64 {
        switch self { case .rightCommand: 54; case .rightOption: 61; case .leftCommand: 55; case .leftOption: 58; case .leftControl: 59 }
    }
    /// Chap/o'ng tugmani ajratadigan qurilma biti.
    var deviceBit: UInt64 {
        switch self { case .rightCommand: 0x10; case .rightOption: 0x40; case .leftCommand: 0x8; case .leftOption: 0x20; case .leftControl: 0x1 }
    }
    var mask: CGEventFlags {
        switch self { case .rightCommand, .leftCommand: .maskCommand; case .rightOption, .leftOption: .maskAlternate; case .leftControl: .maskControl }
    }
}

enum ActionKind: String, Codable, CaseIterable, Identifiable {
    case none, openApp, openURL, screenshot, screenshotArea, showDesktop, missionControl, appExpose
    case playPause, nextTrack, prevTrack, mute, spotlight, lockScreen, displaySleep
    var id: String { rawValue }
    var title: String {
        switch self {
        case .none: T("Hech narsa", "Ничего", "Nothing")
        case .openApp: T("Ilova ochish", "Открыть приложение", "Open app")
        case .openURL: T("Sayt ochish", "Открыть сайт", "Open website")
        case .screenshot: T("Skrinshot", "Скриншот", "Screenshot")
        case .screenshotArea: T("Skrinshot (qism)", "Снимок области", "Area screenshot")
        case .showDesktop: T("Ish stoli", "Рабочий стол", "Show Desktop")
        case .missionControl: "Mission Control"
        case .appExpose: "App Exposé"
        case .playPause: T("Play/Pauza", "Плей/Пауза", "Play/Pause")
        case .nextTrack: T("Keyingi trek", "Следующий трек", "Next track")
        case .prevTrack: T("Oldingi trek", "Предыдущий трек", "Previous track")
        case .mute: T("Ovozsiz", "Без звука", "Mute")
        case .spotlight: "Spotlight"
        case .lockScreen: T("Ekranni qulflash", "Заблокировать экран", "Lock screen")
        case .displaySleep: T("Ekranni o‘chirish", "Выключить экран", "Turn display off")
        }
    }
    var symbol: String {
        switch self {
        case .none: "circle.dashed"
        case .openApp: "app.dashed"
        case .openURL: "globe"
        case .screenshot: "camera.viewfinder"
        case .screenshotArea: "rectangle.dashed"
        case .showDesktop: "menubar.dock.rectangle"
        case .missionControl: "rectangle.3.group"
        case .appExpose: "macwindow.on.rectangle"
        case .playPause: "playpause.fill"
        case .nextTrack: "forward.end.fill"
        case .prevTrack: "backward.end.fill"
        case .mute: "speaker.slash.fill"
        case .spotlight: "magnifyingglass"
        case .lockScreen: "lock.fill"
        case .displaySleep: "moon.fill"
        }
    }
}

struct PadAction: Codable, Equatable {
    var kind: ActionKind
    /// Ilova yo'li yoki sayt manzili.
    var value: String?

    init(_ kind: ActionKind, _ value: String? = nil) { self.kind = kind; self.value = value }

    var url: URL? {
        guard kind == .openURL, let v = value?.trimmingCharacters(in: .whitespaces), !v.isEmpty else { return nil }
        guard let u = URL(string: v.contains("://") ? v : "https://" + v),
              ["http", "https"].contains(u.scheme?.lowercased() ?? ""), u.host()?.isEmpty == false else { return nil }
        return u
    }
    var title: String {
        switch kind {
        case .openApp:
            guard let value else { return T("Ilova tanlang", "Выберите приложение", "Choose an app") }
            return (FileManager.default.displayName(atPath: value) as NSString).replacingOccurrences(of: ".app", with: "")
        case .openURL: return url?.host()?.replacingOccurrences(of: "www.", with: "") ?? T("Sayt", "Сайт", "Website")
        default: return kind.title
        }
    }
    var appIcon: NSImage? {
        guard kind == .openApp, let value, FileManager.default.fileExists(atPath: value) else { return nil }
        return NSWorkspace.shared.icon(forFile: value)
    }
}

enum SeekMode: String, Codable, CaseIterable, Identifiable {
    case arrows, tracks
    var id: String { rawValue }
    var title: String { self == .arrows ? T("Video ichida (← → tugmalari)", "Внутри видео (клавиши ← →)", "Within a video (← → keys)") : T("Treklar orasida", "Между треками", "Between tracks") }
}

struct Settings: Codable, Equatable {
    var enabled = true
    var lang = Lang.preferred()
    var trigger = TriggerKey.rightCommand
    var showMap = true
    var showInDock = true
    var autoUpdate = true
    var style = PadStyle.tomchiB
    var color = PadColor.asl
    var zones: Set<String> = Set(Zone.allCases.map(\.rawValue))
    var sensitivity = 1.0
    var absoluteLevels = false
    var seekMode = SeekMode.arrows
    var buttons: [PadAction] = [
        PadAction(.openApp, "/System/Applications/Notes.app"), PadAction(.screenshot),
        PadAction(.showDesktop), PadAction(.playPause), PadAction(.mute),
    ]
    var shapes: [String: PadAction] = [
        PadShape.circle.rawValue: PadAction(.missionControl),
        PadShape.square.rawValue: PadAction(.screenshotArea),
        PadShape.triangle.rawValue: PadAction(.playPause),
        PadShape.check.rawValue: PadAction(.showDesktop),
        PadShape.caret.rawValue: PadAction(.appExpose),
        PadShape.zed.rawValue: PadAction(.displaySleep),
        PadShape.right.rawValue: PadAction(.nextTrack),
        PadShape.left.rawValue: PadAction(.prevTrack),
    ]

    init() {}
    /// Yangi versiyada maydon qo'shilsa ham eski sozlamalar yo'qolmaydi.
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self), d = Settings()
        func get<T: Decodable>(_ k: CodingKeys, _ def: T) -> T { ((try? c.decodeIfPresent(T.self, forKey: k)) ?? nil) ?? def }
        // Til tanlovi bo'lmagan eski versiyalar faqat o'zbekcha edi.
        lang = get(.lang, .uz)
        enabled = get(.enabled, d.enabled); trigger = get(.trigger, d.trigger)
        style = get(.style, d.style); color = get(.color, d.color)
        showMap = get(.showMap, d.showMap); showInDock = get(.showInDock, d.showInDock); zones = get(.zones, d.zones)
        autoUpdate = get(.autoUpdate, d.autoUpdate)
        sensitivity = min(2, max(0.5, get(.sensitivity, d.sensitivity)))
        absoluteLevels = get(.absoluteLevels, d.absoluteLevels); seekMode = get(.seekMode, d.seekMode)
        let b = get(.buttons, d.buttons); buttons = b.count == 5 ? b : d.buttons
        shapes = get(.shapes, d.shapes)
    }

    func isOn(_ z: Zone) -> Bool { zones.contains(z.rawValue) }
    var layout: PadLayout {
        var l = style.layout; l.enabled = Set(Zone.allCases.filter(isOn)); return l
    }

    static let key = "settings.v1"
    static func load() -> Settings {
        guard let d = UserDefaults.standard.data(forKey: key), let s = try? JSONDecoder().decode(Settings.self, from: d) else { return Settings() }
        return s
    }
    func save() { if let d = try? JSONEncoder().encode(self) { UserDefaults.standard.set(d, forKey: Self.key) } }
}
