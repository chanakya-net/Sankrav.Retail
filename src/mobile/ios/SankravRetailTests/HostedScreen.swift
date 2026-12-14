import SwiftUI
import XCTest

@testable import SankravRetail

@MainActor
final class HostedScreen {
    let model: RetailModel
    private let controller: UIHostingController<AnyView>
    private var window: UIWindow?

    init(
        _ model: RetailModel,
        locale: String = "en-IN",
        palette: String = "ib-default",
        dark: Bool = false,
        text: DynamicTypeSize = .large,
        gallery: Bool = false
    ) {
        self.model = model
        let root = RetailRootView(
            appearance: .constant(.system),
            palette: .constant(palette),
            language: .constant(locale)
        )
        let screen = Group {
            if gallery { ControlGalleryView() } else { root }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .dynamicTypeSize(text)
        .environment(model)
        .environment(\.locale, Locale(identifier: locale))
        .modifier(MerchantStyle(palette: palette))
        .environment(\.colorScheme, dark ? .dark : .light)
        .environment(\.scenePhase, .active)
        controller = UIHostingController(rootView: AnyView(screen))
        attach()
    }

    init(subscription model: RetailModel) {
        self.model = model
        let screen = GeometryReader { geometry in
            SubscriptionView(
                state: model.subscription,
                isOwner: true,
                wideBody: geometry.size.width >= Measure.twoPaneMin,
                onRefresh: model.refreshSubscription,
                onToggleDetails: model.toggleSubscriptionDetails
            )
        }
        .environment(\.locale, Locale(identifier: "kn-IN"))
        .modifier(MerchantStyle(palette: "ib-default"))
        controller = UIHostingController(rootView: AnyView(screen))
        attach()
    }

    func verticalContentHeight() throws -> CGFloat {
        try XCTUnwrap(scrollViews(controller.view).map(\.contentSize.height).max())
    }

    private func attach() {
        controller.loadViewIfNeeded()
        if let scene = UIApplication.shared.connectedScenes.compactMap({ $0 as? UIWindowScene }).first {
            let container = UIViewController()
            let window = UIWindow(windowScene: scene)
            window.windowLevel = UIWindow.Level(rawValue: UIWindow.Level.normal.rawValue - 1)
            window.rootViewController = container
            container.addChild(controller)
            container.view.addSubview(controller.view)
            controller.didMove(toParent: container)
            window.isHidden = false
            self.window = window
        }
    }

    func resize(_ size: CGSize) async throws {
        controller.view.frame = CGRect(origin: .zero, size: size)
        controller.view.setNeedsLayout()
        controller.view.layoutIfNeeded()
        try await Task.sleep(for: .milliseconds(25))
        controller.view.layoutIfNeeded()
    }

    func input(_ key: String) throws -> UITextField {
        let field = fields(controller.view).first { $0.accessibilityIdentifier == key }
        return try XCTUnwrap(
            field,
            "Missing \(key) control. Found \(fields(controller.view).count) native text fields."
        )
    }

    func awaitReady() async throws {
        let timeout = ContinuousClock.now.advanced(by: .seconds(45))
        while model.busy || model.destination == .startup {
            guard ContinuousClock.now < timeout else { throw MerchantFailure.offline }
            try await Task.sleep(for: .milliseconds(15))
        }
    }

    func close() {
        window?.isHidden = true
        window = nil
    }

    func image() -> UIImage {
        let bounds = controller.view.bounds
        let format = UIGraphicsImageRendererFormat()
        format.scale = 1
        return UIGraphicsImageRenderer(bounds: bounds, format: format)
            .image { context in
                controller.view.layer.render(in: context.cgContext)
            }
    }

    func scrollToEnd() async throws -> UIImage? {
        let views = scrollViews(controller.view)
        guard let scroll = views.max(by: { $0.contentSize.height < $1.contentSize.height }) else { return nil }
        let end = scroll.contentSize.height - scroll.bounds.height + scroll.adjustedContentInset.bottom
        guard end > 1 else { return nil }
        let start = scroll.contentOffset
        scroll.setContentOffset(CGPoint(x: start.x, y: end), animated: false)
        try await Task.sleep(for: .milliseconds(25))
        controller.view.layoutIfNeeded()
        XCTAssertEqual(scroll.contentOffset.y, end, accuracy: 1)
        let final = image()
        scroll.setContentOffset(start, animated: false)
        return final
    }

    private func scrollViews(_ view: UIView) -> [UIScrollView] {
        if let scroll = view as? UIScrollView { return [scroll] }
        return view.subviews.flatMap { scrollViews($0) }
    }

    private func fields(_ view: UIView) -> [UITextField] {
        if let field = view as? UITextField { return [field] }
        return view.subviews.flatMap { fields($0) }
    }
}
