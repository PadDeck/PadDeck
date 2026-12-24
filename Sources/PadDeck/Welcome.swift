import AppKit
import SwiftUI

/// Birinchi ochilishdagi til tanlash oynasi. macOS tili oldindan belgilangan bo'ladi, tanlov darhol ko'rinadi.
struct WelcomeView: View {
    @ObservedObject var c: Controller
    let done: () -> Void

    var body: some View {
        VStack(spacing: 14) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 84, height: 84)
            Text(T("Tilni tanlang", "Выберите язык", "Choose your language")).font(.title2.bold())
            Text(T("Keyin sozlamalardan o‘zgartirsa bo‘ladi.", "Позже можно изменить в настройках.", "You can change this later in Settings.")).foregroundStyle(.secondary)
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 10), count: 3), spacing: 10) {
                ForEach(Lang.allCases) { l in option(l) }
            }
            .environment(\.layoutDirection, .leftToRight) // til almashganda tugmalar joyidan siljimasin
            .padding(.vertical, 6)
            Button(action: done) {
                Text(T("Davom etish", "Продолжить", "Continue")).font(.system(size: 15, weight: .semibold)).foregroundStyle(.white)
                    .frame(maxWidth: .infinity).frame(height: 44).background(Capsule().fill(Color(red: 0.48, green: 0.21, blue: 0.91))).contentShape(Capsule())
            }.buttonStyle(.plain).keyboardShortcut(.defaultAction)
        }
        .multilineTextAlignment(.center)
        .padding(28).padding(.top, 6).frame(width: 480)
    }

    private func option(_ l: Lang) -> some View {
        let on = c.settings.lang == l, shape = RoundedRectangle(cornerRadius: 12, style: .continuous), tint = Color(red: 0.55, green: 0.32, blue: 0.96)
        return Button { c.settings.lang = l } label: {
            Text(l.title).font(.system(size: 14, weight: on ? .semibold : .medium)).lineLimit(1).minimumScaleFactor(0.8)
                .frame(maxWidth: .infinity).frame(height: 42)
                .background(shape.fill(on ? AnyShapeStyle(tint.opacity(0.24)) : AnyShapeStyle(.quaternary.opacity(0.6))))
                .overlay(shape.strokeBorder(on ? tint : .clear, lineWidth: 1.5)).contentShape(shape)
        }.buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
    }
}

final class Welcome: NSObject, NSWindowDelegate {
    static let shared = Welcome()
    static let key = "languageChosen"
    private var window: NSWindow?
    private var after: (() -> Void)?
    static var needed: Bool { !UserDefaults.standard.bool(forKey: key) }

    static func makeWindow(_ done: @escaping () -> Void) -> NSWindow {
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "PadDeck"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true
        w.isReleasedWhenClosed = false; w.isMovableByWindowBackground = true
        w.contentViewController = NSHostingController(rootView: WelcomeView(c: .shared, done: done))
        return w
    }
    func show(then: @escaping () -> Void) {
        after = then
        let w = Self.makeWindow { [weak self] in self?.window?.close() }
        w.delegate = self; window = w
        NSApp.setActivationPolicy(.regular)
        w.center(); w.makeKeyAndOrderFront(nil); NSApp.activate()
    }
    func front() -> Bool { window?.makeKeyAndOrderFront(nil); return window != nil }
    /// Oyna qanday yopilsa ham belgilangan til qabul qilinadi, qayta so'ralmaydi.
    func windowWillClose(_ n: Notification) {
        guard window != nil else { return }
        window = nil
        Controller.shared.settings.save()
        UserDefaults.standard.set(true, forKey: Self.key)
        NSApp.setActivationPolicy(.accessory)
        let f = after; after = nil; f?()
    }
}
