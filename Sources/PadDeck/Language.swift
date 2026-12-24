import Foundation

enum Lang: String, Codable, CaseIterable, Identifiable {
    case uz, ru, en
    var id: String { rawValue }
    var title: String { switch self { case .uz: "O‘zbekcha"; case .ru: "Русский"; case .en: "English" } }

    /// Interfeysning joriy tili (Controller sozlamadan yangilab turadi).
    static var current = Lang.uz

    /// macOS'dagi tillar ro'yxatidan biz biladigan birinchisi; hech biri bo'lmasa inglizcha.
    static func preferred(_ list: [String] = Locale.preferredLanguages) -> Lang {
        list.lazy.compactMap { Lang(rawValue: String($0.prefix { $0 != "-" && $0 != "_" })) }.first ?? .en
    }
}

/// Uchala tarjima bir joyda turadi, shuning uchun birortasi tushib qolsa kod yig'ilmaydi.
func T(_ uz: String, _ ru: String, _ en: String) -> String {
    switch Lang.current { case .uz: uz; case .ru: ru; case .en: en }
}

/// Qo'llab-quvvatlash sahifasi. Manzil yig'ish paytida beriladi (DONATE_URL), berilmasa bo'lim ko'rinmaydi.
enum Donate {
    static var url: URL? = parse(Bundle.main.object(forInfoDictionaryKey: "PadDeckDonateURL") as? String)
    static func parse(_ s: String?) -> URL? {
        guard let s, let u = URL(string: s), u.scheme == "https", u.host()?.isEmpty == false else { return nil }
        return u
    }
    static func page(amount: Int) -> URL? {
        url?.appending(queryItems: [URLQueryItem(name: "amount", value: String(amount)), URLQueryItem(name: "lang", value: Lang.current.rawValue)])
    }
}
