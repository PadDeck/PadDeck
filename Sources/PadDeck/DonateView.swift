import AppKit
import SwiftUI

/// Tanlangan summa. Oylik oyna va sozlamadagi bo'lim bir xil tanlovdan foydalanadi.
final class DonateChoice: ObservableObject {
    static let amounts = [10_000, 100_000, 500_000]
    static let minimum = 1_000, maximum = 100_000_000
    @Published var preset: Int? = amounts[0]
    @Published var custom = ""

    /// To'lanadigan summa; "Boshqa summa" noto'g'ri bo'lsa nil.
    var amount: Int? {
        if let preset { return preset }
        guard let n = Self.parse(custom), (Self.minimum...Self.maximum).contains(n) else { return nil }
        return n
    }
    /// "25 000", "25000 so'm" kabi yozuvlardan faqat raqamlar olinadi.
    static func parse(_ s: String) -> Int? { Int(s.filter { $0.isASCII && $0.isNumber }.prefix(12)) }
    static func format(_ n: Int) -> String {
        var out = ""
        for (i, ch) in String(n).reversed().enumerated() { if i > 0, i % 3 == 0 { out.append("\u{00A0}") }; out.append(ch) }
        return String(out.reversed())
    }
}

struct DonatePicker: View {
    @ObservedObject var choice: DonateChoice
    var onPay: () -> Void = {}

    var body: some View {
        VStack(spacing: 12) {
            HStack(spacing: 8) { ForEach(DonateChoice.amounts, id: \.self) { n in option(DonateChoice.format(n), selected: choice.preset == n) { choice.preset = n } } }
            option(T("Boshqa summa", "Другая сумма", "Other amount"), selected: choice.preset == nil) { choice.preset = nil }
            if choice.preset == nil {
                HStack {
                    TextField("", text: Binding(get: { choice.custom }, set: { v in choice.custom = DonateChoice.parse(v).map(DonateChoice.format) ?? "" }), prompt: Text(DonateChoice.format(50_000)))
                        .labelsHidden().textFieldStyle(.roundedBorder).multilineTextAlignment(.trailing).font(.title3.monospacedDigit())
                        .onSubmit(pay)
                    Text(T("so‘m", "сум", "UZS")).foregroundStyle(.secondary)
                }
                if !choice.custom.isEmpty, choice.amount == nil {
                    Text(T("Eng kam summa — 1 000 so‘m", "Минимальная сумма — 1 000 сум", "The minimum is 1,000 UZS")).font(.caption).foregroundStyle(.orange)
                }
            }
            Button(action: pay) {
                Label(choice.amount.map { T("{0} so‘m donat qilish", "Поддержать на {0} сум", "Donate {0} UZS", DonateChoice.format($0)) }
                      ?? T("Summani yozing", "Введите сумму", "Enter an amount"), systemImage: "heart.fill")
                    .font(.system(size: 15, weight: .semibold)).foregroundStyle(.white)
                    .frame(maxWidth: .infinity).frame(height: 44)
                    // Tizim uslubi faol bo'lmagan oynada tugmani o'chirilgandek xira qiladi, shuning uchun rang o'zimizniki.
                    .background(Capsule().fill(Color(red: 0.93, green: 0.20, blue: 0.42)))
                    .opacity(choice.amount == nil ? 0.4 : 1).contentShape(Capsule())
            }
            .buttonStyle(.plain).disabled(choice.amount == nil)
            Text(T("To‘lov brauzerda, Click yoki Payme orqali o‘tadi.", "Оплата в браузере через Click или Payme.", "Payment opens in your browser via Click or Payme."))
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private func option(_ title: String, selected: Bool, _ tap: @escaping () -> Void) -> some View {
        let shape = RoundedRectangle(cornerRadius: 12, style: .continuous)
        return Button(action: tap) {
            Text(title).font(.system(size: 15, weight: .semibold)).monospacedDigit().lineLimit(1)
                .frame(maxWidth: .infinity).frame(height: 42)
                .background(shape.fill(selected ? AnyShapeStyle(.pink.opacity(0.22)) : AnyShapeStyle(.quaternary.opacity(0.6))))
                .overlay(shape.strokeBorder(selected ? AnyShapeStyle(.pink) : AnyShapeStyle(.clear), lineWidth: 1.5))
                .contentShape(shape)
        }
        .buttonStyle(.plain).accessibilityAddTraits(selected ? .isSelected : [])
    }

    private func pay() {
        guard let n = choice.amount, let u = Donate.page(amount: n) else { return }
        NSWorkspace.shared.open(u)
        onPay()
    }
}

/// Oyda bir marta chiqadigan kichik oyna.
struct DonatePrompt: View {
    @ObservedObject var choice: DonateChoice
    let close: () -> Void
    var body: some View {
        VStack(spacing: 14) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 68, height: 68)
            Text(T("PadDeck sizga yoqdimi?", "Нравится PadDeck?", "Enjoying PadDeck?")).font(.title2.bold())
            Text(T("Ilova bepul. Rivojlanishiga yordam bermoqchi bo‘lsangiz, istalgan summada qo‘llab-quvvatlang.",
                   "Приложение бесплатное. Если хотите помочь его развитию, поддержите любой суммой.",
                   "The app is free. If you’d like to help it grow, support it with any amount."))
                .multilineTextAlignment(.center).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            DonatePicker(choice: choice, onPay: close)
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

    static func makeWindow(choice: DonateChoice = DonateChoice(), close: @escaping () -> Void) -> NSWindow {
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        w.titlebarAppearsTransparent = true; w.titleVisibility = .hidden; w.title = "PadDeck"
        w.isMovableByWindowBackground = true; w.isReleasedWhenClosed = false; w.level = .floating
        w.collectionBehavior = [.moveToActiveSpace]
        w.contentViewController = NSHostingController(rootView: DonatePrompt(choice: choice, close: close))
        return w
    }
}
