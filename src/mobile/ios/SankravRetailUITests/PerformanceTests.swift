import XCTest

@MainActor
final class PerformanceTests: XCTestCase {
    private func setup() -> XCUIApplication {
        let app = XCUIApplication()
        app.launchArguments = ["-retail.language", "en-IN"]
        return app
    }

    func testLaunchToUsableForm() {
        let app = setup()
        let options = XCTMeasureOptions()
        options.iterationCount = 3
        measure(metrics: [XCTApplicationLaunchMetric(waitUntilResponsive: true)], options: options) {
            app.launch()
            XCTAssertTrue(app.buttons["account_continue"].waitForExistence(timeout: 8))
        }
    }

    func testAppearanceMenuRespondsFromAccountEntry() {
        let app = setup()
        app.launch()
        let menu = app.buttons["preferencesMenu"]
        XCTAssertTrue(menu.waitForExistence(timeout: 8))
        let options = XCTMeasureOptions()
        options.iterationCount = 3
        measure(metrics: [XCTClockMetric()], options: options) {
            menu.tap()
            let done = app.buttons["Done"]
            XCTAssertTrue(done.waitForExistence(timeout: 5))
            done.tap()
            XCTAssertTrue(menu.wait(for: \.isHittable, toEqual: true, timeout: 5))
        }
    }
}
