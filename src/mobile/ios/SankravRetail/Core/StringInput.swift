import Foundation

extension String {
    var trimmed: String { trimmingCharacters(in: .whitespacesAndNewlines) }
    var nonempty: String? { trimmed.isEmpty ? nil : trimmed }
}

extension Locale {
    static var retailDisplay: Locale {
        Locale(identifier: UserDefaults.standard.string(forKey: "retail.language") ?? Languages.preferred)
    }

    func catalogValue(_ key: String) -> String {
        if #available(iOS 18.4, *) {
            return Bundle.main.localizedString(forKey: key, value: nil, table: nil, localizations: [language])
        }
        let id = identifier.replacingOccurrences(of: "_", with: "-")
        let path = Bundle.main.url(forResource: id, withExtension: "lproj")
        let catalog = path.flatMap { Bundle(url: $0) } ?? .main
        return catalog.localizedString(forKey: key, value: nil, table: nil)
    }
}
