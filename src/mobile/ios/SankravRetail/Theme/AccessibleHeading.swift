import SwiftUI

// Give fallback scripts room for marks above and below the Latin font's typographic bounds.
struct AccessibleHeading: UIViewRepresentable {
    let key: String

    func makeUIView(context: Context) -> UILabel {
        let label = UILabel()
        label.numberOfLines = 0
        label.lineBreakMode = .byWordWrapping
        label.adjustsFontForContentSizeCategory = true
        label.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        label.setContentCompressionResistancePriority(.required, for: .vertical)
        label.accessibilityTraits.insert(.header)
        return label
    }

    func updateUIView(_ label: UILabel, context: Context) {
        label.accessibilityIdentifier = key
        let font =
            UIFont(name: "PlusJakartaSans-Bold", size: 30)
            ?? UIFont(name: "PlusJakartaSans-Regular", size: 30)
            ?? UIFont.preferredFont(forTextStyle: .title1)
        label.font = UIFontMetrics(forTextStyle: .title1).scaledFont(for: font, compatibleWith: label.traitCollection)
        label.textColor = UIColor(context.environment.brand.ink)
        label.text = context.environment.locale.catalogValue(key)
    }

    func sizeThatFits(_ proposal: ProposedViewSize, uiView: UILabel, context: Context) -> CGSize? {
        guard let width = proposal.width, width.isFinite else { return nil }
        let height = uiView.sizeThatFits(CGSize(width: width, height: .greatestFiniteMagnitude)).height
        return CGSize(width: width, height: ceil(height) + Measure.regular)
    }
}
