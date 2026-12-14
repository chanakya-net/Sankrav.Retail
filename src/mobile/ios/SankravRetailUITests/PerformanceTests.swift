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
            XCTAssertTrue(app.textFields["identifier"].waitForExistence(timeout: 8))
        }
    }

    func testTypingToVisibleFeedback() {
        let app = setup()
        app.launch()
        let input = app.textFields["identifier"]
        XCTAssertTrue(input.waitForExistence(timeout: 8))
        input.tap()
        let options = XCTMeasureOptions()
        options.iterationCount = 3
        var expected = ""
        measure(metrics: [XCTClockMetric()], options: options) {
            input.typeText("a")
            expected += "a"
            XCTAssertEqual(input.value as? String, expected)
        }
    }
}
