import Foundation
import IOKit
import PadCore

/// MultitouchSupport orqali trackpad kadrlarini o'qiydi va PadEngine'ga beradi.
final class Touchpad {
    static let shared = Touchpad()

    private typealias Callback = @convention(c) (UnsafeRawPointer?, UnsafeRawPointer?, Int32, Double, Int32) -> Int32
    private typealias CreateList = @convention(c) () -> Unmanaged<CFArray>?
    private typealias Register = @convention(c) (UnsafeRawPointer, Callback) -> Void
    private typealias Start = @convention(c) (UnsafeRawPointer, Int32) -> Int32
    private typealias Stop = @convention(c) (UnsafeRawPointer) -> Int32

    private let lock = NSLock()
    private var engine = PadEngine()
    private var devices: [UnsafeRawPointer] = []
    /// To'xtatilgan qurilmalar ataylab bo'shatilmaydi: kechikkan callback o'chirilgan xotiraga tegmasin.
    private var retained: [CFArray] = []
    private(set) var frameCount = 0
    private var notifyPort: IONotificationPortRef?
    private var rescan: DispatchWorkItem?

    var onEvents: (([PadEvent]) -> Void)?
    /// Faqat sinov uchun: qurilmadan haqiqiy barmoqli kadr keldi.
    var onRealFrame: (() -> Void)?
    var deviceCount: Int { devices.count }

    private let handle = dlopen("/System/Library/PrivateFrameworks/MultitouchSupport.framework/MultitouchSupport", RTLD_NOW)
    private func sym<T>(_ name: String, _ type: T.Type) -> T? {
        guard let handle, let p = dlsym(handle, name) else { return nil }
        return unsafeBitCast(p, to: type)
    }

    private static let callback: Callback = { device, data, count, _, _ in
        Touchpad.shared.frame(device: Int(bitPattern: device), data: data, count: Int(count))
        return 0
    }

    // MTTouch tuzilishi: 96 bayt; id @16, holat @20, normallashgan x/y @32/36.
    private static let stride = 96

    func frame(device: Int, data: UnsafeRawPointer?, count: Int) {
        var touches: [Touch] = []
        if let data, count > 0 {
            for i in 0..<min(count, 16) {
                let p = data + i * Self.stride
                let state = p.load(fromByteOffset: 20, as: Int32.self)
                guard state == 3 || state == 4 else { continue } // 3 = endi tegdi, 4 = turibdi, 5 = ko'tarildi
                let x = Double(p.load(fromByteOffset: 32, as: Float.self)), y = Double(p.load(fromByteOffset: 36, as: Float.self))
                guard x.isFinite, y.isFinite else { continue }
                touches.append(Touch(id: Int(p.load(fromByteOffset: 16, as: Int32.self)),
                                     pos: Pt(min(1, max(0, x)), min(1, max(0, y))), isNew: state == 3))
            }
        }
        // Sinovda haqiqiy barmoq faqat sanaladi, natijaga aralashmaydi.
        if let onRealFrame { if !touches.isEmpty { onRealFrame() }; return }
        feed(device: device, touches: touches)
    }

    func feed(device: Int, touches: [Touch]) {
        lock.lock()
        frameCount &+= 1
        let ev = engine.process(device: device, touches: touches, time: ProcessInfo.processInfo.systemUptime)
        // Tartib buzilmasligi uchun navbatga qulf ichida qo'yiladi.
        if !ev.isEmpty { DispatchQueue.main.async { self.onEvents?(ev) } }
        lock.unlock()
    }

    func configure(_ s: Settings) {
        lock.lock(); defer { lock.unlock() }
        engine.layout = s.layout
        engine.buttonCount = s.buttons.count
        engine.sensitivity = s.sensitivity
        engine.absoluteLevels = s.absoluteLevels
    }
    func activate() { lock.lock(); engine.activate(time: ProcessInfo.processInfo.systemUptime); lock.unlock() }
    func deactivate() {
        lock.lock()
        let ev = engine.deactivate()
        if !ev.isEmpty { DispatchQueue.main.async { self.onEvents?(ev) } }
        lock.unlock()
    }

    func start() {
        restart()
        guard notifyPort == nil else { return }
        // Magic Trackpad ulansa yoki uzilsa ro'yxat yangilanadi.
        let port = IONotificationPortCreate(kIOMainPortDefault)
        notifyPort = port
        IONotificationPortSetDispatchQueue(port, .main)
        for type in [kIOFirstMatchNotification, kIOTerminatedNotification] {
            var it: io_iterator_t = 0
            let cb: IOServiceMatchingCallback = { _, it in
                while case let o = IOIteratorNext(it), o != 0 { IOObjectRelease(o) }
                Touchpad.shared.scheduleRestart()
            }
            if IOServiceAddMatchingNotification(port, type, IOServiceMatching("AppleMultitouchDevice"), cb, nil, &it) == KERN_SUCCESS {
                while case let o = IOIteratorNext(it), o != 0 { IOObjectRelease(o) }
            }
        }
    }

    /// Uyqudan keyin kadrlar to'xtab qoladi, shuning uchun qurilmalar qayta ochiladi.
    func scheduleRestart(after delay: Double = 1) {
        rescan?.cancel()
        let w = DispatchWorkItem { [weak self] in self?.restart() }
        rescan = w
        DispatchQueue.main.asyncAfter(deadline: .now() + delay, execute: w)
    }

    private func restart() {
        guard let create = sym("MTDeviceCreateList", CreateList.self),
              let register = sym("MTRegisterContactFrameCallback", Register.self),
              let unregister = sym("MTUnregisterContactFrameCallback", Register.self),
              let start = sym("MTDeviceStart", Start.self), let stop = sym("MTDeviceStop", Stop.self) else { return }
        for d in devices { unregister(d, Self.callback); _ = stop(d) }
        devices = []
        guard let list = create()?.takeRetainedValue() else { return }
        retained.append(list)
        for i in 0..<CFArrayGetCount(list) {
            guard let d = CFArrayGetValueAtIndex(list, i) else { continue }
            register(d, Self.callback)
            if start(d, 0) == 0 { devices.append(d) }
        }
    }
}
