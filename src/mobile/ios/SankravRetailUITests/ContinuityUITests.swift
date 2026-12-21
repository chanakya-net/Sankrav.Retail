import UIKit
import XCTest

@MainActor
final class ContinuityUITests: XCTestCase {
    private func setup(language: String = "en-IN") -> XCUIApplication {
        continueAfterFailure = false
        let application = XCUIApplication()
        application.launchArguments = ["-retail.language", language, "-retail.appearance", "light"]
        let device = XCUIDevice.shared
        let original: UIDeviceOrientation = device.orientation == .unknown ? .portrait : device.orientation
        addTeardownBlock { @MainActor in device.orientation = original }
        device.orientation = .portrait
        application.launch()
        XCTAssertTrue(application.buttons["account_continue"].waitForExistence(timeout: 12))
        return application
    }

    func testOnlyAccountActionSurvivesRotation() {
        let app = setup(language: "kn-IN")
        for direction in [UIDeviceOrientation.landscapeLeft, .portrait, .landscapeRight, .portrait] {
            rotate(app, to: direction)
            XCTAssertTrue(app.buttons["account_continue"].waitForExistence(timeout: 12))
            XCTAssertEqual(app.secureTextFields.count, 0)
            XCTAssertEqual(app.textFields.count, 0)
        }
    }

    private func rotate(_ app: XCUIApplication, to direction: UIDeviceOrientation) {
        XCUIDevice.shared.orientation = direction
        let landscape = direction.isLandscape
        let window = app.windows.firstMatch
        let rotated = NSPredicate { element, _ in
            guard let frame = (element as? XCUIElement)?.frame, !frame.isEmpty else { return false }
            return landscape ? frame.width > frame.height : frame.height > frame.width
        }
        let ready = XCTNSPredicateExpectation(predicate: rotated, object: window)
        XCTAssertEqual(XCTWaiter.wait(for: [ready], timeout: 15), .completed)
    }

    func testLocalizedControlsHaveIndependentHitAreasAndReadableText() throws {
        let app = setup(language: "ml-IN")
        let buttons = ["account_continue", "preferencesMenu"].map { app.buttons[$0] }
        XCTAssertTrue(buttons[0].label.contains("Sankrav Account"))
        for element in buttons {
            XCTAssertTrue(element.exists)
            XCTAssertGreaterThanOrEqual(element.frame.width, 44)
            XCTAssertGreaterThanOrEqual(element.frame.height, 44)
            XCTAssertFalse(element.label.isEmpty)
        }
        for (first, second) in zip(buttons, buttons.dropFirst()) {
            XCTAssertFalse(first.frame.intersects(second.frame))
        }
        try app.performAccessibilityAudit(for: [.textClipped, .hitRegion, .sufficientElementDescription])
        let capture = XCTAttachment(screenshot: app.screenshot())
        capture.name = "Login • Malayalam"
        capture.lifetime = .keepAlways
        add(capture)
    }
}
