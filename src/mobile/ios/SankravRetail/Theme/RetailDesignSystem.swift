import SwiftUI

enum ColumnSplit: Sendable {
    case equal
    case nameLegal
    case addressTriple
    case contactPair
    case trialColumns
    case mainAside

    var weights: [CGFloat] {
        switch self {
        case .equal: [1, 1]
        case .nameLegal: [0.56, 0.44]
        case .addressTriple: [0.42, 0.34, 0.24]
        case .contactPair: [0.54, 0.46]
        case .trialColumns: [0.58, 0.42]
        case .mainAside: [0.64, 0.36]
        }
    }
}

// Custom Layout preserves child view identity (and UITextField first-responder state) across resizes.
struct AdaptiveColumns: Layout {
    let weights: [CGFloat]
    let spacing: CGFloat
    let minExpandedWidth: CGFloat
    let isAccessibilitySize: Bool

    init(
        weights: [CGFloat] = ColumnSplit.equal.weights,
        spacing: CGFloat = Measure.regular,
        minExpandedWidth: CGFloat = Measure.adaptiveColumnMinWidth,
        isAccessibilitySize: Bool = false
    ) {
        self.weights = weights
        self.spacing = spacing
        self.minExpandedWidth = minExpandedWidth
        self.isAccessibilitySize = isAccessibilitySize
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard !subviews.isEmpty else { return .zero }
        let width = proposal.width ?? .infinity
        let columns = columnCount(for: width, itemCount: subviews.count)
        guard columns > 1 else {
            return stackedSize(proposal: proposal, subviews: subviews)
        }
        let colWidths = columnWidths(totalWidth: width, columns: columns)
        var totalHeight: CGFloat = 0
        var rowCount = 0
        var index = 0
        while index < subviews.count {
            var rowHeight: CGFloat = 0
            for column in 0..<columns where index + column < subviews.count {
                let measured = subviews[index + column]
                    .sizeThatFits(
                        ProposedViewSize(width: colWidths[column], height: nil)
                    )
                rowHeight = max(rowHeight, measured.height)
            }
            totalHeight += rowHeight
            rowCount += 1
            index += columns
        }
        if rowCount > 1 { totalHeight += spacing * CGFloat(rowCount - 1) }
        return CGSize(width: width, height: totalHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        guard !subviews.isEmpty else { return }
        let columns = columnCount(for: bounds.width, itemCount: subviews.count)
        guard columns > 1 else {
            placeStacked(in: bounds, subviews: subviews)
            return
        }
        let colWidths = columnWidths(totalWidth: bounds.width, columns: columns)
        var yOffset = bounds.minY
        var index = 0
        while index < subviews.count {
            var rowHeight: CGFloat = 0
            var xOffset = bounds.minX
            for column in 0..<columns where index + column < subviews.count {
                let cellProposal = ProposedViewSize(width: colWidths[column], height: nil)
                let measured = subviews[index + column].sizeThatFits(cellProposal)
                subviews[index + column]
                    .place(
                        at: CGPoint(x: xOffset, y: yOffset),
                        anchor: .topLeading,
                        proposal: cellProposal
                    )
                rowHeight = max(rowHeight, measured.height)
                xOffset += colWidths[column] + spacing
            }
            yOffset += rowHeight + spacing
            index += columns
        }
    }

    private func columnCount(for width: CGFloat, itemCount: Int) -> Int {
        guard !isAccessibilitySize, width.isFinite, width >= minExpandedWidth,
            weights.count > 1, itemCount > 1
        else { return 1 }
        return weights.count
    }

    private func columnWidths(totalWidth: CGFloat, columns: Int) -> [CGFloat] {
        let usable = max(0, totalWidth - spacing * CGFloat(columns - 1))
        let slice = Array(weights.prefix(columns))
        let weightSum = slice.reduce(CGFloat.zero, +)
        guard weightSum > 0 else {
            return Array(repeating: usable / CGFloat(columns), count: columns)
        }
        return slice.map { usable * ($0 / weightSum) }
    }

    private func stackedSize(proposal: ProposedViewSize, subviews: Subviews) -> CGSize {
        var maxWidth: CGFloat = 0
        var totalHeight: CGFloat = 0
        for subview in subviews {
            let measured = subview.sizeThatFits(ProposedViewSize(width: proposal.width, height: nil))
            maxWidth = max(maxWidth, measured.width)
            totalHeight += measured.height
        }
        if subviews.count > 1 { totalHeight += spacing * CGFloat(subviews.count - 1) }
        return CGSize(width: proposal.width ?? maxWidth, height: totalHeight)
    }

    private func placeStacked(in bounds: CGRect, subviews: Subviews) {
        var yOffset = bounds.minY
        let cellProposal = ProposedViewSize(width: bounds.width, height: nil)
        for subview in subviews {
            let measured = subview.sizeThatFits(cellProposal)
            subview.place(at: CGPoint(x: bounds.minX, y: yOffset), anchor: .topLeading, proposal: cellProposal)
            yOffset += measured.height + spacing
        }
    }
}

struct AdaptiveRow<Content: View>: View {
    @Environment(\.dynamicTypeSize) private var textSize
    let split: ColumnSplit
    var spacing: CGFloat = Measure.regular
    var minExpandedWidth: CGFloat = Measure.adaptiveColumnMinWidth
    @ViewBuilder let content: () -> Content

    var body: some View {
        AdaptiveColumns(
            weights: split.weights,
            spacing: spacing,
            minExpandedWidth: minExpandedWidth,
            isAccessibilitySize: textSize.isAccessibilitySize
        ) {
            content()
        }
    }
}

struct SectionDivider: View {
    @Environment(\.brand) private var brand

    var body: some View {
        Rectangle()
            .fill(brand.border)
            .frame(height: Measure.hairline)
            .accessibilityHidden(true)
    }
}

struct GroupedSection<Content: View>: View {
    @Environment(\.brand) private var brand
    var header: String?
    var spacing: CGFloat = Measure.regular
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            if let header {
                Text(LocalizedStringKey(header))
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.horizontal, Measure.micro)
            }
            VStack(alignment: .leading, spacing: spacing) {
                content()
            }
            .padding(Measure.cardPadding)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(brand.surface, in: .rect(cornerRadius: Measure.sectionRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.sectionRadius)
                    .stroke(brand.border, lineWidth: Measure.hairline)
            }
        }
    }
}

struct GroupedRows<Content: View>: View {
    @Environment(\.brand) private var brand
    var header: String?
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            if let header {
                Text(LocalizedStringKey(header))
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.horizontal, Measure.micro)
            }
            VStack(alignment: .leading, spacing: 0) {
                Group(subviews: content()) { subviews in
                    ForEach(Array(subviews.enumerated()), id: \.offset) { index, subview in
                        if index > 0 {
                            SectionDivider()
                        }
                        subview
                            .padding(.vertical, Measure.small)
                            .padding(.horizontal, Measure.regular)
                    }
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(brand.surface, in: .rect(cornerRadius: Measure.sectionRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.sectionRadius)
                    .stroke(brand.border, lineWidth: Measure.hairline)
            }
        }
    }
}

struct HighlightCard<Content: View>: View {
    @Environment(\.brand) private var brand
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            content()
        }
        .padding(Measure.cardPadding)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.primarySoft, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.primaryBorder, lineWidth: Measure.hairline)
        }
    }
}

struct ShopMonogram: View {
    @Environment(\.brand) private var brand
    let name: String

    private var initial: String {
        name.trimmed.first.map { String($0).uppercased() } ?? ""
    }

    var body: some View {
        Text(verbatim: initial)
            .font(TypeScale.headline)
            .foregroundStyle(brand.primaryInk)
            .frame(width: Measure.monogramSize, height: Measure.monogramSize)
            .background(brand.primarySoft, in: .rect(cornerRadius: Measure.fieldRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.fieldRadius)
                    .stroke(brand.primaryBorder, lineWidth: Measure.hairline)
            }
            .accessibilityHidden(true)
    }
}

struct StepItem: Identifiable {
    let id: Int
    let key: String
    let completed: Bool
    let active: Bool
    let enabled: Bool
    let select: () -> Void
}

struct StepStrip: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let items: [StepItem]

    var body: some View {
        if textSize.isAccessibilitySize {
            VStack(alignment: .leading, spacing: Measure.compact) {
                ForEach(items) { item in
                    stepPill(item, expanded: true)
                }
            }
        } else {
            ScrollViewReader { proxy in
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: Measure.compact) {
                        ForEach(items) { item in
                            stepPill(item, expanded: false)
                                .id(item.id)
                        }
                    }
                }
                .onAppear {
                    if let active = items.first(where: \.active) {
                        proxy.scrollTo(active.id, anchor: .center)
                    }
                }
                .onChange(of: items.first(where: \.active)?.id) { _, next in
                    if let next {
                        proxy.scrollTo(next, anchor: .center)
                    }
                }
            }
        }
    }

    private func stepPill(_ item: StepItem, expanded: Bool) -> some View {
        Button(action: item.select) {
            HStack(spacing: Measure.compact) {
                stepBadge(item)
                Text(LocalizedStringKey(item.key))
                    .font(item.active ? TypeScale.footnote.bold() : TypeScale.footnote)
                    .foregroundStyle(labelColor(item))
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: !expanded, vertical: true)
                if expanded {
                    Spacer(minLength: 0)
                }
            }
            .padding(.horizontal, Measure.medium)
            .padding(.vertical, Measure.compact)
            .frame(minHeight: Measure.touch)
            .frame(maxWidth: expanded ? .infinity : nil, alignment: .leading)
            .background(pillBackground(item), in: .rect(cornerRadius: Measure.controlRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.controlRadius)
                    .stroke(pillBorder(item), lineWidth: Measure.hairline)
            }
            .contentShape(Rectangle())
        }
        .disabled(!item.enabled)
        .accessibilityAddTraits(item.active ? .isSelected : [])
    }

    @ViewBuilder private func stepBadge(_ item: StepItem) -> some View {
        if item.completed {
            Image(systemName: "checkmark.circle.fill")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.success)
                .accessibilityHidden(true)
        } else {
            Text(item.id + 1, format: .number)
                .font(TypeScale.footnote)
                .foregroundStyle(item.active ? brand.primaryFg : brand.muted)
                .frame(width: Measure.stepBadgeSize, height: Measure.stepBadgeSize)
                .background(item.active ? brand.primary : brand.surface3, in: Circle())
                .accessibilityHidden(true)
        }
    }

    private func labelColor(_ item: StepItem) -> Color {
        if item.active { return brand.primaryInk }
        return item.completed ? brand.ink : brand.muted
    }

    private func pillBackground(_ item: StepItem) -> Color {
        if item.active { return brand.primarySoft }
        return item.completed ? brand.surface : brand.surface2
    }

    private func pillBorder(_ item: StepItem) -> Color {
        item.active ? brand.primaryBorder : brand.border
    }
}

struct WrappingChipLayout: Layout {
    var spacing: CGFloat = Measure.small

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let maxWidth = proposal.width ?? .infinity
        var currentX: CGFloat = 0
        var currentY: CGFloat = 0
        var rowHeight: CGFloat = 0
        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if currentX > 0 && currentX + size.width > maxWidth {
                currentX = 0
                currentY += rowHeight + spacing
                rowHeight = 0
            }
            rowHeight = max(rowHeight, size.height)
            currentX += size.width + spacing
        }
        return CGSize(width: proposal.width ?? currentX, height: currentY + rowHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        var currentX = bounds.minX
        var currentY = bounds.minY
        var rowHeight: CGFloat = 0
        for subview in subviews {
            let size = subview.sizeThatFits(.unspecified)
            if currentX > bounds.minX && currentX + size.width > bounds.maxX {
                currentX = bounds.minX
                currentY += rowHeight + spacing
                rowHeight = 0
            }
            subview.place(
                at: CGPoint(x: currentX, y: currentY),
                anchor: .topLeading,
                proposal: ProposedViewSize(size)
            )
            rowHeight = max(rowHeight, size.height)
            currentX += size.width + spacing
        }
    }
}
