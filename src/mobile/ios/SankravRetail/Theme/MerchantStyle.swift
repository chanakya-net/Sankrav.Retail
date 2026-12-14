import SwiftUI

extension EnvironmentValues {
    @Entry var brand = BrandTokens.resolve(palette: "ib-default", dark: false)
    @Entry var isExpandedLayout = false
}

enum Measure {
    static let none: CGFloat = 0
    static let micro: CGFloat = 4
    static let compact: CGFloat = 6
    static let small: CGFloat = 10
    static let medium: CGFloat = 12
    static let regular: CGFloat = 16
    static let cardPadding: CGFloat = 18
    static let section: CGFloat = 24
    static let wide: CGFloat = 32
    static let touch: CGFloat = 44
    static let action: CGFloat = 50
    static let formWidth: CGFloat = 500
    static let wideFormWidth: CGFloat = 820
    static let navigationWidth: CGFloat = 272
    static let sidebarWidth: CGFloat = 240
    static let sidebarRatio: CGFloat = 0.25
    static let adaptiveColumnMinWidth: CGFloat = 520
    static let hairline: CGFloat = 1
    static let focusStroke: CGFloat = 1.5
    static let expandedWidth: CGFloat = 780
    static let paneMinimum: CGFloat = 320
    static let expandedHeight: CGFloat = 390
    static let brandSize: CGFloat = 32
    static let sidebarMarkSize: CGFloat = 44
    static let markSize: CGFloat = 72
    static let monogramSize: CGFloat = 40
    static let stepBadgeSize: CGFloat = 22
    static let sectionRadius = BrandTokens.radiusLg
    static let controlRadius: CGFloat = 12
    static let fieldRadius = BrandTokens.radiusMd
    static let pillRadius = BrandTokens.radiusSm
}

enum TypeScale {
    static let largeTitle = Font.custom("PlusJakartaSans-Regular", size: 34, relativeTo: .largeTitle).bold()
    static let display = Font.custom("PlusJakartaSans-Regular", size: 34, relativeTo: .largeTitle).bold()
    static let title = Font.custom("PlusJakartaSans-Regular", size: 28, relativeTo: .title).bold()
    static let heading = Font.custom("PlusJakartaSans-Regular", size: 28, relativeTo: .title).bold()
    static let title3 = Font.custom("PlusJakartaSans-Regular", size: 20, relativeTo: .title3).bold()
    static let brand = Font.custom("PlusJakartaSans-Regular", size: 20, relativeTo: .title3).bold()
    static let headline = Font.custom("IBMPlexSans-Regular", size: 17, relativeTo: .headline).weight(.semibold)
    static let action = Font.custom("IBMPlexSans-Regular", size: 17, relativeTo: .headline).weight(.semibold)
    static let body = Font.custom("IBMPlexSans-Regular", size: 17, relativeTo: .body)
    static let subheadline = Font.custom("IBMPlexSans-Regular", size: 15, relativeTo: .subheadline).weight(.medium)
    static let label = Font.custom("IBMPlexSans-Regular", size: 15, relativeTo: .subheadline).weight(.medium)
    static let footnote = Font.custom("IBMPlexSans-Regular", size: 13, relativeTo: .footnote).weight(.medium)
}

struct NoticeAppearance: Sendable {
    let symbol: String
    let icon: Color
    let text: Color
    let background: Color
    let border: Color
}

enum NoticeTone: Sendable {
    case success
    case attention
    case error
    case information
}

extension WebColors {
    func notice(_ tone: NoticeTone) -> NoticeAppearance {
        switch tone {
        case .success:
            NoticeAppearance(
                symbol: "checkmark.circle.fill",
                icon: success,
                text: successFg,
                background: successBg,
                border: successBorder
            )
        case .attention:
            NoticeAppearance(
                symbol: "exclamationmark.triangle.fill",
                icon: warn,
                text: warnFg,
                background: warnBg,
                border: warnBorder
            )
        case .error:
            NoticeAppearance(
                symbol: "exclamationmark.circle.fill",
                icon: danger,
                text: dangerFg,
                background: dangerBg,
                border: dangerBorder
            )
        case .information:
            NoticeAppearance(
                symbol: "info.circle.fill",
                icon: info,
                text: infoFg,
                background: infoBg,
                border: infoBorder
            )
        }
    }
}

struct MerchantStyle: ViewModifier {
    @Environment(\.colorScheme) private var scheme
    let palette: String

    func body(content: Content) -> some View {
        let brand = BrandTokens.resolve(palette: palette, dark: scheme == .dark)
        content
            .environment(\.brand, brand)
            .font(TypeScale.body)
            .foregroundStyle(brand.ink)
            .tint(brand.primary)
            .background(brand.bg.ignoresSafeArea())
    }
}

struct CallToActionStyle: ButtonStyle {
    @Environment(\.brand) private var brand
    @Environment(\.isEnabled) private var enabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(TypeScale.headline)
            .multilineTextAlignment(.center)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, Measure.small)
            .padding(.horizontal, Measure.regular)
            .frame(minHeight: Measure.action)
            .frame(maxWidth: .infinity)
            .foregroundStyle(enabled ? brand.primaryFg : brand.muted)
            .background(fill(pressed: configuration.isPressed), in: .rect(cornerRadius: Measure.controlRadius))
            .opacity(configuration.isPressed && enabled ? 0.92 : 1)
            .contentShape(Rectangle())
    }

    private func fill(pressed: Bool) -> Color {
        guard enabled else { return brand.surface3 }
        return pressed ? brand.primaryActive : brand.primary
    }
}

struct SecondaryActionStyle: ButtonStyle {
    @Environment(\.brand) private var brand
    @Environment(\.isEnabled) private var enabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(TypeScale.headline)
            .multilineTextAlignment(.center)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, Measure.small)
            .padding(.horizontal, Measure.regular)
            .frame(minHeight: Measure.action)
            .frame(maxWidth: .infinity)
            .foregroundStyle(enabled ? brand.primaryInk : brand.muted)
            .background(fill(pressed: configuration.isPressed), in: .rect(cornerRadius: Measure.controlRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.controlRadius)
                    .stroke(enabled ? brand.primaryBorder : brand.border, lineWidth: Measure.hairline)
            }
            .contentShape(Rectangle())
    }

    private func fill(pressed: Bool) -> Color {
        guard enabled else { return brand.surface2 }
        return pressed ? brand.surface3 : brand.primarySoft
    }
}

struct FormFieldStyle: ViewModifier {
    @Environment(\.brand) private var brand
    let focused: Bool

    func body(content: Content) -> some View {
        content
            .padding(.horizontal, Measure.regular)
            .frame(minHeight: Measure.action)
            .background(brand.surface, in: .rect(cornerRadius: Measure.fieldRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.fieldRadius)
                    .stroke(
                        focused ? brand.primary : brand.borderStrong,
                        lineWidth: focused ? Measure.focusStroke : Measure.hairline
                    )
            }
    }
}

struct CardRowSurface: ViewModifier {
    @Environment(\.brand) private var brand
    let selected: Bool

    func body(content: Content) -> some View {
        content
            .padding(.horizontal, Measure.regular)
            .padding(.vertical, Measure.small)
            .frame(minHeight: Measure.touch)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(selected ? brand.primarySoft : brand.surface, in: .rect(cornerRadius: Measure.fieldRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.fieldRadius)
                    .stroke(selected ? brand.primaryBorder : brand.border, lineWidth: Measure.hairline)
            }
            .contentShape(Rectangle())
    }
}

struct TopBarSurface: ViewModifier {
    @Environment(\.brand) private var brand

    func body(content: Content) -> some View {
        content
            .padding(.horizontal, Measure.regular)
            .padding(.vertical, Measure.compact)
            .background(brand.rail)
            .overlay(alignment: .bottom) {
                SectionDivider()
            }
    }
}

struct SidebarSurface: ViewModifier {
    @Environment(\.brand) private var brand

    func body(content: Content) -> some View {
        content
            .background(brand.rail)
            .overlay(alignment: .trailing) {
                Rectangle()
                    .fill(brand.border)
                    .frame(width: Measure.hairline)
            }
    }
}
