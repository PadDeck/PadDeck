import AppKit
import Security
import SwiftUI

/// GitHub Releases'dan yangilanish. Faqat hozirgi ilova bilan BIR XIL imzodagi yangi versiya o'rnatiladi:
/// repo yoki tarmoq buzilsa ham begona dastur Universal kirish ruxsatiga ega bo'lib qolmaydi.
final class Updater: ObservableObject {
    static let shared = Updater()
    static let repo = "PadDeck/PadDeck"
    static let asset = "PadDeck.zip"
    static let maxBytes = 200_000_000

    struct Release: Equatable { var version: String; var zip: URL; var page: URL }
    enum State: Equatable { case idle, checking, upToDate, available(Release), working(Release), failed(String, Release?) }
    enum Failure: Error, Equatable { case network, unpack, signature, notNewer, location }

    @Published fileprivate(set) var state = State.idle
    private var timer: Timer?

    static var current: String { Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0" }

    func start() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 8) { self.check(quiet: true) }
        let t = Timer(timeInterval: 24 * 3600, repeats: true) { _ in self.check(quiet: true) }
        t.tolerance = 3600
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    var available: Release? { if case .available(let r) = state { return r }; return nil }

    func check(quiet: Bool) {
        switch state { case .checking, .working: return; default: break }
        let before = state
        if !quiet { state = .checking }
        Task { @MainActor in
            do {
                if let r = try await Self.latest(), Self.isNewer(r.version, than: Self.current) { state = .available(r) } else { state = .upToDate }
            } catch { state = quiet ? before : .failed(Self.text(.network), nil) }
        }
    }

    func install(_ r: Release) {
        state = .working(r)
        Task { @MainActor in
            do {
                try await Self.downloadAndInstall(r, over: Bundle.main.bundleURL)
                Self.relaunch(Bundle.main.bundleURL)
            } catch { state = .failed(Self.text(error as? Failure ?? .network), r) }
        }
    }

    // MARK: Qadamlar

    static func latest() async throws -> Release? {
        var q = URLRequest(url: URL(string: "https://api.github.com/repos/\(repo)/releases/latest")!, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        q.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        q.setValue("PadDeck", forHTTPHeaderField: "User-Agent")
        let (d, resp) = try await URLSession.shared.data(for: q)
        let code = (resp as? HTTPURLResponse)?.statusCode ?? 0
        if code == 404 { return nil } // hali birorta reliz yo'q
        guard code == 200 else { throw Failure.network }
        return parse(d)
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
        guard sameSignature(new, as: app) else { throw Failure.signature }
        // Imzodan KEYIN o'qiladi: Info.plist imzo bilan himoyalangan.
        let info = NSDictionary(contentsOf: new.appending(path: "Contents/Info.plist"))
        guard let v = info?["CFBundleShortVersionString"] as? String, isNewer(v, than: current) else { throw Failure.notNewer }
        do { _ = try fm.replaceItemAt(app, withItemAt: new) } catch { throw Failure.location }
    }

    /// Yangi fayl butunmi va eski ilovaning imzo talabiga (identifikator + sertifikat) javob beradimi.
    static func sameSignature(_ new: URL, as old: URL) -> Bool {
        var a: SecStaticCode?, b: SecStaticCode?, req: SecRequirement?
        guard SecStaticCodeCreateWithPath(old as CFURL, [], &a) == errSecSuccess, let a,
              SecCodeCopyDesignatedRequirement(a, [], &req) == errSecSuccess, let req,
              SecStaticCodeCreateWithPath(new as CFURL, [], &b) == errSecSuccess, let b else { return false }
        let flags = SecCSFlags(rawValue: kSecCSCheckAllArchitectures | kSecCSStrictValidate | kSecCSCheckNestedCode)
        return SecStaticCodeCheckValidity(b, flags, req) == errSecSuccess
    }

    /// Eski jarayon tugashini kutib, yangisini ochadi.
    static func relaunch(_ app: URL) {
        let p = Process()
        p.executableURL = URL(filePath: "/bin/sh")
        p.arguments = ["-c", "while kill -0 \"$1\" 2>/dev/null; do sleep 0.2; done; exec /usr/bin/open \"$2\"", "sh", String(getpid()), app.path]
        try? p.run()
        NSApp.terminate(nil)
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

/// Chap ustunning pastidagi versiya va yangilanish.
struct UpdateBadge: View {
    @ObservedObject var u: Updater
    var body: some View {
        VStack(alignment: .leading, spacing: 7) {
            switch u.state {
            case .available(let r):
                Text(T("Yangi versiya: {0}", "Новая версия: {0}", "New version: {0}", r.version)).font(.callout.weight(.semibold))
                action(T("Yangilash", "Обновить", "Update"), "arrow.down.circle.fill") { u.install(r) }
            case .working:
                HStack(spacing: 8) { ProgressView().controlSize(.small); Text(T("Yangilanmoqda…", "Обновление…", "Updating…")).font(.callout) }
            case .failed(let why, let r):
                Text(why).font(.caption).foregroundStyle(.orange).fixedSize(horizontal: false, vertical: true)
                if let r { link(T("GitHub’dan yuklash", "Скачать с GitHub", "Get it from GitHub")) { NSWorkspace.shared.open(r.page) } }
                else { link(T("Qayta tekshirish", "Проверить снова", "Try again")) { u.check(quiet: false) } }
            case .checking:
                HStack(spacing: 8) { ProgressView().controlSize(.small); Text(T("Tekshirilmoqda…", "Проверка…", "Checking…")).font(.caption) }
            case .idle, .upToDate:
                HStack(spacing: 9) {
                    Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 54, height: 54)
                    Text("PadDeck \(Updater.current)").font(.callout.weight(.medium))
                }.padding(.leading, -6)
                if u.state == .upToDate { Label(T("Eng yangi versiya", "Последняя версия", "Up to date"), systemImage: "checkmark.circle.fill").font(.caption).foregroundStyle(.green) }
                link(T("Yangilanishni tekshirish", "Проверить обновления", "Check for updates")) { u.check(quiet: false) }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 14).padding(.vertical, 12)
    }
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
    /// Faqat rasm sinovi uchun.
    static func preview(_ s: Updater.State) -> Updater { let u = Updater(); u.set(s); return u }
}
extension Updater { fileprivate func set(_ s: State) { state = s } }
