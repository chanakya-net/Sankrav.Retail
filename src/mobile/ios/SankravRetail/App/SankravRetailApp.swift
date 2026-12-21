import Combine
import SwiftUI

@main
struct SankravRetailApp: App {
    @State private var model: RetailModel
    @Environment(\.scenePhase) private var phase
    @AppStorage("retail.appearance") private var appearance = Brightness.system
    @AppStorage("retail.palette") private var palette = "ib-default"
    @AppStorage("retail.language") private var language = Languages.preferred

    init() {
        let bundle = Bundle.main
        let version = bundle.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
        let device = UIDevice.current
        let agent = "Sankrav Retail/\(version) (\(device.model); \(device.systemName) \(device.systemVersion))"
        let transport = MerchantHTTP(
            origin: bundle.object(forInfoDictionaryKey: "MerchantAPIURL") as? String,
            userAgent: agent
        )
        let vault = KeychainVault(bundleID: bundle.bundleIdentifier ?? "com.sankrav.retail")
        let session = MerchantSession(transport: transport, vault: vault)
        _model = State(initialValue: RetailModel(session: session))
    }

    var body: some Scene {
        WindowGroup {
            RetailRootView(appearance: $appearance, palette: $palette, language: $language)
                .environment(model)
                .environment(\.locale, Locale(identifier: language))
                .modifier(MerchantStyle(palette: palette))
                .preferredColorScheme(appearance.scheme)
                .privacySensitive()
                .onOpenURL { model.returned($0) }
                .onContinueUserActivity(NSUserActivityTypeBrowsingWeb) { activity in
                    if let url = activity.webpageURL { model.returned(url) }
                }
                .onChange(of: phase, initial: true) { _, next in model.changeActivity(active: next == .active) }
                .onReceive(NotificationCenter.default.publisher(for: UIWindow.didBecomeKeyNotification)) { _ in
                    model.resumeBrowser()
                }
                .task {
                    await Task.yield()
                    model.start()
                }
        }
    }
}

enum Languages {
    static let supported = ["bn-IN", "en-IN", "gu-IN", "hi-IN", "kn-IN", "ml-IN", "mr-IN", "ta-IN", "te-IN"]

    static var preferred: String {
        for preference in Locale.preferredLanguages {
            guard let language = Locale(identifier: preference).language.languageCode?.identifier else { continue }
            if let match = supported.first(where: { String($0.prefix(2)) == language }) { return match }
        }
        return "en-IN"
    }
}

enum Brightness: String, CaseIterable {
    case system
    case light
    case dark

    var scheme: ColorScheme? {
        switch self {
        case .system: nil
        case .dark: .dark
        case .light: .light
        }
    }
}
