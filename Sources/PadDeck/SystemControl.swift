import AppKit
import AudioToolbox
import CoreAudio
import PadCore

enum Volume {
    private static func address(_ sel: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope = kAudioDevicePropertyScopeOutput) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: sel, mScope: scope, mElement: kAudioObjectPropertyElementMain)
    }
    private static func device() -> AudioDeviceID? {
        var a = address(kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal)
        var id = AudioDeviceID(0), size = UInt32(MemoryLayout<AudioDeviceID>.size)
        guard AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &a, 0, nil, &size, &id) == noErr, id != 0 else { return nil }
        return id
    }
    private static func settable(_ d: AudioDeviceID, _ a: inout AudioObjectPropertyAddress) -> Bool {
        var ok = DarwinBoolean(false)
        return AudioObjectHasProperty(d, &a) && AudioObjectIsPropertySettable(d, &a, &ok) == noErr && ok.boolValue
    }
    static func get() -> Double? {
        guard let d = device() else { return nil }
        var a = address(kAudioHardwareServiceDeviceProperty_VirtualMainVolume)
        guard settable(d, &a) else { return nil }
        var v = Float32(0), size = UInt32(4)
        return AudioObjectGetPropertyData(d, &a, 0, nil, &size, &v) == noErr ? Double(v) : nil
    }
    @discardableResult static func set(_ v: Double) -> Bool {
        guard let d = device() else { return false }
        var a = address(kAudioHardwareServiceDeviceProperty_VirtualMainVolume)
        guard settable(d, &a) else { return false }
        var f = Float32(min(1, max(0, v)))
        if f > 0, muted == true { setMuted(false) }
        return AudioObjectSetPropertyData(d, &a, 0, nil, 4, &f) == noErr
    }
    /// Oxirgi eshitiladigan ovoz: 0 da qolgan ovozni yoqishda shunga qaytiladi.
    private static var audible = 0.25
    private static let floor = 0.005
    /// Eshitilmayaptimi: ovozsiz rejim yoki ovoz 0.
    static var silent: Bool? {
        let v = get()
        if muted == true { return true }
        return v.map { $0 < floor } ?? muted
    }
    static func remember() { if muted != true, let v = get(), v >= floor { audible = v } }
    /// O'chirish va yoqish. Yoqilganda ovoz albatta eshitiladi: sath 0 bo'lsa, avvalgisi tiklanadi.
    static func toggleMute() -> Bool {
        guard let silent else { return false }
        if silent {
            let unmuted = muted == nil || setMuted(false)
            if let v = get(), v < floor { return set(audible) && unmuted }
            return unmuted
        }
        remember()
        // Ba'zi tashqi qurilmalarda ovozsiz rejim yo'q, ularda sath 0 qilinadi.
        return muted == nil ? set(0) : setMuted(true)
    }
    static var muted: Bool? {
        guard let d = device() else { return nil }
        var a = address(kAudioDevicePropertyMute)
        guard settable(d, &a) else { return nil }
        var m = UInt32(0), size = UInt32(4)
        return AudioObjectGetPropertyData(d, &a, 0, nil, &size, &m) == noErr ? m != 0 : nil
    }
    @discardableResult static func setMuted(_ on: Bool) -> Bool {
        guard let d = device() else { return false }
        var a = address(kAudioDevicePropertyMute)
        guard settable(d, &a) else { return false }
        var m: UInt32 = on ? 1 : 0
        return AudioObjectSetPropertyData(d, &a, 0, nil, 4, &m) == noErr
    }
}

enum Brightness {
    private typealias Get = @convention(c) (UInt32, UnsafeMutablePointer<Float>) -> Int32
    private typealias Set = @convention(c) (UInt32, Float) -> Int32
    private static let lib = dlopen("/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices", RTLD_NOW)
    private static let getter = lib.flatMap { dlsym($0, "DisplayServicesGetBrightness") }.map { unsafeBitCast($0, to: Get.self) }
    private static let setter = lib.flatMap { dlsym($0, "DisplayServicesSetBrightness") }.map { unsafeBitCast($0, to: Set.self) }

    private static func display() -> CGDirectDisplayID? {
        var ids = [CGDirectDisplayID](repeating: 0, count: 16), n: UInt32 = 0
        guard CGGetOnlineDisplayList(16, &ids, &n) == .success else { return nil }
        return ids.prefix(Int(n)).first { CGDisplayIsBuiltin($0) != 0 && CGDisplayIsAsleep($0) == 0 }
    }
    static func get() -> Double? {
        var v: Float = 0
        guard let d = display(), let getter, getter(d, &v) == 0 else { return nil }
        return Double(v)
    }
    @discardableResult static func set(_ v: Double) -> Bool {
        guard let d = display(), let setter else { return false }
        // 0 da ekran butunlay qorayib qoladi, shuning uchun eng kami 1%.
        return setter(d, Float(min(1, max(0.01, v)))) == 0
    }
}

/// Bluetooth kabi sekin qurilmalarda interfeys qotmasligi uchun faqat oxirgi qiymat yoziladi.
final class LevelWriter {
    private let queue = DispatchQueue(label: "PadDeck.levels", qos: .userInteractive)
    private let lock = NSLock()
    private var pending: [Zone: Double] = [:]
    func write(_ zone: Zone, _ v: Double) {
        lock.lock(); let first = pending[zone] == nil; pending[zone] = v; lock.unlock()
        guard first else { return }
        queue.async { [self] in
            lock.lock(); let v = pending.removeValue(forKey: zone); lock.unlock()
            guard let v else { return }
            if zone == .volume { Volume.set(v) } else { Brightness.set(v) }
        }
    }
    func flush() { queue.sync {} }
}

enum Keys {
    /// Foydalanuvchi ⌘ ni bosib turgan bo'lsa ham, yuborilgan tugmaga u qo'shilmaydi.
    static func tap(_ code: CGKeyCode, _ flags: CGEventFlags = []) {
        let src = CGEventSource(stateID: .privateState)
        for down in [true, false] {
            guard let e = CGEvent(keyboardEventSource: src, virtualKey: code, keyDown: down) else { continue }
            e.flags = flags
            e.setIntegerValueField(.eventSourceUserData, value: InputTap.marker)
            e.post(tap: .cgSessionEventTap)
        }
    }
    static func arrow(_ dir: Int) { tap(dir > 0 ? 124 : 123, [.maskNumericPad, .maskSecondaryFn]) }

    enum Media: Int { case play = 16, next = 17, previous = 18 }
    static func media(_ key: Media) {
        for down in [true, false] {
            let state = down ? 0xA : 0xB
            NSEvent.otherEvent(with: .systemDefined, location: .zero, modifierFlags: NSEvent.ModifierFlags(rawValue: UInt(state << 8)),
                               timestamp: 0, windowNumber: 0, context: nil, subtype: 8,
                               data1: key.rawValue << 16 | state << 8, data2: -1)?.cgEvent?.post(tap: .cghidEventTap)
        }
    }
}

enum Actions {
    private static func dock(_ name: String) -> Bool {
        typealias Send = @convention(c) (CFString, Int32) -> Int32
        guard let p = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CoreDockSendNotification") else { return false }
        _ = unsafeBitCast(p, to: Send.self)(name as CFString, 0)
        return true
    }
    private static func open(_ url: URL) { NSWorkspace.shared.open(url) }

    /// Bajarilmasa sabab qaytadi.
    static func run(_ a: PadAction) -> String? {
        switch a.kind {
        case .none: return T("Amal tanlanmagan", "Действие не выбрано", "No action set")
        case .openApp:
            guard let v = a.value, FileManager.default.fileExists(atPath: v) else { return T("Ilova topilmadi", "Приложение не найдено", "App not found") }
            NSWorkspace.shared.openApplication(at: URL(filePath: v), configuration: .init())
        case .openURL:
            guard let u = a.url else { return T("Sayt manzili noto‘g‘ri", "Неверный адрес сайта", "Invalid website address") }
            open(u)
        case .screenshot: NSWorkspace.shared.openApplication(at: URL(filePath: "/System/Applications/Utilities/Screenshot.app"), configuration: .init())
        case .screenshotArea: Keys.tap(21, [.maskCommand, .maskShift])
        case .showDesktop: if !dock("com.apple.showdesktop.awake") { return T("Ishlamadi", "Не сработало", "Didn’t work") }
        case .missionControl: if !dock("com.apple.expose.awake") { return T("Ishlamadi", "Не сработало", "Didn’t work") }
        case .appExpose: if !dock("com.apple.expose.front.awake") { return T("Ishlamadi", "Не сработало", "Didn’t work") }
        case .playPause: Keys.media(.play)
        case .nextTrack: Keys.media(.next)
        case .prevTrack: Keys.media(.previous)
        case .mute:
            guard Volume.toggleMute() else { return T("Bu qurilmada ovozsiz rejim yo‘q", "Это устройство нельзя заглушить", "This device can’t be muted") }
        case .spotlight: Keys.tap(49, .maskCommand)
        case .lockScreen: Keys.tap(12, [.maskCommand, .maskControl])
        case .displaySleep:
            let p = Process(); p.executableURL = URL(filePath: "/usr/bin/pmset"); p.arguments = ["displaysleepnow"]
            do { try p.run() } catch { return T("Ishlamadi", "Не сработало", "Didn’t work") }
        }
        return nil
    }
}
