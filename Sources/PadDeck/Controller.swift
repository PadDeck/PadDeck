import AppKit
import PadCore
import ServiceManagement

final class Controller: ObservableObject {
    static let shared = Controller()

    @Published var settings = Settings.load() { didSet { if settings != oldValue { if persists { settings.save() }; apply() } } }
    @Published private(set) var trusted = AXIsProcessTrusted()
    @Published private(set) var running = false
    @Published private(set) var touchpads = 0
    @Published private(set) var loginStatus = SMAppService.mainApp.status
    @Published var loginError: String?
    var onLanguage: (() -> Void)?
    let donate = DonateChoice()

    /// Sinov foydalanuvchi sozlamalariga tegmasligi uchun.
    var persists = true
    let hud = HUDModel()
    private(set) lazy var panel = HUDPanel(model: hud)
    let tap = InputTap()
    private let writer = LevelWriter()
    private var level = 0.0
    private var levelOK = false
    private var hideWork: DispatchWorkItem?
    private var watchdog: Timer?
    private var poll: Timer?
    private(set) var isOpen = false
    /// Sinov rejimida amallar bajarilmaydi, faqat qayd etiladi.
    var dryRun: ((PadAction) -> Void)?
    var seekSink: ((Int) -> Void)?

    func start() {
        Touchpad.shared.onEvents = { [weak self] ev in ev.forEach { self?.handle($0) } }
        tap.onActivate = { [weak self] in self?.open() }
        tap.onDeactivate = { [weak self] in self?.close() }
        Touchpad.shared.start()
        apply()
        let nc = NSWorkspace.shared.notificationCenter
        for n in [NSWorkspace.willSleepNotification, NSWorkspace.sessionDidResignActiveNotification, NSWorkspace.screensDidSleepNotification] {
            nc.addObserver(forName: n, object: nil, queue: .main) { [weak self] _ in self?.tap.reset() }
        }
        for n in [NSWorkspace.didWakeNotification, NSWorkspace.sessionDidBecomeActiveNotification] {
            nc.addObserver(forName: n, object: nil, queue: .main) { _ in Touchpad.shared.scheduleRestart(after: 1.5) }
        }
        refresh()
        let t = Timer(timeInterval: 1.5, repeats: true) { [weak self] _ in self?.refresh() }
        t.tolerance = 0.5
        RunLoop.main.add(t, forMode: .common)
        poll = t
    }

    /// Ruxsat berilsa darhol ishga tushadi; olib qo'yilsa ushlagich darhol o'chadi (aks holda sichqoncha qotishi mumkin).
    func refresh() {
        let t = AXIsProcessTrusted()
        if t != trusted { trusted = t }
        if t, settings.enabled, !Updater.shared.blocked { if !tap.isRunning { tap.stop(); _ = tap.start() } } else { tap.stop() }
        if tap.isRunning != running { running = tap.isRunning }
        if touchpads != Touchpad.shared.deviceCount { touchpads = Touchpad.shared.deviceCount }
        let l = SMAppService.mainApp.status
        if l != loginStatus { loginStatus = l }
    }

    private func apply() {
        if Lang.current != settings.lang { Lang.current = settings.lang; onLanguage?() }
        hud.settings = settings
        Touchpad.shared.configure(settings)
        tap.setTrigger(settings.trigger)
        refresh()
    }

    func requestAccess() {
        _ = AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
    }
    func openAccessSettings() {
        NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!)
    }
    func setLogin(_ on: Bool) {
        loginError = nil
        do { if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() } }
        catch { loginError = error.localizedDescription }
        loginStatus = SMAppService.mainApp.status
    }

    static let loginKey = "loginDefaultApplied"
    /// Faqat o'rnatilgan nusxada va faqat bir marta: keyin foydalanuvchining tanlovi hurmat qilinadi.
    static func shouldEnableLogin(applied: Bool, path: String) -> Bool {
        !applied && (path.hasPrefix("/Applications/") || path.hasPrefix(NSHomeDirectory() + "/Applications/"))
    }
    func enableLoginByDefault() {
        let d = UserDefaults.standard
        guard Self.shouldEnableLogin(applied: d.bool(forKey: Self.loginKey), path: Bundle.main.bundlePath) else { return }
        if loginStatus != .enabled { setLogin(true) }
        // Xato bo'lsa, keyingi ochilishda yana urinib ko'riladi.
        if loginError == nil { d.set(true, forKey: Self.loginKey) }
    }

    // MARK: Panel

    func open() {
        guard !isOpen else { return }
        isOpen = true
        hideWork?.cancel()
        Cursor.freeze(true)
        hud.content = .none; hud.zone = nil; hud.finger = nil; hud.stroke = []; hud.highlight = nil
        readLevels()
        panel.place()
        panel.orderFrontRegardless()
        hud.mapVisible = true
        Touchpad.shared.activate()
        let w = Timer(timeInterval: 0.25, repeats: true) { [weak self] _ in self?.tap.verifyStillHeld() }
        RunLoop.main.add(w, forMode: .common)
        watchdog = w
    }

    func close() {
        guard isOpen else { return }
        isOpen = false
        watchdog?.invalidate(); watchdog = nil
        Touchpad.shared.deactivate()
        Cursor.freeze(false)
        hud.finger = nil; hud.stroke = []
        let wait = Self.linger(hud.content, age: Date().timeIntervalSince(hud.contentAt))
        if wait > 0 { later(wait) { $0.fadeOut() } } else { fadeOut() }
    }

    static let fade = 0.13
    /// Panel tugma qo'yib yuborilishi bilan yopiladi. Faqat hozirgina chiqqan natija o'qib olinguncha turadi.
    static func linger(_ c: HUDContent, age: Double) -> Double {
        guard case .message(_, _, let ok) = c else { return 0 }
        return max(0, (ok ? 0.45 : 1.2) - max(0, age))
    }
    private func fadeOut() {
        hud.mapVisible = false
        later(Self.fade + 0.03) { $0.hud.content = .none; $0.panel.orderOut(nil) }
    }
    private func later(_ t: Double, _ f: @escaping (Controller) -> Void) {
        let w = DispatchWorkItem { [weak self] in if let self, !self.isOpen { f(self) } }
        hideWork = w
        DispatchQueue.main.asyncAfter(deadline: .now() + t, execute: w)
    }

    // MARK: Hodisalar

    func handle(_ e: PadEvent) {
        // Tugma qo'yib yuborilgach kechikib kelgan hodisalar hech narsa ishga tushirmasin.
        guard isOpen else { return }
        switch e {
        case .began(let z):
            hud.zone = z; hud.stroke = []; hud.highlight = nil; hud.content = .none
            if z == .volume || z == .brightness {
                writer.flush()
                if z == .volume { Volume.remember() }
                let v = z == .volume ? (Volume.muted == true ? 0 : Volume.get()) : Brightness.get()
                levelOK = v != nil && (z == .brightness || Volume.get() != nil)
                level = v ?? 0
                hud.content = levelOK ? .level(z, level)
                    : .message(symbol: "exclamationmark.triangle.fill", text: z == .volume ? T("Bu qurilmada ovoz boshqarilmaydi", "Громкость этого устройства не регулируется", "This device has no volume control") : T("Ichki ekran topilmadi", "Встроенный экран не найден", "Built-in display not found"), ok: false)
            }
        case .finger(let p): hud.finger = p
        case .levelDelta(let z, let d): setLevel(z, level + d)
        case .levelSet(let z, let v): setLevel(z, v)
        case .seek(let dir):
            hud.content = .seek(dir)
            if let seekSink { seekSink(dir) }
            else if settings.seekMode == .arrows { Keys.arrow(dir) } else { Keys.media(dir > 0 ? .next : .previous) }
        case .highlight(let i): hud.highlight = i; hud.content = .buttons(i)
        case .trigger(let i): if settings.buttons.indices.contains(i) { perform(settings.buttons[i], prefix: nil) }
        case .stroke(let p): hud.stroke = p
        case .shape(let s):
            guard let s else { hud.content = .message(symbol: "questionmark.circle.fill", text: T("Shakl tanilmadi", "Фигура не распознана", "Shape not recognised"), ok: false); return }
            perform(settings.shapes[s.rawValue] ?? PadAction(.none), prefix: s)
        case .ended:
            hud.zone = nil; hud.finger = nil; hud.stroke = []; hud.highlight = nil
            if case .buttons = hud.content { hud.content = .none }
        }
    }

    /// Slayderlardagi suv sathi har ochilganda tizimdan olinadi.
    private func readLevels() {
        Volume.remember()
        hud.levels[.volume] = Volume.get().map { Volume.muted == true ? 0 : $0 }
        hud.levels[.brightness] = Brightness.get()
    }

    private func setLevel(_ z: Zone, _ v: Double) {
        guard levelOK else { return }
        let new = min(1, max(z == .brightness ? 0.01 : 0, v))
        guard new != level else { return }
        level = new
        writer.write(z, new)
        hud.levels[z] = new
        hud.content = .level(z, new)
    }

    private func perform(_ a: PadAction, prefix: PadShape?) {
        let error: String?
        if let dryRun { dryRun(a); error = nil } else { error = Actions.run(a) }
        if let error { hud.content = .message(symbol: "exclamationmark.triangle.fill", text: (prefix.map { $0.title + ": " } ?? "") + error, ok: false); return }
        if a.kind == .mute { readLevels() }
        var text = a.title, symbol = a.kind.symbol
        if a.kind == .mute, let m = Volume.silent { text = m ? T("Ovoz o‘chdi", "Звук выключен", "Muted") : T("Ovoz yondi", "Звук включён", "Unmuted"); symbol = m ? "speaker.slash.fill" : "speaker.wave.2.fill" }
        if let prefix { text = "\(prefix.title) → \(text)"; symbol = prefix.symbol }
        hud.content = .message(symbol: symbol, text: text, ok: true)
    }

    func shutdown() { tap.stop(); Cursor.freeze(false); writer.flush() }
}
