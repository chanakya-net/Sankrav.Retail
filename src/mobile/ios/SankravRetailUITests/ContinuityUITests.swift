import UIKit
import XCTest

@MainActor
final class ContinuityUITests: XCTestCase {
    private func setup(language: String = "en-IN") -> XCUIApplication {
        continueAfterFailure = false
        let application = XCUIApplication()
        application.launchArguments = ["-retail.language", language, "-retail.appearance", "light"]
        application.launch()
        XCTAssertTrue(application.textFields["identifier"].waitForExistence(timeout: 12))
        return application
    }

    func testEditingSurvivesPortraitLandscapePortraitAndTheReverse() {
        let app = setup()
        let device = XCUIDevice.shared
        let original: UIDeviceOrientation = device.orientation == .unknown ? .portrait : device.orientation
        defer { device.orientation = original }
        let field = app.textFields["identifier"]
        var expected = ""
        for direction: UIDeviceOrientation in [
            .portrait, .landscapeLeft, .portrait, .landscapeLeft, .portrait, .landscapeLeft,
        ] {
            device.orientation = direction
            XCTAssertTrue(field.waitForExistence(timeout: 5))
            field.tap()
            field.typeText("a")
            expected += "a"
            waitForInput(field, matching: expected)
            XCTAssertTrue(app.buttons["login"].exists)
        }
    }

    func testPasswordRecoveryAndRegistrationRetainEntryDuringRotation() {
        let app = setup(language: "kn-IN")
        let device = XCUIDevice.shared
        let original: UIDeviceOrientation = device.orientation == .unknown ? .portrait : device.orientation
        defer { device.orientation = original }
        for flow in ["forgot_password", "signup"] {
            device.orientation = .portrait
            app.buttons[flow].tap()
            let field = app.textFields["email"]
            XCTAssertTrue(field.waitForExistence(timeout: 5))
            field.tap()
            let prior = field.value as? String ?? ""
            field.typeText("xxxx")
            let value = prior + "xxxx"
            waitForInput(field, matching: value)
            device.orientation = .landscapeRight
            XCTAssertEqual(field.value as? String, value)
            device.orientation = .portrait
            XCTAssertEqual(field.value as? String, value)
            let back = app.buttons["back_to_login"]
            XCTAssertTrue(back.wait(for: \.isHittable, toEqual: true, timeout: 5))
            back.tap()
            XCTAssertTrue(app.buttons["login"].waitForExistence(timeout: 5))
        }
    }

    private func waitForInput(_ field: XCUIElement, matching expected: String) {
        let recorded = NSPredicate(format: "value == %@", expected)
        let condition = XCTNSPredicateExpectation(predicate: recorded, object: field)
        wait(for: [condition], timeout: 5)
        XCTAssertEqual(field.value as? String, expected)
    }

    func testLocalizedControlsHaveIndependentHitAreasAndReadableText() throws {
        let app = setup(language: "ml-IN")
        let fields = [app.textFields["identifier"], app.secureTextFields["password"]]
        XCTAssertTrue(app.staticTexts["login_title"].label.contains("ലോഗിൻ"))
        XCTAssertTrue(fields[0].label.contains("ഇമെയിൽ"))
        let buttons = ["login", "forgot_password", "signup", "preferencesMenu"].map { app.buttons[$0] }
        for element in fields + buttons {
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
