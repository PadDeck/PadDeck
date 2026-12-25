import AppKit
import Security
import SwiftUI

/// GitHub Releases'dan yangilanish. Faqat RASMIY imzodagi yangi versiya o'rnatiladi:
/// repo yoki tarmoq buzilsa ham begona dastur Universal kirish ruxsatiga ega bo'lib qolmaydi.
///
/// Oddiy yangilanish Mac bo'sh turganda jimgina o'rnatiladi. Relizning update.json faylida `minimum: X` bo'lsa, X dan eski
/// versiyalar uchun u majburiy: rasmiy nusxa darhol yangilanadi, koddan yig'ilgani esa yangilanmaguncha to'xtab turadi.
final class Updater: ObservableObject {
    static let shared = Updater()
    static let repo = "PadDeck/PadDeck"
    static let asset = "PadDeck.zip"
    static let maxBytes = 200_000_000

    struct Release: Equatable {
        var version: String; var zip: URL; var page: URL
        /// Shundan eski versiyalar ishlashda davom etmaydi.
        var minimum: String? = nil
        /// Relizning o'zidan katta talab hech qachon bajarilmaydi, shuning uchun hisobga olinmaydi.
        func required(for current: String) -> Bool {
            guard let minimum else { return false }
            return isNewer(minimum, than: current) && !isNewer(minimum, than: version)
        }
    }
    enum State: Equatable { case idle, checking, upToDate, available(Release), working(Release), failed(String, Release?) }
    enum Failure: Error, Equatable { case network, unpack, signature, notNewer, location }

    @Published fileprivate(set) var state = State.idle
    /// Majburiy yangilanish kutilmoqda: panel ochilmaydi.
    @Published private(set) var blocked = false { didSet { if blocked != oldValue { Controller.shared.refresh(); if !blocked { RequiredUpdate.shared.hide() } } } }
    private var timers: [Timer] = []
    /// Shu versiya avtomatik o'rnatilmadi: keyingi tekshiruvgacha qayta urinilmaydi.
    private var skipped: String?

    /// Sinovda almashtiriladi.
    var fetch: () async throws -> Release? = Updater.latest
    var idle: () -> Double = { CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: CGEventType(rawValue: ~0)!) }
    var restart: (URL, Bool) -> Void = Updater.relaunch
    var official = Updater.isOfficial(Bundle.main.bundleURL)
    static let quietAfter = 60.0

    static var current: String { Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0" }

    func start() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 8) { self.check(quiet: true) }
        for (every, f) in [(6 * 3600.0, { self.check(quiet: true) }), (60.0, { self.tick() })] as [(Double, () -> Void)] {
            let t = Timer(timeInterval: every, repeats: true) { _ in f() }
            t.tolerance = every / 6
            RunLoop.main.add(t, forMode: .common)
            timers.append(t)
        }
    }

    /// Kutayotgan yoki o'rnatilayotgan yangi versiya.
    var pending: Release? { switch state { case .available(let r), .working(let r), .failed(_, let r?): r; default: nil } }
    var available: Release? { if case .available(let r) = state { return r }; return nil }

    func check(quiet: Bool) {
        switch state { case .checking, .working: return; default: break }
        let before = state
        if !quiet { state = .checking }
        Task { @MainActor in
            do {
                let r = try await fetch()
                skipped = nil
                if let r, Self.isNewer(r.version, than: Self.current) {
                    state = .available(r)
                    if !official, r.required(for: Self.current) { block() }
                    else if !r.required(for: Self.current) { blocked = false }
                    tick()
                } else { state = .upToDate; blocked = false }
            } catch { state = quiet ? before : .failed(Self.text(.network), nil) }
        }
    }

    /// Har daqiqada: kutayotgan yangilanishni o'zi o'rnatish mumkinmi.
    func tick() {
        guard official, let r = available, r.version != skipped, !Controller.shared.isOpen else { return }
        if r.required(for: Self.current) { install(r, auto: true) }
        else if Controller.shared.settings.autoUpdate, !Self.windowOpen, idle() >= Self.quietAfter { install(r, auto: true) }
    }
    static var windowOpen: Bool { NSApp.windows.contains { $0.isVisible && $0.styleMask.contains(.titled) } }

    func install(_ r: Release, auto: Bool = false) {
        if case .working = state { return }
        state = .working(r)
        let must = r.required(for: Self.current), app = Bundle.main.bundleURL
        Task { @MainActor in
            do {
                try await Self.downloadAndInstall(r, over: app)
                // Avtomatik yangilanish ishni bo'lmaydi: panel yoki sozlamalar yopilishini kutadi.
                while auto, Controller.shared.isOpen || (!must && Self.windowOpen) { try? await Task.sleep(for: .seconds(1)) }
                // Koddan yig'ilgan nusxaga berilgan ruxsat yangi imzoga o'tmaydi va ro'yxatda yoqilgandek ko'rinib qoladi.
                if !official { Self.forgetAccess() }
                restart(app, auto)
            } catch {
                let f = error as? Failure ?? .network
                guard auto else { state = .failed(Self.text(f), r); return }
                state = .available(r)
                // Majburiy bo'lsa, tarmoq uzilishida keyingi daqiqada yana urinadi. Relizning o'zi buzuq bo'lsa, hech kim to'xtab qolmaydi.
                if !must || f != .network { skipped = r.version }
                if must, f == .location { state = .failed(Self.text(f), r); block() }
            }
        }
    }
    private func block() { blocked = true; RequiredUpdate.shared.show() }

    // MARK: Qadamlar

    /// Relizdagi `update.json` o'qiladi: GitHub API bitta IP'ga soatiga 60 so'rov beradi, umumiy IP'li provayderda u tez tugaydi.
    static func latest() async throws -> Release? {
        if let d = try await get("https://github.com/\(repo)/releases/latest/download/update.json") { return manifest(d) }
        // Bu fayl yo'q eski reliz.
        return try await get("https://api.github.com/repos/\(repo)/releases/latest").flatMap(parse)
    }
    /// 404 bo'lsa nil.
    private static func get(_ url: String) async throws -> Data? {
        var q = URLRequest(url: URL(string: url)!, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        q.setValue("PadDeck", forHTTPHeaderField: "User-Agent")
        let (d, resp) = try await URLSession.shared.data(for: q)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        if code == 404 { return nil }
        guard code == 200 else { throw Failure.network }
        return d
    }

    static func manifest(_ d: Data) -> Release? {
        struct M: Decodable { var version: String; var minimum: String? }
        guard let m = try? JSONDecoder().decode(M.self, from: d), numbers(m.version) != nil else { return nil }
        let base = "https://github.com/\(repo)/releases"
        return Release(version: m.version, zip: URL(string: "\(base)/download/v\(m.version)/\(asset)")!, page: URL(string: "\(base)/tag/v\(m.version)")!, minimum: m.minimum)
    }
    static func parse(_ d: Data) -> Release? {
        struct A: Decodable { var name: String; var browser_download_url: URL }
        struct R: Decodable { var tag_name: String; var html_url: URL; var draft: Bool?; var prerelease: Bool?; var assets: [A] }
        guard let r = try? JSONDecoder().decode(R.self, from: d), r.draft != true, r.prerelease != true,
              let a = r.assets.first(where: { $0.name == asset }), a.browser_download_url.scheme == "https", a.browser_download_url.host() == "github.com" else { return nil }
        let v = r.tag_name.hasPrefix("v") ? String(r.tag_name.dropFirst()) : r.tag_name
        return numbers(v) == nil ? nil : Release(version: v, zip: a.browser_download_url, page: r.html_url)
    }

    static func numbers(_ v: String) -> [Int]? {
        let p = v.split(separator: ".", omittingEmptySubsequences: false).map { Int($0) }
        return p.isEmpty || p.contains(where: { $0 == nil || $0! < 0 }) ? nil : p.map { $0! }
    }
    static func isNewer(_ a: String, than b: String) -> Bool {
        guard var x = numbers(a), var y = numbers(b) else { return false }
        while x.count < y.count { x.append(0) }
        while y.count < x.count { y.append(0) }
        return y.lexicographicallyPrecedes(x)
    }

    static func downloadAndInstall(_ r: Release, over app: URL) async throws {
        let (file, resp) = try await URLSession.shared.download(from: r.zip)
        defer { try? FileManager.default.removeItem(at: file) }
        let size = (try? file.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0
        guard (resp as? HTTPURLResponse)?.statusCode == 200, size > 0, size < maxBytes else { throw Failure.network }
        try await Task.detached { try install(zip: file, over: app, current: current) }.value
    }

    static func install(zip: URL, over app: URL, current: String) throws {
        let fm = FileManager.default
        // Karantindagi nusxa vaqtinchalik joydan ishlaydi — uni almashtirib bo'lmaydi.
        guard !app.path.contains("/AppTranslocation/"), fm.isWritableFile(atPath: app.deletingLastPathComponent().path) else { throw Failure.location }
        guard let work = try? fm.url(for: .itemReplacementDirectory, in: .userDomainMask, appropriateFor: app, create: true) else { throw Failure.location }
        defer { try? fm.removeItem(at: work) }
        let p = Process()
        p.executableURL = URL(filePath: "/usr/bin/ditto"); p.arguments = ["-x", "-k", zip.path, work.path]
        p.standardError = FileHandle.nullDevice
        try? p.run(); p.waitUntilExit()
        let new = work.appending(path: "PadDeck.app")
        guard p.terminationStatus == 0, fm.fileExists(atPath: new.path) else { throw Failure.unpack }
        guard isOfficial(new) else { throw Failure.signature }
        // Imzodan KEYIN o'qiladi: Info.plist imzo bilan himoyalangan.
        let info = NSDictionary(contentsOf: new.appending(path: "Contents/Info.plist"))
        guard let v = info?["CFBundleShortVersionString"] as? String, isNewer(v, than: current) else { throw Failure.notNewer }
        do { _ = try fm.replaceItemAt(app, withItemAt: new) } catch { throw Failure.location }
    }

    /// Fayl butun va rasmiy sertifikat bilan imzolanganmi (scripts/build.sh dagi "PadDeck Local Signing").
    static func isOfficial(_ app: URL) -> Bool {
        var code: SecStaticCode?, req: SecRequirement?
        let rule = "identifier \"uz.paddeck.app\" and certificate leaf = H\"5cfdf8e3c024928d33d63f5e45df3edd6fb3d955\""
        guard SecRequirementCreateWithString(rule as CFString, [], &req) == errSecSuccess, let req,
              SecStaticCodeCreateWithPath(app as CFURL, [], &code) == errSecSuccess, let code else { return false }
        let flags = SecCSFlags(rawValue: kSecCSCheckAllArchitectures | kSecCSStrictValidate | kSecCSCheckNestedCode)
        return SecStaticCodeCheckValidity(code, flags, req) == errSecSuccess
    }

    /// Eski jarayon tugashini kutib, yangisini ochadi. Avtomatik yangilanganda fokusni olmaydi.
    static func relaunch(_ app: URL, background: Bool) {
        let p = Process()
        p.executableURL = URL(filePath: "/bin/sh")
        p.arguments = ["-c", "while kill -0 \"$1\" 2>/dev/null; do sleep 0.2; done; exec /usr/bin/open $3 \"$2\"", "sh", String(getpid()), app.path, background ? "-g" : ""]
        try? p.run()
        NSApp.terminate(nil)
    }
    private static func forgetAccess() {
        let p = Process()
        p.executableURL = URL(filePath: "/usr/bin/tccutil"); p.arguments = ["reset", "Accessibility", "uz.paddeck.app"]
        p.standardOutput = FileHandle.nullDevice; p.standardError = FileHandle.nullDevice
        try? p.run(); p.waitUntilExit()
    }

    static func text(_ f: Failure) -> String {
        switch f {
        case .network: T("Internetga ulanib bo‘lmadi", "Нет связи с сервером", "Couldn’t connect")
        case .unpack: T("Yuklangan fayl buzuq", "Загруженный файл повреждён", "The download is damaged")
        case .signature: T("Imzo mos kelmadi, o‘rnatilmadi", "Подпись не совпала, не установлено", "Signature mismatch, not installed")
        case .notNewer: T("Bu versiya yangi emas", "Эта версия не новее", "That version isn’t newer")
        case .location: T("PadDeck’ni Applications papkasiga ko‘chiring", "Переместите PadDeck в «Программы»", "Move PadDeck to Applications")
        }
    }
}

/// Chap ustunning pastidagi logo va versiya. Bosilsa, yonidan versiya oynasi ochiladi.
struct UpdateBadge: View {
    @ObservedObject var u: Updater
    /// `@State` makrosi Xcode'siz yig'ilmaydi.
    private final class Mark: ObservableObject { @Published var open = false; @Published var hover = false }
    @StateObject private var mark = Mark()
    var body: some View {
        let shape = RoundedRectangle(cornerRadius: 12, style: .continuous)
        Button { mark.open.toggle() } label: {
            HStack(spacing: 9) {
                Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 54, height: 54)
                VStack(alignment: .leading, spacing: 2) {
                    Text("PadDeck \(Updater.current)").font(.callout.weight(.medium))
                    if let r = u.pending { Text(T("Yangi versiya: {0}", "Новая версия: {0}", "New version: {0}", r.version)).font(.caption).foregroundStyle(.blue) }
                }
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 6).padding(.vertical, 4)
            .background(shape.fill(.quaternary.opacity(mark.hover || mark.open ? 0.7 : 0))).contentShape(shape)
        }
        .buttonStyle(.plain).onHover { mark.hover = $0 }
        .popover(isPresented: $mark.open, arrowEdge: .trailing) { VersionInfo(u: u) }
        .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 8).padding(.vertical, 8)
    }
    static var sourceNote: String {
        T("Bu nusxa koddan yig‘ilgan. O‘rniga rasmiy versiya o‘rnatiladi, keyin Universal kirish ruxsatini qayta yoqasiz.", "Эта копия собрана из исходников. Её заменит официальная версия, после чего нужно снова включить «Универсальный доступ».", "This copy was built from source. The official version replaces it, then Accessibility has to be turned on again.")
    }
    /// Faqat rasm sinovi uchun.
    static func preview(_ s: Updater.State) -> Updater { let u = Updater(); u.set(s); return u }
}
/// Versiya haqida ma'lumot va yangilanishni tekshirish.
struct VersionInfo: View {
    @ObservedObject var u: Updater
    var body: some View {
        VStack(spacing: 12) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 72, height: 72)
            VStack(spacing: 3) {
                Text("PadDeck").font(.title2.bold())
                Text(T("Versiya {0}", "Версия {0}", "Version {0}", Updater.current)).foregroundStyle(.secondary)
            }
            status.frame(maxWidth: .infinity)
            link(T("Nima yangiliklar bor", "Что нового", "What’s new")) { NSWorkspace.shared.open(u.pending?.page ?? URL(string: "https://github.com/\(Updater.repo)/releases")!) }
        }
        .multilineTextAlignment(.center).padding(20).frame(width: 270)
        .environment(\.layoutDirection, Lang.current.rightToLeft ? .rightToLeft : .leftToRight)
    }
    @ViewBuilder private var status: some View {
        switch u.state {
        case .available(let r):
            VStack(spacing: 8) {
                Text(T("Yangi versiya: {0}", "Новая версия: {0}", "New version: {0}", r.version)).font(.callout.weight(.semibold))
                action(T("Yangilash", "Обновить", "Update"), "arrow.down.circle.fill") { u.install(r) }
                if !u.official { Text(UpdateBadge.sourceNote).font(.caption).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true) }
            }
        case .working: busy(T("Yangilanmoqda…", "Обновление…", "Updating…"))
        case .checking: busy(T("Tekshirilmoqda…", "Проверка…", "Checking…"))
        case .failed(let why, let r):
            VStack(spacing: 8) {
                Text(why).font(.callout).foregroundStyle(.orange).fixedSize(horizontal: false, vertical: true)
                if let r { link(T("GitHub’dan yuklash", "Скачать с GitHub", "Get it from GitHub")) { NSWorkspace.shared.open(r.page) } }
                else { check(T("Qayta tekshirish", "Проверить снова", "Try again")) }
            }
        case .idle, .upToDate:
            VStack(spacing: 8) {
                if u.state == .upToDate { Label(T("Eng yangi versiya", "Последняя версия", "Up to date"), systemImage: "checkmark.circle.fill").font(.callout).foregroundStyle(.green) }
                check(T("Yangilanishni tekshirish", "Проверить обновления", "Check for updates"))
            }
        }
    }
    private func busy(_ t: String) -> some View { HStack(spacing: 8) { ProgressView().controlSize(.small); Text(t).font(.callout) }.frame(height: 32) }
    private func check(_ t: String) -> some View { action(t, "arrow.clockwise") { u.check(quiet: false) } }
    private func action(_ t: String, _ icon: String, _ f: @escaping () -> Void) -> some View {
        // Tizim uslubi faol bo'lmagan oynada tugmani o'chirilgandek ko'rsatadi, shuning uchun rang o'zimizniki.
        Button(action: f) {
            Label(t, systemImage: icon).font(.callout.weight(.semibold)).foregroundStyle(.white)
                .frame(maxWidth: .infinity).frame(height: 32).background(Capsule().fill(Color.blue)).contentShape(Capsule())
        }.buttonStyle(.plain)
    }
    private func link(_ t: String, _ f: @escaping () -> Void) -> some View {
        Button(t, action: f).buttonStyle(.plain).font(.caption).foregroundStyle(.tint)
    }
}
extension Updater { fileprivate func set(_ s: State) { state = s } }

/// Majburiy yangilanish oynasi: faqat ilova o'zini yangilay olmaganda chiqadi (koddan yig'ilgan yoki Applications'da bo'lmagan nusxa).
struct RequiredUpdateView: View {
    @ObservedObject var u: Updater
    var body: some View {
        VStack(spacing: 14) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 76, height: 76)
            Text(T("Yangilash kerak", "Нужно обновить", "Update required")).font(.title2.bold())
            switch u.state {
            case .available(let r), .failed(_, let r?):
                Text(T("PadDeck ishlashda davom etishi uchun {0} versiyasini o‘rnating.", "Чтобы PadDeck продолжил работать, установите версию {0}.", "Install version {0} to keep using PadDeck.", r.version))
                if !u.official { Text(UpdateBadge.sourceNote).font(.callout).foregroundStyle(.secondary) }
                if case .failed(let why, _) = u.state { Text(why).font(.callout).foregroundStyle(.orange) }
                Button { u.install(r) } label: {
                    Text(T("Yangilash", "Обновить", "Update")).font(.system(size: 15, weight: .semibold)).foregroundStyle(.white)
                        .frame(maxWidth: .infinity).frame(height: 44).background(Capsule().fill(Color.blue)).contentShape(Capsule())
                }.buttonStyle(.plain).keyboardShortcut(.defaultAction)
                Button(T("GitHub’dan yuklash", "Скачать с GitHub", "Get it from GitHub")) { NSWorkspace.shared.open(r.page) }.buttonStyle(.plain).foregroundStyle(.tint)
            default:
                ProgressView().controlSize(.small)
                Text(T("Yangilanmoqda…", "Обновление…", "Updating…")).foregroundStyle(.secondary)
            }
        }
        .multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
        .padding(28).padding(.top, 6).frame(width: 400)
        .environment(\.layoutDirection, Lang.current.rightToLeft ? .rightToLeft : .leftToRight)
    }
}

final class RequiredUpdate {
    static let shared = RequiredUpdate()
    private var window: NSWindow?
    static func makeWindow(_ u: Updater) -> NSWindow {
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        w.title = "PadDeck"; w.titleVisibility = .hidden; w.titlebarAppearsTransparent = true
        w.isReleasedWhenClosed = false; w.isMovableByWindowBackground = true; w.level = .floating
        w.collectionBehavior = [.moveToActiveSpace]
        w.contentViewController = NSHostingController(rootView: RequiredUpdateView(u: u))
        return w
    }
    /// Yozayotgan odamning klaviaturasini tortib olmaydi.
    func show(front: Bool = false) {
        if window == nil { window = Self.makeWindow(.shared); window?.center() }
        if front { window?.makeKeyAndOrderFront(nil); NSApp.activate() } else { window?.orderFrontRegardless() }
    }
    func hide() { window?.orderOut(nil) }
}
