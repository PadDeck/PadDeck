import AppKit

/// Tugmani kuzatadi va panel faol paytda kursor, bosish va aylantirishni to'xtatadi.
/// Asosiy oqim band bo'lsa ham tizim sekinlashmasligi uchun alohida oqimda ishlaydi.
final class InputTap {
    /// O'zimiz yuborgan hodisalar belgisi.
    static let marker: Int64 = 0x50414444

    private let lock = NSLock()
    private var trigger = TriggerKey.rightCommand
    private var held = false
    private var active = false
    private var generation = 0
    private var swallowedButtons: Set<Int64> = []
    private var pinned = CGPoint.zero

    private var tap: CFMachPort?
    private var loop: CFRunLoop?

    /// Asosiy oqimda chaqiriladi.
    var onActivate: (() -> Void)?
    var onDeactivate: (() -> Void)?

    static let delay = 0.14
    var isRunning: Bool { tap.map { CGEvent.tapIsEnabled(tap: $0) } ?? false }
    var isActive: Bool { lock.lock(); defer { lock.unlock() }; return active }

    func setTrigger(_ t: TriggerKey) {
        lock.lock(); let changed = t != trigger; trigger = t; lock.unlock()
        if changed { reset() }
    }

    func start() -> Bool {
        guard tap == nil else { return true }
        let types: [CGEventType] = [.flagsChanged, .keyDown, .mouseMoved, .leftMouseDown, .leftMouseUp, .leftMouseDragged,
                                    .rightMouseDown, .rightMouseUp, .rightMouseDragged,
                                    .otherMouseDown, .otherMouseUp, .otherMouseDragged, .scrollWheel]
        let mask = types.reduce(CGEventMask(0)) { $0 | (1 << CGEventMask($1.rawValue)) }
        let me = Unmanaged.passUnretained(self).toOpaque()
        guard let t = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
                                        eventsOfInterest: mask, callback: { _, type, event, ref in
            let s = Unmanaged<InputTap>.fromOpaque(ref!).takeUnretainedValue()
            return s.handle(type, event) ? Unmanaged.passUnretained(event) : nil
        }, userInfo: me) else { return false }
        tap = t
        let src = CFMachPortCreateRunLoopSource(nil, t, 0)
        let ready = DispatchSemaphore(value: 0)
        let th = Thread { [weak self] in
            self?.loop = CFRunLoopGetCurrent()
            CFRunLoopAddSource(CFRunLoopGetCurrent(), src, .commonModes)
            ready.signal()
            CFRunLoopRun()
        }
        th.qualityOfService = .userInteractive
        th.name = "PadDeck.InputTap"
        th.start()
        ready.wait()
        return true
    }

    func stop() {
        reset()
        if let tap { CGEvent.tapEnable(tap: tap, enable: false); CFMachPortInvalidate(tap) }
        if let loop { CFRunLoopStop(loop) }
        tap = nil; loop = nil
    }

    /// Istalgan holatdan xavfsiz qaytish.
    func reset() {
        lock.lock(); release(); swallowedButtons = []; lock.unlock()
    }

    /// Ruxsat etilsa true (hodisa o'tadi), false — yutiladi.
    func handle(_ type: CGEventType, _ e: CGEvent) -> Bool {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            if let tap { CGEvent.tapEnable(tap: tap, enable: true) }
            return true
        }
        if e.getIntegerValueField(.eventSourceUserData) == Self.marker { return true }
        lock.lock(); defer { lock.unlock() }

        switch type {
        case .flagsChanged:
            let down = e.flags.rawValue & trigger.deviceBit != 0
            if e.getIntegerValueField(.keyboardEventKeycode) == trigger.keyCode {
                let others = e.flags.intersection([.maskCommand, .maskAlternate, .maskControl, .maskShift]).subtracting(trigger.mask)
                if down, !held, others.isEmpty { press() } else if !down { release() }
            } else if held { release() } // Boshqa modifikator qo'shildi — bu oddiy tugmalar birikmasi
            return true
        case .keyDown:
            if held { release() } // ⌘C kabi oddiy birikma
            return true
        case .leftMouseDown, .rightMouseDown, .otherMouseDown:
            guard active else { return true }
            swallowedButtons.insert(e.getIntegerValueField(.mouseEventButtonNumber))
            return false
        case .leftMouseUp, .rightMouseUp, .otherMouseUp:
            // Bosilgani ko'rsatilgan tugmaning qo'yib yuborilgani ham doim yetib boradi.
            return swallowedButtons.remove(e.getIntegerValueField(.mouseEventButtonNumber)) == nil
        case .mouseMoved, .leftMouseDragged, .rightMouseDragged, .otherMouseDragged:
            if active {
                let l = e.location
                if abs(l.x - pinned.x) > 0.5 || abs(l.y - pinned.y) > 0.5 { CGWarpMouseCursorPosition(pinned) }
                return false
            }
            return type == .mouseMoved || !swallowedButtons.contains(e.getIntegerValueField(.mouseEventButtonNumber))
        case .scrollWheel:
            guard active else { return true }
            // Oldin boshlangan aylantirishning yakuni ilovaga yetsin.
            let phase = e.getIntegerValueField(.scrollWheelEventScrollPhase), momentum = e.getIntegerValueField(.scrollWheelEventMomentumPhase)
            return phase == 4 || phase == 8 || momentum == 3
        default: return true
        }
    }

    // Quyidagilar qulf ichida chaqiriladi.
    private func press() {
        held = true
        generation += 1
        let g = generation
        DispatchQueue.main.asyncAfter(deadline: .now() + Self.delay) { [weak self] in self?.activate(g) }
    }

    private func release() {
        held = false
        generation += 1
        guard active else { return }
        active = false
        DispatchQueue.main.async { self.onDeactivate?() }
    }

    private func activate(_ g: Int) {
        // Sichqoncha bilan sudrab turilgan bo'lsa aralashmaymiz.
        let dragging = [CGMouseButton.left, .right, .center].contains { CGEventSource.buttonState(.combinedSessionState, button: $0) }
        lock.lock()
        guard held, g == generation, !active, !dragging else { lock.unlock(); return }
        pinned = CGEvent(source: nil)?.location ?? .zero
        active = true
        lock.unlock()
        onActivate?()
    }

    /// Qo'yib yuborish hodisasi yo'qolsa ham panel osilib qolmasin.
    func verifyStillHeld() {
        lock.lock()
        // Aynan klaviatura holati: seans holatini o'zimiz yuborgan tugmalar o'chirib yuboradi.
        if active, !CGEventSource.flagsState(.hidSystemState).contains(trigger.mask) { release() }
        lock.unlock()
    }
}

/// Kursorni joyida ushlab turadi. Jarayon tugasa, tizim uni o'zi bo'shatadi.
enum Cursor {
    private static let prepare: Void = {
        typealias Conn = @convention(c) () -> Int32
        typealias SetProp = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
        let any = UnsafeMutableRawPointer(bitPattern: -2)
        guard let c = dlsym(any, "CGSMainConnectionID"), let s = dlsym(any, "CGSSetConnectionProperty") else { return }
        let id = unsafeBitCast(c, to: Conn.self)()
        _ = unsafeBitCast(s, to: SetProp.self)(id, id, "SetsCursorInBackground" as CFString, kCFBooleanTrue)
    }()
    static func freeze(_ on: Bool) {
        _ = prepare
        CGAssociateMouseAndMouseCursorPosition(on ? 0 : 1)
    }
}
