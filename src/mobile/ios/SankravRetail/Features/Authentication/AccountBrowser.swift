import AuthenticationServices
import UIKit

enum BrowserPresentation {
    case deferred
    case started
    case refused
}

@MainActor
protocol AccountPresenting {
    func present(_ url: URL, completion: @escaping @MainActor (URL?) -> Void) -> BrowserPresentation
    func cancel()
}

@MainActor
final class AccountBrowser: NSObject, AccountPresenting, ASWebAuthenticationPresentationContextProviding {
    private var browser: ASWebAuthenticationSession?
    private var presentationID: UUID?
    private weak var window: UIWindow?

    func cancel() {
        presentationID = nil
        browser?.cancel()
        browser = nil
    }

    func present(_ url: URL, completion: @escaping @MainActor (URL?) -> Void) -> BrowserPresentation {
        guard let host = url.host else { return .refused }
        guard
            let window = UIApplication.shared.connectedScenes.compactMap({ $0 as? UIWindowScene })
                .first(where: { $0.activationState == .foregroundActive && $0.keyWindow != nil })?
                .keyWindow
        else { return .deferred }
        cancel()
        self.window = window
        let id = UUID()
        presentationID = id
        let session = ASWebAuthenticationSession(
            url: url,
            callback: .https(host: host, path: "/app-return/ios")
        ) { [weak self] result, _ in
            Task { @MainActor in
                guard let self, self.presentationID == id else { return }
                self.presentationID = nil
                self.browser = nil
                completion(result)
            }
        }
        session.presentationContextProvider = self
        browser = session
        guard session.start() else {
            cancel()
            return .refused
        }
        return .started
    }

    func presentationAnchor(for session: ASWebAuthenticationSession) -> ASPresentationAnchor {
        window ?? ASPresentationAnchor()
    }
}
