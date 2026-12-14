import SwiftUI
import XCTest

@testable import SankravRetail

@MainActor
final class SnapshotTests: XCTestCase {
    private let compact = CGSize(width: 360, height: 780)
    private let expanded = CGSize(width: 1024, height: 768)

    private func setup() async throws -> RetailModel {
        let device = TestDevice()
        let model = RetailModel(session: device.session)
        model.start()
        while model.busy { await Task.yield() }
        XCTAssertEqual(model.destination, .identity)
        return model
    }

    func testPaletteAndBrightnessGalleryAndLoginSnapshots() async throws {
        let model = try await setup()
        var seen = Set<String>()
        for palette in BrandTokens.palettes {
            for dark in [false, true] {
                let colors = BrandTokens.resolve(palette: palette.id, dark: dark)
                let label = palette.id + (dark ? "-dark" : "-light")
                XCTAssertTrue(seen.insert(label).inserted)
                let screen = HostedScreen(model, palette: palette.id, dark: dark)
                defer { screen.close() }
                for size in [compact, expanded] {
                    try await screen.resize(size)
                    let input = try screen.input("identifier")
                    XCTAssertEqual(input.textColor, UIColor(colors.ink))
                    XCTAssertGreaterThanOrEqual(input.bounds.height, Measure.touch)
                    try save(screen.image(), name: "login-\(label)-\(Int(size.width))", size: size)
                }
                let gallery = HostedScreen(model, palette: palette.id, dark: dark, gallery: true)
                defer { gallery.close() }
                for width in [compact.width, expanded.width] {
                    let size = CGSize(width: width, height: 1040)
                    try await gallery.resize(size)
                    try save(gallery.image(), name: "gallery-\(label)-\(Int(width))", size: size)
                }
            }
        }
        XCTAssertEqual(seen.count, BrandTokens.palettes.count * 2)
    }

    func testLocalizedLoginWithLargestTextAtBothWidths() async throws {
        let model = try await setup()
        let languages = Languages.supported
        XCTAssertEqual(languages.count, 9)
        for language in languages {
            let screen = HostedScreen(model, locale: language, text: .accessibility5)
            defer { screen.close() }
            let expected = Locale(identifier: language).catalogValue("identifier")
            XCTAssertNotEqual(expected, "identifier")
            for size in [compact, expanded] {
                try await screen.resize(size)
                let input = try screen.input("identifier")
                XCTAssertEqual(input.accessibilityLabel, expected)
                XCTAssertGreaterThanOrEqual(input.bounds.height, Measure.touch)
                try save(screen.image(), name: "login-max-\(language)-\(Int(size.width))", size: size)
            }
        }
    }

    private func save(_ image: UIImage, name: String, size: CGSize) throws {
        XCTAssertEqual(image.size, size)
        let bytes = try XCTUnwrap(image.pngData())
        XCTAssertGreaterThan(bytes.count, 4_000, "Blank render \(name)")
        let snapshot = XCTAttachment(image: image, quality: .original)
        snapshot.name = name
        snapshot.lifetime = .keepAlways
        add(snapshot)
    }
}
