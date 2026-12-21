import AuthenticationServices
import UIKit

@MainActor
final class AccountBrowser: NSObject, ASWebAuthenticationPresentationContextProviding {
    private var browser: ASWebAuthenticationSession?
    private weak var window: UIWindow?

    func present(_ url: URL, completion: @escaping @MainActor (URL?) -> Void) throws {
        guard let host = url.host,
            let scene = UIApplication.shared.connectedScenes
                .compactMap({ $0 as? UIWindowScene }).first(where: { $0.activationState == .foregroundActive }),
            let window = scene.keyWindow
        else { throw MerchantFailure.unconfigured }
        self.window = window
        let session = ASWebAuthenticationSession(
            url: url,
            callback: .https(host: host, path: "/app-return/ios")
        ) { [weak self] result, _ in
            Task { @MainActor in
                self?.browser = nil
                completion(result)
            }
        }
        session.presentationContextProvider = self
        browser = session
        guard session.start() else {
            browser = nil
            throw MerchantFailure.unconfigured
        }
    }

    func presentationAnchor(for session: ASWebAuthenticationSession) -> ASPresentationAnchor {
        window ?? ASPresentationAnchor()
    }
}
