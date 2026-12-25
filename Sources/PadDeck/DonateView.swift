import AppKit
import SwiftUI

/// Donat sahifasini ochadigan tugma. Sahifa summani havoladan olmaydi, shuning uchun summa o'sha yerda tanlanadi.
struct DonateButton: View {
    var onOpen: () -> Void = {}

    var body: some View {
        VStack(spacing: 12) {
            Button {
                guard let u = Donate.url else { return }
                NSWorkspace.shared.open(u); onOpen()
            } label: {
                Label(T("PadDeck’ni qo‘llab-quvvatlash", "Поддержать PadDeck", "Support PadDeck"), systemImage: "heart.fill")
                    .font(.system(size: 15, weight: .semibold)).foregroundStyle(.white)
                    .frame(maxWidth: .infinity).frame(height: 44)
                    // Tizim uslubi faol bo'lmagan oynada tugmani o'chirilgandek xira qiladi, shuning uchun rang o'zimizniki.
                    .background(Capsule().fill(Color(red: 0.93, green: 0.20, blue: 0.42))).contentShape(Capsule())
            }
            .buttonStyle(.plain)
            Text(T("Summani brauzerda ochiladigan sahifada tanlaysiz.", "Сумму вы выберете на странице, которая откроется в браузере.", "You choose the amount on the page that opens in your browser."))
                .font(.caption).foregroundStyle(.secondary).multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
        }
    }
}

/// Oyda bir marta chiqadigan kichik oyna.
struct DonatePrompt: View {
    let close: () -> Void
    var body: some View {
        VStack(spacing: 14) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 68, height: 68)
            Text(T("PadDeck sizga yoqdimi?", "Нравится PadDeck?", "Enjoying PadDeck?")).font(.title2.bold())
            Text(T("Ilova bepul. Rivojlanishiga yordam bermoqchi bo‘lsangiz, istalgan summada qo‘llab-quvvatlang.",
                   "Приложение бесплатное. Если хотите помочь его развитию, поддержите любой суммой.",
                   "The app is free. If you’d like to help it grow, support it with any amount."))
                .multilineTextAlignment(.center).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            DonateButton(onOpen: close)
            Button(T("Keyinroq", "Позже", "Not now"), action: close).buttonStyle(.plain).foregroundStyle(.secondary).keyboardShortcut(.cancelAction)
        }
        .padding(26).padding(.top, 6).frame(width: 380)
        .environment(\.layoutDirection, Lang.current.rightToLeft ? .rightToLeft : .leftToRight)
    }
}

final class DonateReminder {
    static let shared = DonateReminder()
    static let shownKey = "donateShownAt", opensKey = "openCount"
    static let interval: TimeInterval = 30 * 24 * 3600
    private var window: NSWindow?

    /// Birinchi ochilishda so'ralmaydi, ikkinchisida bir marta, keyin 30 kunda bir. Soat orqaga surilsa ham osilib qolmaydi.
    static func isDue(opens: Int, last: Date?, now: Date) -> Bool {
        guard let last else { return opens >= 2 }
        return now.timeIntervalSince(last) >= interval || last > now.addingTimeInterval(24 * 3600)
    }
    /// Hisob bo'lmagan eski versiyadan yangilanganlar ilovani kamida bir marta ochgan.
    static func nextCount(_ saved: Int, launchedBefore: Bool) -> Int { max(saved, launchedBefore ? 1 : 0) + 1 }

    func start() {
        opened(after: 5)
        // Ilova haftalab yopilmasligi mumkin, shuning uchun soatda bir marta ham qaraladi.
        let t = Timer(timeInterval: 3600, repeats: true) { _ in self.check() }
        t.tolerance = 600
        RunLoop.main.add(t, forMode: .common)
    }

    /// Foydalanuvchi ilovani ochdi (ishga tushirdi yoki Dock/Spotlight orqali qayta ochdi).
    func opened(after delay: Double) {
        let d = UserDefaults.standard
        d.set(Self.nextCount(d.integer(forKey: Self.opensKey), launchedBefore: d.bool(forKey: "launched")), forKey: Self.opensKey)
        DispatchQueue.main.asyncAfter(deadline: .now() + delay) { self.check() }
    }

    private func check() {
        let c = Controller.shared, d = UserDefaults.standard
        guard Donate.url != nil, c.trusted, !c.isOpen, window == nil, !Welcome.needed,
              Self.isDue(opens: d.integer(forKey: Self.opensKey), last: d.object(forKey: Self.shownKey) as? Date, now: Date()) else { return }
        d.set(Date(), forKey: Self.shownKey)
        show()
    }

    func show() {
        let w = Self.makeWindow { [weak self] in self?.window?.close(); self?.window = nil }
        window = w
        NotificationCenter.default.addObserver(forName: NSWindow.willCloseNotification, object: w, queue: .main) { [weak self] _ in self?.window = nil }
        w.center()
        // Yozayotgan odamning klaviaturasini tortib olmaydi: oyna ko'rinadi, lekin fokus olmaydi.
        w.orderFrontRegardless()
    }

    static func makeWindow(close: @escaping () -> Void) -> NSWindow {
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden; w.title = "PadDeck"
        w.isMovableByWindowBackground = true; w.isReleasedWhenClosed = false; w.level = .floating
        w.collectionBehavior = [.moveToActiveSpace]
        w.contentViewController = NSHostingController(rootView: DonatePrompt(close: close))
        return w
    }
}
