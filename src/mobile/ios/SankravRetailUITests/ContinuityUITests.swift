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

    func testEditingSurvivesPortraitLandscapePortraitAndTheReverse() async throws {
        let app = setup()
        let device = XCUIDevice.shared
        let original: UIDeviceOrientation = device.orientation == .unknown ? .portrait : device.orientation
        defer { device.orientation = original }
        let field = app.textFields["identifier"]
        var expected = ""
        let edits: [(UIDeviceOrientation, String)] = [
            (.portrait, "a"), (.landscapeLeft, "b"), (.portrait, "c"),
            (.landscapeLeft, "d"), (.portrait, "e"), (.landscapeLeft, "f"),
        ]
        for (direction, character) in edits {
            device.orientation = direction
            XCTAssertTrue(field.waitForExistence(timeout: 12))
            if expected.isEmpty {
                field.tap()
            } else {
                try await assertInput(field, matching: expected)
            }
            field.typeText(character)
            expected += character
            try await assertInput(field, matching: expected)
            XCTAssertTrue(app.buttons["login"].exists)
        }
    }

    func testPasswordRecoveryAndRegistrationRetainEntryDuringRotation() async throws {
        let app = setup(language: "kn-IN")
        let device = XCUIDevice.shared
        let original: UIDeviceOrientation = device.orientation == .unknown ? .portrait : device.orientation
        defer { device.orientation = original }
        for flow in ["forgot_password", "signup"] {
            device.orientation = .portrait
            app.buttons[flow].tap()
            let field = app.textFields["email"]
            XCTAssertTrue(field.waitForExistence(timeout: 12))
            field.tap()
            let prior = field.value as? String ?? ""
            field.typeText("xxxx")
            let value = prior + "xxxx"
            try await assertInput(field, matching: value)
            device.orientation = .landscapeRight
            try await assertInput(field, matching: value)
            device.orientation = .portrait
            try await assertInput(field, matching: value)
            let back = app.buttons["back_to_login"]
            XCTAssertTrue(back.wait(for: \.isHittable, toEqual: true, timeout: 5))
            back.tap()
            XCTAssertTrue(app.buttons["login"].waitForExistence(timeout: 5))
        }
    }

    private func assertInput(
        _ field: XCUIElement,
        matching expected: String,
        file: StaticString = #filePath,
        line: UInt = #line
    ) async throws {
        // A cold simulator can spend several seconds on a single accessibility snapshot.
        // Read immediately and retry only the observation, never the keystroke.
        let deadline = ContinuousClock.now.advanced(by: .seconds(15))
        var actual = field.value as? String
        while actual != expected && ContinuousClock.now < deadline {
            try await Task.sleep(for: .milliseconds(100))
            actual = field.value as? String
        }
        XCTAssertEqual(actual, expected, file: file, line: line)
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
