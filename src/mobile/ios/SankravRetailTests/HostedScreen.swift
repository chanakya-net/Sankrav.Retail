import SwiftUI
import XCTest

@testable import SankravRetail

@MainActor
final class HostedScreen {
    private final class Container: UIViewController {
        private(set) var appeared = false

        override func viewDidAppear(_ animated: Bool) {
            super.viewDidAppear(animated)
            appeared = true
        }
    }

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
            let container = Container()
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
        // The first hosted test can start before UIKit connects the app's scene.
        let deadline = ContinuousClock.now.advanced(by: .seconds(15))
        while (window?.rootViewController as? Container)?.appeared != true {
            guard ContinuousClock.now < deadline else { throw TestTimeout.windowAppearance }
            if window == nil { attach() }
            try await Task.sleep(for: .milliseconds(10))
        }
        await commitLayout {
            controller.view.frame = CGRect(origin: .zero, size: size)
            controller.view.setNeedsLayout()
        }
        XCTAssertEqual(controller.view.bounds.size, size)
    }

    private func commitLayout(_ update: () -> Void) async {
        UIView.performWithoutAnimation {
            update()
            controller.view.layoutIfNeeded()
        }
        // Let SwiftUI publish layout changes, then force the resulting UIKit layout before sampling.
        await withCheckedContinuation { completion in
            DispatchQueue.main.async { completion.resume() }
        }
        controller.view.layoutIfNeeded()
    }

    func input(_ key: String) throws -> UITextField {
        let field = fields(controller.view).first { $0.accessibilityIdentifier == key }
        return try XCTUnwrap(
            field,
            "Missing \(key) control. Found \(fields(controller.view).count) native text fields."
        )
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
        await commitLayout {
            scroll.setContentOffset(CGPoint(x: start.x, y: end), animated: false)
        }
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

extension RetailModel {
    func awaitReady() async throws {
        let deadline = ContinuousClock.now.advanced(by: .seconds(45))
        while busy || destination == .startup {
            guard ContinuousClock.now < deadline else { throw TestTimeout.modelReady }
            try await Task.sleep(for: .milliseconds(15))
        }
    }
}
