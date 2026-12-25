import AppKit
import PadCore
import SwiftUI

/// `PadDeck --selftest <papka>`: haqiqiy ovoz/yorqinlik, HUD va ushlagich mantig'ini tekshiradi, oynalarni rasmga oladi.
/// Amallar ishga tushirilmaydi, ovoz va yorqinlik joyiga qaytariladi.
enum SelfTest {
    static var fails = 0
    static func check(_ ok: Bool, _ name: String) { print(ok ? "  ok   " : "  XATO ", name); if !ok { fails += 1 } }
    static func spin(_ s: Double) { RunLoop.main.run(until: Date() + s) }

    static func capture(_ w: NSWindow, _ dir: String?, _ name: String) {
        guard let dir else { return }
        typealias Fn = @convention(c) (CGRect, UInt32, UInt32, UInt32) -> Unmanaged<CGImage>?
        guard let p = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGWindowListCreateImage"),
              let img = unsafeBitCast(p, to: Fn.self)(.null, 8, UInt32(w.windowNumber), 1)?.takeRetainedValue() else { print("  rasm olinmadi", name); return }
        try? NSBitmapImageRep(cgImage: img).representation(using: .png, properties: [:])?.write(to: URL(filePath: dir + "/" + name + ".png"))
    }

    static func run(outDir: String?) {
        // Taymer orqali: asosiy navbat blokidan boshlansa, ichki spin() navbatni yurgiza olmaydi.
        RunLoop.main.add(Timer(timeInterval: 0.1, repeats: false) { _ in
            if CommandLine.arguments.contains("--e2e") { endToEnd() }
            else if let i = CommandLine.arguments.firstIndex(of: "--install-zip"), CommandLine.arguments.count > i + 2 { installZip(CommandLine.arguments[i + 1], CommandLine.arguments[i + 2]) }
            else if let i = CommandLine.arguments.firstIndex(of: "--update-flow"), CommandLine.arguments.count > i + 1 { updateFlow(CommandLine.arguments[i + 1]) }
            else if CommandLine.arguments.contains("--key-tip") { Controller.shared.persists = false; Controller.shared.settings = Settings(); keyTip(outDir) }
            else if CommandLine.arguments.contains("--memory") { memory() }
            else if CommandLine.arguments.contains("--shots") { shots(outDir) }
            else { body(outDir) }
            print(fails == 0 ? "SELFTEST O'TDI" : "SELFTEST: \(fails) XATO"); exit(fails == 0 ? 0 : 1)
        }, forMode: .common)
    }

    private static func body(_ dir: String?) {
        setvbuf(stdout, nil, _IONBF, 0)
        let c = Controller.shared, tp = Touchpad.shared
        c.persists = false
        c.settings = Settings()
        c.settings.lang = .uz
        var actions: [PadAction] = [], seeks: [Int] = []
        c.dryRun = { actions.append($0) }
        c.seekSink = { seeks.append($0) }
        tp.onEvents = { $0.forEach(c.handle) }
        tp.start(); tp.configure(c.settings)
        check(tp.deviceCount > 0, "trackpad ochildi (\(tp.deviceCount))")
        var real = 0
        tp.onRealFrame = { real += 1 } // haqiqiy barmoq natijaga aralashmasin

        func drag(_ pts: [Pt], shot: String? = nil) {
            for (i, p) in pts.enumerated() { tp.feed(device: 1, touches: [Touch(id: 1, pos: p, isNew: i == 0)]); spin(0.008) }
            if let shot { spin(0.3); capture(c.panel, dir, shot) }
            tp.feed(device: 1, touches: []); spin(0.05)
        }
        func line(_ a: Pt, _ b: Pt) -> [Pt] { (0...25).map { let f = Double($0) / 25; return Pt(a.x + (b.x - a.x) * f, a.y + (b.y - a.y) * f) } }

        let v0 = Volume.get(), m0 = Volume.muted, b0 = Brightness.get()
        c.open(); spin(0.4)
        capture(c.panel, dir, "hud-map")
        check(c.hud.levels[.brightness] == b0 && c.hud.levels[.volume] == (m0 == true ? 0 : v0), "slayderlar haqiqiy ovoz va yorqinlikni ko'rsatadi")
        if let v0 {
            Volume.set(0.2)
            drag(line(Pt(0.95, 0.2), Pt(0.95, 0.4)), shot: "hud-volume")
            spin(0.1); let v = Volume.get() ?? -1
            check(v > 0.36 && v < 0.52, "ovoz surish bilan oshdi: 0.20 → \(v)")
            // Ovozsiz tugmasi: o'chirish, yoqish, 0 da qolib ketmaslik.
            Volume.set(0.2); check(Volume.toggleMute() && Volume.silent == true, "ovozsiz tugmasi o'chiradi")
            check(Volume.toggleMute() && Volume.silent == false && abs((Volume.get() ?? 0) - 0.2) < 0.03, "yana bosilsa yoqadi: \(Volume.get() ?? -1)")
            Volume.set(0); check(Volume.toggleMute() && abs((Volume.get() ?? 0) - 0.2) < 0.03, "ovoz 0 bo'lsa, avvalgisi tiklanadi: \(Volume.get() ?? -1)")
            Volume.set(0); Volume.setMuted(true); check(Volume.toggleMute() && Volume.silent == false, "0 va ovozsiz birga bo'lsa ham yoqadi")
            Volume.set(v0); if let m0 { Volume.setMuted(m0); check(Volume.muted == m0, "ovozsiz holati qaytdi") }
            check(abs((Volume.get() ?? -1) - v0) < 0.02, "ovoz joyiga qaytdi")
        } else { print("  o'tkazildi: chiqish qurilmasi ovozni boshqartirmaydi") }
        if let b0 {
            Brightness.set(0.5); spin(0.1)
            drag(line(Pt(0.05, 0.4), Pt(0.05, 0.6)), shot: "hud-brightness")
            spin(0.2); let b = Brightness.get() ?? -1
            check(b > 0.66 && b < 0.82, "yorqinlik oshdi: 0.50 → \(b)")
            Brightness.set(b0); spin(0.2)
            check(abs((Brightness.get() ?? -1) - b0) < 0.03, "yorqinlik joyiga qaytdi")
        } else { print("  o'tkazildi: ichki ekran yo'q") }
        drag(line(Pt(0.2, 0.9), Pt(0.7, 0.9)), shot: "hud-buttons")
        check(actions == [PadAction(.playPause)], "4-tugma ishga tushdi")
        capture(c.panel, dir, "hud-message")
        drag(line(Pt(0.3, 0.1), Pt(0.6, 0.1)), shot: "hud-seek")
        check(seeks == [1, 1, 1, 1], "video o'tkazish \(seeks)")
        actions = []
        drag((0...50).map { let a = Double($0) / 50 * 2 * .pi; return Pt(0.5 + 0.13 * cos(a), 0.5 + 0.13 * 1.625 * sin(a)) }, shot: "hud-circle")
        check(actions == [PadAction(.missionControl)], "aylana → Mission Control")
        spin(0.2); capture(c.panel, dir, "hud-shape-result")
        // Tugma qo'yib yuborilganda tugallanmagan harakat bekor bo'ladi.
        actions = []
        tp.feed(device: 1, touches: [Touch(id: 5, pos: Pt(0.5, 0.9), isNew: true)]); spin(0.05)
        c.close(); tp.feed(device: 1, touches: []); spin(0.2)
        check(actions.isEmpty, "qo'yib yuborish bekor qiladi")
        spin(1); check(!c.panel.isVisible, "panel yopildi")

        print("  aralashuv: trackpad kadrlari \(real)"); tp.onRealFrame = nil
        rawFrames(c)
        tapLogic()
        triggerKeys()
        settingsLogic()
        versionPopover(dir)
        keyTip(dir)
    }

    /// Birinchi ochilishdagi ko'rsatma: faqat tugma qatori bosiladi, tanlangach yopiladi.
    private static func keyTip(_ dir: String?) {
        let c = Controller.shared, tip = KeyTip.shared, old = c.settings
        for l in [Lang.uz, .en, .ru, .de, .ar] {
            c.settings.lang = l; Lang.current = l
            let w = AppDelegate.makeWindow(); w.orderFrontRegardless(); spin(0.7)
            check(!tip.on, "ko'rsatma so'ralmasa chiqmaydi")
            tip.on = true; spin(0.5)
            let size = w.contentView!.bounds.size
            check(tip.row.height > 10 && tip.row.minX > (l.rightToLeft ? 0 : 200) && tip.row.maxX < size.width - (l.rightToLeft ? 200 : 0) && tip.row.minY > 170 && tip.row.maxY < size.height, "ko'rsatma qatorni topdi \(l.rawValue): \(tip.row)")
            capture(w, dir, "korsatma-\(l.rawValue)")
            if l == .uz {
                // Kulrang joydagi bosish sozlamani o'zgartirmaydi.
                let before = c.settings
                func click(_ p: CGPoint) {
                    for t in [NSEvent.EventType.leftMouseDown, .leftMouseUp] { NSApp.postEvent(NSEvent.mouseEvent(with: t, location: CGPoint(x: p.x, y: size.height - p.y), modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: w.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!, atStart: false) }
                    let until = Date() + 0.6
                    while Date() < until { if let e = NSApp.nextEvent(matching: .any, until: Date() + 0.05, inMode: .default, dequeue: true) { NSApp.sendEvent(e) } }
                }
                click(CGPoint(x: tip.row.maxX - 12, y: tip.row.minY - 30))
                check(c.settings == before && tip.on, "kulrang joy bosilmaydi")
                c.settings.trigger = old.trigger == .rightOption ? .rightCommand : .rightOption; spin(0.5)
                check(!tip.on, "tugma tanlangach ko'rsatma yopiladi")
            }
            tip.on = false; w.orderOut(nil)
        }
        c.settings = old; Lang.current = old.lang
    }

    /// Chap pastdagi logo bosilganda yonidan versiya oynasi ochiladi.
    private static func versionPopover(_ dir: String?) {
        let w = AppDelegate.makeWindow(); w.orderFrontRegardless(); spin(0.6)
        func popover() -> NSWindow? { NSApp.windows.first { $0.isVisible && String(describing: type(of: $0)).contains("Popover") } }
        check(popover() == nil, "versiya oynasi o'zidan-o'zi chiqmaydi")
        for t in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
            NSApp.postEvent(NSEvent.mouseEvent(with: t, location: CGPoint(x: 90, y: 42), modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: w.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!, atStart: false)
        }
        // spin() faqat navbatni yurgizadi, sichqoncha hodisalarini ilovaning o'zi tarqatishi kerak.
        let until = Date() + 1.2
        while Date() < until { if let e = NSApp.nextEvent(matching: .any, until: Date() + 0.05, inMode: .default, dequeue: true) { NSApp.sendEvent(e) } }
        check(popover() != nil, "logo bosilganda versiya oynasi ochiladi")
        if let p = popover() { check(p.frame.minX > w.frame.minX + 150, "u yon tomonda turadi"); capture(p, dir, "versiya-oyna") }
        w.orderOut(nil)
    }

    /// `--selftest <papka> --shots [panel|sozlama]`: faqat rasmlar; ikki qismi bir vaqtda yurishi mumkin.
    private static func shots(_ dir: String?) {
        Controller.shared.persists = false; Controller.shared.settings = Settings()
        let part = CommandLine.arguments.last
        let langs = ProcessInfo.processInfo.environment["SHOT_LANGS"].map { $0.split(separator: ",").compactMap { Lang(rawValue: String($0)) } } ?? Lang.allCases
        if part == "til" {
            for l in langs {
                Controller.shared.settings.lang = l; Lang.current = l
                let w = Welcome.makeWindow {}; w.orderFrontRegardless(); spin(0.4); capture(w, dir, "til-oyna-\(l.rawValue)"); w.orderOut(nil)
                let m = HUDModel(); m.mapVisible = true; m.levels = [.volume: 0.62, .brightness: 0.45]; m.settings.lang = l
                let h = NSWindow(contentRect: CGRect(origin: .zero, size: HUDPanel.size), styleMask: .borderless, backing: .buffered, defer: false)
                h.isReleasedWhenClosed = false; h.contentView = NSHostingView(rootView: HUDView(model: m).background { Wallpaper() })
                h.orderFrontRegardless(); spin(0.35); capture(h, dir, "til-panel-\(l.rawValue)"); h.orderOut(nil)
            }
            return
        }
        if part != "sozlama" { glassShots(dir) }
        if part == "panel" { return }
        Donate.url = Donate.url ?? URL(string: "https://example.com/donate")
        for l in [Lang.uz, .ru, .de] {
            Lang.current = l
            let w = DonateReminder.makeWindow {}
            w.orderFrontRegardless(); spin(0.5); capture(w, dir, "donat-" + l.rawValue); w.orderOut(nil)
        }
        let r = Updater.Release(version: "1.2.0", zip: URL(string: "https://github.com/x")!, page: URL(string: "https://github.com/x")!)
        for (n, st) in [("bor", .available(r)), ("jarayon", .working(r)), ("xato", .failed(Updater.text(.signature), r)), ("yangi", .upToDate), ("boshi", .idle)] as [(String, Updater.State)] {
            let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 480, height: 330), styleMask: .borderless, backing: .buffered, defer: false)
            let u = UpdateBadge.preview(st)
            w.isReleasedWhenClosed = false; w.contentView = NSHostingView(rootView: HStack(alignment: .bottom) { UpdateBadge(u: u).frame(width: 200); VersionInfo(u: u).background(.background) }.background(Color(white: 0.2)))
            w.orderFrontRegardless(); spin(0.3); capture(w, dir, "yangilash-" + n); w.orderOut(nil)
        }
        for l in langs { for (n, st) in [("", .available(r)), ("-xato", .failed(Updater.text(.location), r)), ("-jarayon", .working(r))] as [(String, Updater.State)] where n.isEmpty || l == .uz {
            Lang.current = l; let u = UpdateBadge.preview(st); u.official = false
            let w = RequiredUpdate.makeWindow(u); w.orderFrontRegardless(); spin(0.4); capture(w, dir, "majburiy-\(l.rawValue)\(n)"); w.orderOut(nil)
        } }
        for lang in langs { Controller.shared.settings.lang = lang; Lang.current = lang; for p in Page.allCases {
            let w = AppDelegate.makeWindow(page: p)
            w.orderFrontRegardless(); spin(0.6); capture(w, dir, "settings-\(lang.rawValue)-" + p.rawValue); w.orderOut(nil)
        } }
    }

    /// Xotira: hozirgi haqiqiy sarf, MB (Activity Monitor ko'rsatadigan son).
    static var footprint: Double {
        var i = task_vm_info_data_t(), n = mach_msg_type_number_t(MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<integer_t>.size)
        let r = withUnsafeMutablePointer(to: &i) { $0.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &n) } }
        return r == KERN_SUCCESS ? Double(i.phys_footprint) / 1_048_576 : -1
    }
    /// `--selftest x --memory`: panel yuzlab marta ochilib-yopilganda xotira o'smasligi kerak. Panel ko'rinmas, kursor va ovozga tegilmaydi.
    private static func memory() {
        setvbuf(stdout, nil, _IONBF, 0)
        Controller.shared.persists = false
        let m = HUDModel(), w = HUDPanel(model: m); m.levels = [.volume: 0.5, .brightness: 0.5]; w.alphaValue = 0.02; w.place()
        func use(_ n: Int, _ t: Double) {
            m.settings.style = PadStyle.allCases[n % PadStyle.allCases.count]; m.settings.color = PadColor.allCases[n % PadColor.allCases.count]
            m.content = .none; m.stroke = []; w.orderFrontRegardless(); m.mapVisible = true; spin(t)
            for i in 0..<6 { let v = Double(i) / 6
                if n % 2 == 0 { m.zone = .volume; m.finger = Pt(0.95, v); m.levels[.volume] = v; m.content = .level(.volume, v) } else { m.zone = .shape; m.stroke.append(Pt(0.4 + v / 5, 0.5)); m.finger = m.stroke.last }
                spin(t) }
            m.mapVisible = false; m.finger = nil; spin(t); w.orderOut(nil)
        }
        let start = footprint; var marks: [Double] = [], top = 0.0
        for n in 0..<400 { autoreleasepool { use(n, 0.008) }; top = max(top, footprint); if n % 80 == 79 { spin(0.3); marks.append(footprint) } }
        print("  panel: boshida \(Int(start)) MB, har 80 ochilishda", marks.map { Int($0) }, "eng ko'pi \(Int(top)) MB")
        check(marks.last! - marks[2] < 15, "400 ochilishda xotira o'smaydi")
        m.settings.style = .tomchiB; w.orderFrontRegardless(); m.mapVisible = true; spin(1); let o0 = footprint; spin(8); let o1 = footprint; w.orderOut(nil)
        print("  ochiq turganda \(Int(o0)) → \(Int(o1)) MB"); check(o1 - o0 < 10, "ochiq turganda ham o'smaydi")
        var win: [Double] = []
        for k in 0..<5 { for p in Page.allCases { autoreleasepool { let q = AppDelegate.makeWindow(page: p); q.alphaValue = 0.02; q.ignoresMouseEvents = true; q.orderFrontRegardless(); spin(0.12); q.orderOut(nil); q.contentView = nil } }; _ = k; spin(0.2); win.append(footprint) }
        print("  sozlamalar oynasi", win.map { Int($0) }); check(win[4] - win[1] < 40, "sozlamalar oynasi ham o'smaydi")
    }

    private static func glassShots(_ dir: String?) {
        guard dir != nil else { return }
        let busy = AnyView(ZStack { Color.white; Text(String(repeating: "Oq fondagi matn hujjat sahifasi ", count: 120)).font(.system(size: 14)).foregroundStyle(.black) })
        let fons: [(String, AnyView)] = [("rangli", AnyView(Wallpaper())), ("oq", busy), ("qora", AnyView(Color.black))]
        let circle = (0...50).map { let a = Double($0) / 50 * 2 * .pi; return Pt(0.5 + 0.12 * cos(a), 0.5 + 0.12 * 1.625 * sin(a)) }
        let states: [(String, (HUDModel) -> Void)] = [
            ("ovoz", { $0.zone = .volume; $0.finger = Pt(0.95, 0.5); $0.content = .level(.volume, 0.62) }),
            ("tugma", { $0.zone = .buttons; $0.finger = Pt(0.7, 0.9); $0.highlight = 3; $0.content = .buttons(3) }),
            ("shakl", { $0.zone = .shape; $0.stroke = circle; $0.finger = circle.last }),
        ]
        func shot(_ name: String, _ bg: AnyView, _ style: PadStyle, _ color: PadColor, _ set: (HUDModel) -> Void) {
            let m = HUDModel(); m.mapVisible = true; m.levels = [.volume: 0.62, .brightness: 0.45]; m.settings.style = style; m.settings.color = color; m.settings.lang = .uz; set(m)
            let w = NSWindow(contentRect: CGRect(origin: .zero, size: HUDPanel.size), styleMask: .borderless, backing: .buffered, defer: false)
            w.isReleasedWhenClosed = false
            w.contentView = NSHostingView(rootView: HUDView(model: m).background { bg })
            w.orderFrontRegardless(); spin(0.35); capture(w, dir, name); w.orderOut(nil)
        }
        for (fon, bg) in fons { for (name, set) in states { shot("glass-\(fon)-\(name)", bg, .tomchiB, .asl, set) } }
        shot("ovozsiz", fons[0].1, .tomchiB, .asl) { $0.levels[.volume] = 0; $0.zone = .buttons; $0.highlight = 4; $0.finger = Pt(0.78, 0.9); $0.content = .buttons(4) }
        for s in PadStyle.allCases { for (i, st) in states.enumerated() { shot("dizayn-\(s.rawValue)-\(st.0)", fons[i == 1 ? 1 : 0].1, s, .asl) { m in
            st.1(m)
            // Barmoq shu dizayndagi haqiqiy joyda tursin.
            if let z = m.zone, z != .shape { let r = m.settings.layout.rect(z); m.finger = Pt(r.minX + r.width * (z == .buttons ? 0.7 : 0.5), r.midY) }
        } } }
        for p in PadColor.allCases { shot("rang-\(p.rawValue)", fons[0].1, .tomchiB, p, states[1].1) ; shot("rang2-\(p.rawValue)", fons[0].1, .markaz, p, states[0].1) }
    }

    /// Trackpad beradigan xom kadrlar (96 bayt, holat kodlari bilan).
    private static func rawFrames(_ c: Controller) {
        var actions = 0
        c.dryRun = { _ in actions += 1 }
        func raw(_ state: Int32?, _ x: Float, _ y: Float) {
            var b = [UInt8](repeating: 0, count: 96)
            b.withUnsafeMutableBytes { p in
                p.storeBytes(of: 7, toByteOffset: 16, as: Int32.self); p.storeBytes(of: state ?? 0, toByteOffset: 20, as: Int32.self)
                p.storeBytes(of: x, toByteOffset: 32, as: Float.self); p.storeBytes(of: y, toByteOffset: 36, as: Float.self)
                Touchpad.shared.frame(device: 2, data: p.baseAddress, count: state == nil ? 0 : 1)
            }
            spin(0.01)
        }
        raw(3, 0.5, 0.9); raw(4, 0.5, 0.9)
        c.open(); for _ in 0..<5 { raw(4, 0.5, 0.9) }
        check(c.hud.zone == nil, "oldindan turgan barmoq hisobga olinmaydi")
        raw(5, 0.5, 0.9); raw(7, 0.5, 0.9); raw(nil, 0, 0)
        check(actions == 0, "uning ko'tarilishi tugmani bosmaydi")
        raw(1, 0.5, 0.9); raw(2, 0.5, 0.9); check(c.hud.zone == nil, "havodagi barmoq hisobga olinmaydi")
        raw(3, 0.5, 0.9); raw(4, 0.5, 0.9); check(c.hud.zone == .buttons, "yangi barmoq ishlaydi")
        raw(5, 0.5, 0.9); check(actions == 1, "ko'tarilganda tugma ishga tushadi")
        raw(nil, 0, 0); c.close(); spin(1)
    }

    /// `--selftest --install-zip <zip> <ilova>`: tarmoqsiz o'rnatish qadami.
    private static func installZip(_ zip: String, _ app: String) {
        let old = NSDictionary(contentsOfFile: app + "/Contents/Info.plist")?["CFBundleShortVersionString"] as? String ?? "0"
        do { try Updater.install(zip: URL(filePath: zip), over: URL(filePath: app), current: old); print("natija: o'rnatildi") }
        catch { print("natija: \(error)") }
    }

    /// `--selftest --update-flow <holat>`: VERSION=1.2.1 bilan yig'ilgan nusxada haqiqiy 1.2.2 relizigacha yangilanish.
    /// `--update-flow haqiqiy 1.2.4` — GitHub'dagi update.json bilan, shu versiyagacha.
    /// Qayta ishga tushirish o'rniga qayd etiladi. Nusxaning o'zi almashadi, shuning uchun vaqtinchalik papkada yurgiziladi.
    private static func updateFlow(_ mode: String) {
        setvbuf(stdout, nil, _IONBF, 0)
        let u = Updater.shared, c = Controller.shared; c.persists = false; c.settings = Settings()
        let must = mode.hasPrefix("majburiy"), app = Bundle.main.bundleURL
        var restarts: [Bool] = [], idle = 0.0
        u.restart = { _, bg in restarts.append(bg) }; u.idle = { idle }
        let target = mode == "haqiqiy" ? CommandLine.arguments.last! : "1.2.2"
        if mode != "haqiqiy" { u.fetch = { Updater.manifest(Data(#"{"version":"1.2.2"\#(must ? #","minimum":"1.2.2""# : "")}"#.utf8)) } }
        func version() -> String { NSDictionary(contentsOf: app.appending(path: "Contents/Info.plist"))?["CFBundleShortVersionString"] as? String ?? "?" }
        func wait(_ s: Double, _ ok: () -> Bool) -> Bool { let t = Date(); while !ok(), Date().timeIntervalSince(t) < s { spin(0.1) }; return ok() }
        check(Updater.current == "1.2.1" && app.path.contains("/scratchpad/"), "sinov nusxasi")
        check(u.official == !mode.hasSuffix("kod"), "rasmiy imzo: \(u.official)")
        if mode == "ochirilgan" { c.settings.autoUpdate = false; idle = 999 }
        if mode == "panel" { idle = 999; c.open() }
        u.check(quiet: true)
        check(wait(20) { u.state != .checking && u.state != .idle }, "reliz topildi")
        switch mode {
        case "jim", "haqiqiy":
            spin(1); check(u.available != nil && restarts.isEmpty, "Mac band paytda kutadi")
            idle = 61; u.tick(); check(wait(60) { !restarts.isEmpty }, "bo'sh paytda o'zi yangilandi"); check(restarts == [true], "fokusni olmaydi")
        case "panel":
            spin(1); u.tick(); check(u.available != nil && version() == "1.2.1", "panel ochiq paytda boshlanmaydi")
            c.close(); u.tick(); check(wait(60) { !restarts.isEmpty }, "panel yopilgach yangilandi")
        case "ochirilgan", "jim-kod":
            idle = 999; u.tick(); spin(4); check(u.available != nil && restarts.isEmpty && version() == "1.2.1" && !u.blocked, "o'zi yangilanmaydi va to'xtamaydi"); return
        case "majburiy":
            check(wait(60) { !restarts.isEmpty } && !u.blocked, "majburiysi kutmasdan yangilandi")
        case "majburiy-kod":
            check(u.blocked && Updater.windowOpen && restarts.isEmpty, "koddan yig'ilgani to'xtadi, oyna chiqdi")
            check(!c.tap.isRunning, "panel tugmasi ishlamaydi")
        case "majburiy-joy":
            // Yozib bo'lmaydigan papka: o'zi yangilana olmaydi, shuning uchun to'xtaydi va oynada sababini aytadi.
            check(wait(60) { u.blocked } && Updater.windowOpen && restarts.isEmpty && version() == "1.2.1", "o'rnatib bo'lmasa to'xtadi, oyna chiqdi")
            check(c.trusted && !c.tap.isRunning, "ruxsat bor, lekin panel tugmasi ishlamaydi")
            u.fetch = { Updater.manifest(Data(#"{"version":"1.2.2"}"#.utf8)) }; u.check(quiet: true)
            check(wait(20) { !u.blocked } && c.tap.isRunning, "talab olib tashlansa yana ishlaydi"); c.shutdown()
        default: check(false, "noma'lum holat")
        }
        if !mode.hasPrefix("majburiy-") { check(version() == target && Updater.isOfficial(app), "yangi versiya joyida: \(version())") }
    }

    /// Har bir tugma varianti o'zida ochiladi, boshqalarida ochilmaydi.
    private static func triggerKeys() {
        for k in TriggerKey.allCases {
            let t = InputTap(); t.setTrigger(k)
            var on = 0; t.onActivate = { on += 1 }
            for other in TriggerKey.allCases + [k] {
                on = 0
                for raw in [other.mask.rawValue | other.deviceBit, 0] {
                    let e = CGEvent(keyboardEventSource: nil, virtualKey: CGKeyCode(other.keyCode), keyDown: true)!
                    e.type = .flagsChanged; e.flags = CGEventFlags(rawValue: raw); _ = t.handle(.flagsChanged, e)
                    if raw != 0 { spin(0.2) }
                }
                check(on == (other == k ? 1 : 0), "sozlama \(k.title), bosildi \(other.title): \(on == 1 ? "ochildi" : "ochilmadi")")
            }
        }
    }

    private static func tapLogic() {
        let t = InputTap()
        var on = 0, off = 0
        t.onActivate = { on += 1 }; t.onDeactivate = { off += 1 }
        func flags(_ code: Int64, _ raw: UInt64) -> Bool {
            let e = CGEvent(keyboardEventSource: nil, virtualKey: CGKeyCode(code), keyDown: true)!
            e.type = .flagsChanged; e.flags = CGEventFlags(rawValue: raw); return t.handle(.flagsChanged, e)
        }
        func mouse(_ ty: CGEventType) -> Bool {
            t.handle(ty, CGEvent(mouseEventSource: nil, mouseType: ty, mouseCursorPosition: CGEvent(source: nil)!.location, mouseButton: .left)!)
        }
        func key(_ marked: Bool = false) -> Bool {
            let e = CGEvent(keyboardEventSource: nil, virtualKey: 8, keyDown: true)!
            if marked { e.setIntegerValueField(.eventSourceUserData, value: InputTap.marker) }
            return t.handle(.keyDown, e)
        }
        let cmd = CGEventFlags.maskCommand.rawValue
        check(flags(54, cmd | 0x10), "⌘ ilovalarga ham o'tadi"); check(mouse(.mouseMoved), "faollashguncha kursor erkin")
        spin(0.25); check(on == 1 && t.isActive, "bosib turilganda faollashadi")
        check(!mouse(.mouseMoved) && !mouse(.leftMouseDown) && !mouse(.leftMouseUp), "faol paytda kursor va bosish yutiladi")
        check(key(true) && t.isActive, "o'zimiz yuborgan tugma bekor qilmaydi")
        check(!mouse(.leftMouseDown), "bosish yutildi"); _ = flags(54, 0); spin(0.05)
        check(off == 1 && !t.isActive, "qo'yib yuborilganda o'chadi")
        check(!mouse(.leftMouseUp) && mouse(.leftMouseDown) && mouse(.leftMouseUp), "yutilgan bosishning juftligi saqlanadi")
        _ = flags(54, cmd | 0x10); check(key(), "⌘C o'tadi"); spin(0.25)
        check(on == 1, "⌘C panelni ochmaydi"); _ = flags(54, 0)
        _ = flags(55, cmd | 0x8); spin(0.25); check(on == 1, "chap ⌘ panelni ochmaydi"); _ = flags(55, 0)
        _ = flags(54, cmd | 0x10); spin(0.05); _ = flags(54, 0); spin(0.25); check(on == 1, "tez bosish panelni ochmaydi")
        _ = flags(54, cmd | 0x10 | CGEventFlags.maskShift.rawValue); spin(0.25); check(on == 1, "⇧⌘ panelni ochmaydi"); _ = flags(54, 0)
        _ = flags(54, cmd | 0x10); spin(0.25); check(on == 2, "qayta ochiladi")
        t.verifyStillHeld(); spin(0.05)
        check(off == 2 && !t.isActive, "yo'qolgan qo'yib yuborish nazoratchi bilan tuzaladi")
    }

    private static func settingsLogic() {
        var s = Settings(); s.trigger = .rightOption; s.buttons[0] = PadAction(.openURL, "youtube.com")
        let d = try! JSONEncoder().encode(s)
        check((try? JSONDecoder().decode(Settings.self, from: d)) == s, "sozlamalar saqlanib o'qiladi")
        let partial = try? JSONDecoder().decode(Settings.self, from: Data(#"{"enabled":false,"trigger":"nomalum","buttons":[]}"#.utf8))
        check(partial?.enabled == false && partial?.trigger == .rightCommand && partial?.buttons.count == 5, "buzuq sozlama ilovani buzmaydi")
        check(Controller.shouldEnableLogin(applied: false, path: "/Applications/PadDeck.app"), "yangi o'rnatishda avtomatik yuklanish yoqiladi")
        check(!Controller.shouldEnableLogin(applied: true, path: "/Applications/PadDeck.app"), "o'chirilgan bo'lsa qayta yoqilmaydi")
        check(!Controller.shouldEnableLogin(applied: false, path: "/Users/x/PadDeck/dist/PadDeck.app"), "yig'ilgan nusxa ro'yxatga qo'shilmaydi")
        check(Lang.preferred(["ru-RU", "en"]) == .ru && Lang.preferred(["uz-Cyrl-UZ"]) == .uz && Lang.preferred(["fr-FR", "en-GB"]) == .fr && Lang.preferred(["zh-Hans-CN"]) == .zh && Lang.preferred(["sv-SE", "de"]) == .de && Lang.preferred(["sv"]) == .en, "til macOS'ga qarab tanlanadi")
        check(partial?.style == .tomchiB && partial?.color == .asl, "eski foydalanuvchida Tomchi B va asl rang")
        var themed = Settings(); themed.style = .dok; themed.color = .neon
        check((try? JSONDecoder().decode(Settings.self, from: JSONEncoder().encode(themed))) == themed && themed.layout.flipped, "tanlangan dizayn va rang saqlanadi")
        check((try? JSONDecoder().decode(Settings.self, from: Data(#"{"style":"yo'q","color":"yo'q"}"#.utf8)))?.style == .tomchiB, "noma'lum dizayn ilovani buzmaydi")
        check(partial?.lang == .uz, "eski foydalanuvchida o'zbekcha qoladi")
        check(Donate.parse("https://speechlab.uz/x") != nil && Donate.parse("") == nil && Donate.parse("http://x.uz") == nil && Donate.parse(nil) == nil, "donat manzili faqat https")
        check(Updater.isNewer("1.10", than: "1.9.9") && Updater.isNewer("2", than: "1.9") && !Updater.isNewer("1.1.0", than: "1.1") && !Updater.isNewer("1.0", than: "1.1") && !Updater.isNewer("x", than: "1"), "versiyalar to'g'ri solishtiriladi")
        func rel(_ tag: String, _ url: String, _ extra: String = "") -> Updater.Release? {
            Updater.parse(Data("{\"tag_name\":\"\(tag)\",\"html_url\":\"https://github.com/a/b\",\(extra)\"assets\":[{\"name\":\"PadDeck.zip\",\"browser_download_url\":\"\(url)\"}]}".utf8))
        }
        check(rel("v1.2.0", "https://github.com/a/PadDeck.zip")?.version == "1.2.0", "reliz o'qiladi")
        check(rel("v1.2.0", "https://evil.com/PadDeck.zip") == nil && rel("beta", "https://github.com/a") == nil && rel("v2", "https://github.com/a", "\"draft\":true,") == nil, "begona yoki qoralama reliz rad etiladi")
        func man(_ json: String) -> Updater.Release? { Updater.manifest(Data(json.utf8)) }
        let plain = man(#"{"version":"1.4.0"}"#), must = man(#"{"version":"1.4.0","minimum":"1.3.0"}"#)
        check(plain?.zip.absoluteString == "https://github.com/PadDeck/PadDeck/releases/download/v1.4.0/PadDeck.zip" && plain?.required(for: "1.0") == false, "update.json o'qiladi, talabsiz reliz majburiy emas")
        check(must?.required(for: "1.2.9") == true && must?.required(for: "1.3.0") == false && must?.required(for: "1.10") == false, "majburiy yangilanish faqat eski versiyalarga")
        check(man(#"{"version":"1.4.0","minimum":"9.0"}"#)?.required(for: "1.2") == false && man(#"{"version":"1.4.0","minimum":"x"}"#)?.required(for: "1.2") == false, "bajarib bo'lmaydigan talab hech kimni to'xtatmaydi")
        check(man(#"{"version":"../../evil"}"#) == nil && man("<html>") == nil, "buzuq update.json rad etiladi")
        check(partial?.autoUpdate == true, "eski foydalanuvchida avtomatik yangilash yoqiq")
        check(!Updater.isOfficial(URL(filePath: "/System/Applications/Notes.app")), "begona ilova rasmiy hisoblanmaydi")
        let day = 86_400.0, now = Date()
        check(!DonateReminder.isDue(opens: 1, last: nil, now: now) && DonateReminder.isDue(opens: 2, last: nil, now: now), "donat oynasi birinchi ochilishda chiqmaydi, ikkinchisida chiqadi")
        check(DonateReminder.nextCount(0, launchedBefore: false) == 1 && DonateReminder.nextCount(1, launchedBefore: true) == 2 && DonateReminder.nextCount(0, launchedBefore: true) == 2, "ochilishlar sanaladi")
        check(!DonateReminder.isDue(opens: 99, last: now - 29 * day, now: now), "keyin 30 kundan oldin chiqmaydi")
        check(DonateReminder.isDue(opens: 3, last: now - 30 * day, now: now) && DonateReminder.isDue(opens: 3, last: now + 9 * day, now: now), "30 kunda chiqadi, soat adashsa ham")
        check(Controller.linger(.level(.volume, 0.5), age: 0) == 0 && Controller.linger(.seek(1), age: 0) == 0 && Controller.linger(.message(symbol: "", text: "", ok: true), age: 1) == 0, "panel amaldan keyin kutib turmaydi")
        check(Controller.linger(.message(symbol: "", text: "", ok: true), age: 0.1) > 0.3 && Controller.linger(.message(symbol: "", text: "", ok: false), age: 0) > 1, "hozirgina chiqqan natija o'qib olinadi")
        check(partial?.showInDock == true, "eski foydalanuvchida Dock belgisi yoqiq")
        let old = Lang.current
        for k in ActionKind.allCases where ![.none, .missionControl, .appExpose, .spotlight].contains(k) {
            let names = Set([Lang.uz, .ru, .en].map { l -> String in Lang.current = l; return k.title })
            check(names.count == 3, "\(k.rawValue) uch tilda")
            Lang.current = .en; let en = k.title
            check(Translations.table.values.allSatisfy { $0[en]?.isEmpty == false }, "\(k.rawValue) qolgan tillarda")
        }
        check(Set(Translations.table.keys).union([.uz, .ru, .en]) == Set(Lang.allCases) && Set(Translations.table.values.map { Set($0.keys) }).count == 1, "har tilda bir xil matnlar bor")
        Lang.current = .de; check(T("a", "b", "Button {0}", "3") == "Taste 3" && T("a", "b", "yo'q matn") == "yo'q matn", "o'rin almashtirish va inglizchaga qaytish")
        Lang.current = old
        check(PadAction(.openURL, "youtube.com").url?.absoluteString == "https://youtube.com", "sayt manzili")
        check(PadAction(.openURL, "file:///etc/passwd").url == nil && PadAction(.openURL, " ").url == nil, "noto'g'ri manzil rad etiladi")
        check(Settings().buttons.allSatisfy { $0.kind != .openApp || $0.appIcon != nil }, "standart ilovalar mavjud")
    }

    /// Haqiqiy ushlagich va tizim hodisalari bilan (Universal kirish ruxsati kerak).
    private static func endToEnd() {
        setvbuf(stdout, nil, _IONBF, 0)
        let c = Controller.shared
        guard AXIsProcessTrusted() else { check(false, "ruxsat yo'q, sinov o'tkazilmadi"); return }
        c.persists = false; c.settings = Settings()
        // Yuborilgan strelkalarni oxirida ushlab qolamiz: ochiq ilovaga hech narsa yetib bormaydi.
        final class Box { var keys: [(Int64, UInt64)] = [] }
        let box = Box()
        let sink = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .tailAppendEventTap, options: .defaultTap, eventsOfInterest: 1 << 10 | 1 << 11, callback: { _, t, e, r in
            guard e.getIntegerValueField(.eventSourceUserData) == InputTap.marker, e.getIntegerValueField(.keyboardEventKeycode) != 90 else { return Unmanaged.passUnretained(e) }
            if t == .keyDown { Unmanaged<Box>.fromOpaque(r!).takeUnretainedValue().keys.append((e.getIntegerValueField(.keyboardEventKeycode), e.flags.rawValue)) }
            return nil
        }, userInfo: Unmanaged.passUnretained(box).toOpaque())
        guard let sink else { check(false, "nazorat ushlagichi"); return }
        CFRunLoopAddSource(CFRunLoopGetMain(), CFMachPortCreateRunLoopSource(nil, sink, 0), .commonModes)
        // Haqiqiy barmoq yoki tugma sinovga aralashsa, natija ishonchsiz: alohida sanaladi.
        var real = 0, keys = 0
        let watch = NSEvent.addGlobalMonitorForEvents(matching: [.keyDown, .flagsChanged]) { e in if e.cgEvent?.getIntegerValueField(.eventSourceUnixProcessID) != Int64(getpid()) { keys += 1 } }
        Touchpad.shared.onRealFrame = { real += 1 }
        defer { if let watch { NSEvent.removeMonitor(watch) }; print("  aralashuv: trackpad kadrlari \(real), tugmalar \(keys)") }
        c.start(); spin(0.3)
        check(c.running, "ushlagich ishga tushdi")
        func cmd(_ down: Bool) {
            let e = CGEvent(keyboardEventSource: CGEventSource(stateID: .hidSystemState), virtualKey: 54, keyDown: down)!
            e.type = .flagsChanged; e.flags = down ? CGEventFlags(rawValue: CGEventFlags.maskCommand.rawValue | 0x10) : []
            e.post(tap: .cghidEventTap)
        }
        let where0 = CGEvent(source: nil)!.location
        cmd(true); spin(0.4)
        check(c.isOpen && c.panel.isVisible, "⌘ bosilganda panel ochildi")
        CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: CGPoint(x: where0.x > 300 ? where0.x - 120 : where0.x + 120, y: where0.y), mouseButton: .left)!.post(tap: .cghidEventTap)
        spin(0.15)
        let w1 = CGEvent(source: nil)!.location
        check(hypot(w1.x - where0.x, w1.y - where0.y) < 2, "kursor joyida turdi")
        for i in 0...20 { Touchpad.shared.feed(device: 1, touches: [Touch(id: 1, pos: Pt(0.3 + 0.015 * Double(i), 0.1), isNew: i == 0)]); spin(0.008) }
        Touchpad.shared.feed(device: 1, touches: []); spin(0.15)
        check(box.keys.count == 4 && box.keys.allSatisfy { $0.0 == 124 && $0.1 & CGEventFlags.maskCommand.rawValue == 0 }, "→ tugmasi ⌘ siz yuborildi: \(box.keys)")
        check(c.isOpen, "o'z tugmamiz panelni yopmadi")
        let v0 = Volume.get(), m0 = Volume.muted
        for i in 0...10 { Touchpad.shared.feed(device: 1, touches: [Touch(id: 2, pos: Pt(0.97, 0.5 + 0.001 * Double(i)), isNew: i == 0)]); spin(0.008) }
        Touchpad.shared.feed(device: 1, touches: []); spin(0.05)
        let t0 = Date(); cmd(false)
        while c.panel.isVisible, Date().timeIntervalSince(t0) < 2 { spin(0.01) }
        let gone = Date().timeIntervalSince(t0)
        if let v0 { Volume.set(v0) }; if let m0 { Volume.setMuted(m0) }
        check(!c.isOpen && gone < 0.35, "ovozdan keyin qo'yib yuborilganda darhol yopildi: \(Int(gone * 1000)) ms")
        CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: CGPoint(x: where0.x, y: where0.y), mouseButton: .left)!.post(tap: .cghidEventTap)
        for _ in 0..<15 { cmd(true); spin(0.18); cmd(false); spin(0.04) }
        spin(1.2); check(!c.isOpen && !c.panel.isVisible && !c.tap.isActive, "15 marta tez ochib-yopishda osilib qolmadi")
        // Strelka yuborilgach ham tugma bosilgan hisoblanishi kerak: ketma-ket, tanaffus bilan o'tkazish.
        // Strelka o'rniga F20: tizimga oxirigacha yetib boradi (xato shunda chiqadi), lekin ilovalarga ta'sir qilmaydi.
        var sent = 0
        c.seekSink = { _ in sent += 1; Keys.tap(90, [.maskNumericPad, .maskSecondaryFn]) }
        for k in TriggerKey.allCases {
            c.settings.trigger = k; sent = 0
            func post(_ down: Bool) {
                let e = CGEvent(keyboardEventSource: CGEventSource(stateID: .hidSystemState), virtualKey: CGKeyCode(k.keyCode), keyDown: down)!
                e.type = .flagsChanged; e.flags = down ? CGEventFlags(rawValue: k.mask.rawValue | k.deviceBit) : []
                e.post(tap: .cghidEventTap)
            }
            post(true); spin(0.3)
            for _ in 0..<3 {
                for x in [0.75, 0.751] { Touchpad.shared.feed(device: 1, touches: [Touch(id: 1, pos: Pt(x, 0.1), isNew: x == 0.75)]); spin(0.02) }
                Touchpad.shared.feed(device: 1, touches: []); spin(0.6)
            }
            check(c.isOpen && sent == 3, "\(k.title): 3 marta ketma-ket o'tkazish (\(sent)/3)")
            post(false); spin(0.15); check(!c.isOpen, "\(k.title): qo'yib yuborilganda yopildi")
        }
        c.shutdown(); check(!c.tap.isRunning, "ushlagich to'xtadi")
    }
}
