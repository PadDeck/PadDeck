import AppKit
import ServiceManagement
import SwiftUI

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate, NSWindowDelegate {
    private var item: NSStatusItem!
    private var window: NSWindow?

    func applicationDidFinishLaunching(_ n: Notification) {
        if let i = CommandLine.arguments.firstIndex(of: "--selftest") {
            SelfTest.run(outDir: CommandLine.arguments.dropFirst(i + 1).first)
            return
        }
        if CommandLine.arguments.contains("--login-status") {
            print(["yo'q", "yoqilgan", "tasdiq kerak", "topilmadi"][SMAppService.mainApp.status.rawValue]); exit(0)
        }
        // Ikkita nusxa bir vaqtda ishlasa, har bir amal ikki marta bajariladi.
        let others = NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "-").filter { $0 != .current }
        if let o = others.first { o.activate(); NSApp.terminate(nil); return }

        // Belgilar ko'p bo'lsa, yangi belgi ekran kesigi (notch) ostida ko'rinmay qoladi: birinchi marta soatga yaqin qo'yiladi.
        let place = "NSStatusItem Preferred Position PadDeck"
        if UserDefaults.standard.object(forKey: place) == nil { UserDefaults.standard.set(300, forKey: place) }
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item.autosaveName = "PadDeck"
        item.button?.image = NSImage(systemSymbolName: "rectangle.and.hand.point.up.left.fill", accessibilityDescription: "PadDeck")
        let m = NSMenu(); m.delegate = self; item.menu = m
        installMainMenu()
        Controller.shared.onLanguage = { [weak self] in self?.installMainMenu() }
        Controller.shared.start()
        Controller.shared.enableLoginByDefault()
        Dock.update()
        DonateReminder.shared.start()
        Updater.shared.start()
        let d = UserDefaults.standard
        let first = !Controller.shared.trusted || !d.bool(forKey: "launched")
        if Welcome.needed { Welcome.shared.show { [weak self] in if first { self?.showSettings() } } } else if first { showSettings() }
        d.set(true, forKey: "launched")
    }

    func applicationShouldHandleReopen(_ a: NSApplication, hasVisibleWindows: Bool) -> Bool {
        if Updater.shared.blocked { RequiredUpdate.shared.show(front: true) }
        else if !Welcome.shared.front() { showSettings(); DonateReminder.shared.opened(after: 1) }
        return false
    }
    func applicationWillTerminate(_ n: Notification) { Controller.shared.shutdown() }

    func menuNeedsUpdate(_ m: NSMenu) {
        let c = Controller.shared
        m.removeAllItems()
        let s = Updater.shared.blocked ? T("Yangilash kerak", "Нужно обновить", "Update required") : !c.trusted ? T("Ruxsat kerak", "Нужен доступ", "Permission needed") : !c.settings.enabled ? T("O‘chirilgan", "Выключено", "Off") : c.running ? T("Tayyor", "Готово", "Ready") + ": \(c.settings.trigger.title)" : T("Kutmoqda", "Ожидание", "Waiting")
        m.addItem(withTitle: s, action: nil, keyEquivalent: "")
        m.addItem(.separator())
        let t = m.addItem(withTitle: T("Yoqilgan", "Включено", "Enabled"), action: #selector(toggle), keyEquivalent: ""); t.target = self; t.state = c.settings.enabled ? .on : .off
        m.addItem(withTitle: T("Sozlamalar…", "Настройки…", "Settings…"), action: #selector(showSettings), keyEquivalent: ",").target = self
        if let r = Updater.shared.available {
            m.addItem(withTitle: T("Yangilash: {0}", "Обновить до {0}", "Update to {0}", r.version), action: #selector(update), keyEquivalent: "").target = self
        }
        if Donate.url != nil { m.addItem(withTitle: T("PadDeck’ni qo‘llab-quvvatlash…", "Поддержать PadDeck…", "Support PadDeck…"), action: #selector(donate), keyEquivalent: "").target = self }
        m.addItem(.separator())
        m.addItem(withTitle: T("PadDeck’dan chiqish", "Завершить PadDeck", "Quit PadDeck"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
    }
    @objc private func toggle() { Controller.shared.settings.enabled.toggle() }

    @objc private func update() { if let r = Updater.shared.available { if Updater.shared.blocked { RequiredUpdate.shared.show(front: true) } else { showSettings() }; Updater.shared.install(r) } }
    @objc private func donate() { DonateReminder.shared.show(); NSApp.activate() }

    /// Matn maydonida ⌘C/⌘V, oynada ⌘W ishlashi uchun.
    private func installMainMenu() {
        let main = NSMenu()
        func sub(_ title: String, _ items: [(String, Selector, String)]) {
            let i = main.addItem(withTitle: title, action: nil, keyEquivalent: ""), m = NSMenu(title: title)
            items.forEach { m.addItem(withTitle: $0.0, action: $0.1, keyEquivalent: $0.2) }
            i.submenu = m
        }
        sub("PadDeck", [(T("PadDeck’dan chiqish", "Завершить PadDeck", "Quit PadDeck"), #selector(NSApplication.terminate(_:)), "q")])
        sub(T("Tahrirlash", "Правка", "Edit"), [(T("Kesish", "Вырезать", "Cut"), #selector(NSText.cut(_:)), "x"), (T("Nusxalash", "Копировать", "Copy"), #selector(NSText.copy(_:)), "c"),
                           (T("Qo‘yish", "Вставить", "Paste"), #selector(NSText.paste(_:)), "v"), (T("Hammasini tanlash", "Выбрать все", "Select All"), #selector(NSText.selectAll(_:)), "a")])
        sub(T("Oyna", "Окно", "Window"), [(T("Yopish", "Закрыть", "Close"), #selector(NSWindow.performClose(_:)), "w")])
        NSApp.mainMenu = main
    }

    @objc func showSettings() {
        if window == nil {
            window = Self.makeWindow()
            window?.delegate = self
            window?.center()
        }
        NSApp.setActivationPolicy(.regular)
        window?.makeKeyAndOrderFront(nil)
        NSApp.activate()
        KeyTip.shared.startIfNew()
    }
    static func makeWindow(page: Page = .general) -> NSWindow {
        let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 820, height: 720), styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "PadDeck"
        w.isReleasedWhenClosed = false
        w.contentViewController = NSHostingController(rootView: SettingsView(c: .shared, nav: Navigation(page)))
        w.setContentSize(CGSize(width: 820, height: 720))
        return w
    }
    func windowWillClose(_ n: Notification) { Dock.update() }
}

/// Oyna ochiq paytda ilova doim Dock'da turadi, yopilganda sozlamaga qaraladi.
enum Dock {
    static func update() { NSApp.setActivationPolicy(Controller.shared.settings.showInDock ? .regular : .accessory) }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
