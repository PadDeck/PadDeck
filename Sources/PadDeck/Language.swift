import Foundation

enum Lang: String, Codable, CaseIterable, Identifiable {
    case uz, ru, en, tr, kk, es, de, fr, pt, it, zh, ja, ko, ar, hi
    var id: String { rawValue }
    var title: String {
        switch self {
        case .uz: "O‘zbekcha"; case .ru: "Русский"; case .en: "English"; case .tr: "Türkçe"; case .kk: "Қазақша"
        case .es: "Español"; case .de: "Deutsch"; case .fr: "Français"; case .pt: "Português"; case .it: "Italiano"
        case .zh: "简体中文"; case .ja: "日本語"; case .ko: "한국어"; case .ar: "العربية"; case .hi: "हिन्दी"
        }
    }
    var rightToLeft: Bool { self == .ar }

    /// Interfeysning joriy tili (Controller sozlamadan yangilab turadi).
    static var current = Lang.uz

    /// macOS'dagi tillar ro'yxatidan biz biladigan birinchisi; hech biri bo'lmasa inglizcha.
    static func preferred(_ list: [String] = Locale.preferredLanguages) -> Lang {
        list.lazy.compactMap { Lang(rawValue: String($0.prefix { $0 != "-" && $0 != "_" })) }.first ?? .en
    }
}

/// Uch asosiy til kodning o'zida, qolganlari `Translations.swift` da (kaliti — inglizcha matn; yo'q bo'lsa inglizcha chiqadi).
/// Matndagi {0}, {1} o'rniga `args` qo'yiladi.
func T(_ uz: String, _ ru: String, _ en: String, _ args: String...) -> String {
    let s = switch Lang.current { case .uz: uz; case .ru: ru; case .en: en; default: Translations.table[Lang.current]?[en] ?? en }
    return args.enumerated().reduce(s) { $0.replacingOccurrences(of: "{\($1.offset)}", with: $1.element) }
}

/// Qo'llab-quvvatlash sahifasi. Manzil yig'ish paytida beriladi (DONATE_URL), berilmasa bo'lim ko'rinmaydi.
enum Donate {
    static var url: URL? = parse(Bundle.main.object(forInfoDictionaryKey: "PadDeckDonateURL") as? String)
    static func parse(_ s: String?) -> URL? {
        guard let s, let u = URL(string: s), u.scheme == "https", u.host()?.isEmpty == false else { return nil }
        return u
    }
    static func page(amount: Int) -> URL? {
        url?.appending(queryItems: [URLQueryItem(name: "amount", value: String(amount)), URLQueryItem(name: "lang", value: [.uz, .ru].contains(Lang.current) ? Lang.current.rawValue : "en")])
    }
}
