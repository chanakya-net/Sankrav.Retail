import SwiftUI
import XCTest

@testable import SankravRetail

@MainActor
final class MilestoneSnapshotTests: XCTestCase {
    private enum Stage: String, CaseIterable {
        case shopReview
        case billingLink
        case trialConsent
        case active
        case passwordRecovery
        case shopRecovery

        var keys: [String] {
            switch self {
            case .shopReview:
                ["gst_review", "shop_name", "address", "gst_unregistered", "credit_series", "create_shop"]
            case .billingLink:
                [
                    "billing_create_title", "billing_create_hint", "billing_name", "billing_create",
                    "affiliation_refresh",
                ]
            case .trialConsent:
                ["trial_title", "trial_capabilities", "trial_no_charge", "trial_terms", "trial_accept", "trial_start"]
            case .active:
                [
                    "dashboard_title", "dashboard_subtitle", "dashboard_sales_revenue", "dashboard_invoices",
                    "dashboard_low_stock", "dashboard_latest_sales", "dashboard_attention", "mobile_unavailable",
                ]
            case .passwordRecovery: ["check_inbox", "reset_sent", "browser_handoff", "send_reset", "back_to_login"]
            case .shopRecovery: ["shop_unknown", "refresh"]
            }
        }
    }

    private let sizes = [CGSize(width: 360, height: 780), CGSize(width: 1024, height: 768)]

    func testOnboardingSnapshotsAcrossModesPalettesAndLongestTranslations() async throws {
        var rendered = Set<String>()
        for stage in Stage.allCases {
            let model = try await setup(stage)
            let longest = try longestLanguage(stage)
            for palette in BrandTokens.palettes {
                for dark in [false, true] {
                    let standard = try await capture(model, stage, palette.id, dark, "en-IN", .large)
                    let largest = try await capture(model, stage, palette.id, dark, longest, .accessibility5)
                    rendered.formUnion(standard)
                    rendered.formUnion(largest)
                }
            }
        }
        XCTAssertEqual(rendered.count, Stage.allCases.count * sizes.count * BrandTokens.palettes.count * 4)
    }

    private func setup(_ stage: Stage) async throws -> RetailModel {
        let device = TestDevice()
        let model = RetailModel(session: device.session)
        if stage != .passwordRecovery {
            _ = try await device.authenticated(ownsShop: stage != .shopReview && stage != .shopRecovery)
        }
        switch stage {
        case .shopReview: break
        case .shopRecovery:
            try device.vault.save(
                ShopAttempt(draft: device.draft.payload(), outcome: .uncertain),
                for: .shop(device.user)
            )
            await device.api.add(.dropped)
        case .trialConsent: await device.api.add(.reply(preview(device, reason: nil)))
        case .billingLink:
            let list = device.reply(#"{"accounts":[],"nextCursor":null}"#)
            await device.api.add(.reply(preview(device, reason: "AffiliationRequired")), .reply(list))
        case .active:
            await device.api.add(.reply(preview(device, reason: "AlreadyUsed")))
            try await device.stubWorkspace()
        case .passwordRecovery: break
        }
        model.start()
        try await model.awaitReady()
        switch stage {
        case .shopReview:
            model.shop = device.draft
            model.manualDetails()
            model.shopStep(.review)
            XCTAssertEqual(model.shop.step, .review)
        case .shopRecovery: XCTAssertEqual(model.destination, .uncertain)
        case .billingLink: XCTAssertEqual(model.trial, .affiliation(.accounts([])))
        case .trialConsent:
            guard case .eligible = model.trial else { throw MerchantFailure.invalidResponse }
            XCTAssertFalse(model.consent)
        case .active:
            await model.dashboardTask?.value
            XCTAssertEqual(model.dashboard.overview?.salesCount, 148)
            guard case .active = model.trial else { throw MerchantFailure.invalidResponse }
        case .passwordRecovery:
            model.navigate(.inbox(.reset))
            XCTAssertEqual(model.identity.step, .inbox(.reset))
        }
        return model
    }

    private func capture(
        _ model: RetailModel,
        _ stage: Stage,
        _ palette: String,
        _ dark: Bool,
        _ language: String,
        _ text: DynamicTypeSize
    ) async throws -> Set<String> {
        let screen = HostedScreen(model, locale: language, palette: palette, dark: dark, text: text)
        defer { screen.close() }
        var captured = Set<String>()
        let brightness = dark ? "dark" : "light"
        let scale = text.isAccessibilitySize ? "max" : "standard"
        for size in sizes {
            let name = "\(stage.rawValue)-\(palette)-\(brightness)-\(language)-\(scale)-\(Int(size.width))"
            try await screen.resize(size)
            let first = screen.image()
            XCTAssertEqual(first.size, size)
            XCTAssertGreaterThan(try XCTUnwrap(first.pngData()).count, 4_000, "Blank \(name)")
            if stage == .billingLink {
                let input = try screen.input("billing_name")
                XCTAssertGreaterThanOrEqual(input.bounds.height, Measure.touch)
                XCTAssertEqual(input.accessibilityLabel, Locale(identifier: language).catalogValue("billing_name"))
            }
            keep(first, name)
            captured.insert(name)
            if let last = try await screen.scrollToEnd() {
                XCTAssertFalse(first.pngData() == last.pngData(), "No visible scroll progress in \(name)")
                keep(last, name + "-bottom")
            }
        }
        return captured
    }

    private func keep(_ image: UIImage, _ name: String) {
        let attachment = XCTAttachment(image: image, quality: .original)
        attachment.name = name
        attachment.lifetime = .keepAlways
        add(attachment)
    }

    private func longestLanguage(_ stage: Stage) throws -> String {
        let font = UIFont.preferredFont(forTextStyle: .body)
        let sizes = Languages.supported.map { code in
            let locale = Locale(identifier: code)
            let length = stage.keys.reduce(CGFloat.zero) { total, key in
                let text = locale.catalogValue(key)
                XCTAssertFalse(text.isEmpty || text == key)
                return total + (text as NSString).size(withAttributes: [.font: font]).width
            }
            return (code, length)
        }
        return try XCTUnwrap(sizes.max { $0.1 < $1.1 }?.0)
    }

    private func preview(_ device: TestDevice, reason: String?) -> Response {
        let reasonField = reason.map { "\"\($0)\"" } ?? "null"
        return device.reply(
            """
            {"shopId":"\(device.shop)","eligible":\(reason == nil),"reason":\(reasonField),
            "policy":{"policyId":"\(device.policyID)","policyRevision":2,"termsVersion":"test-v1",
            "memberCap":4,"accountTrialCap":1,"developmentFixture":true},
            "activeMembers":1,"prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
    }
}
