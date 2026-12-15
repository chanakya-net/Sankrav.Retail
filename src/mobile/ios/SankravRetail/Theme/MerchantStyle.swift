import SwiftUI

extension EnvironmentValues {
    @Entry var brand = BrandTokens.resolve(palette: "ib-default", dark: false)
    @Entry var chartExpense = Color(red: 4 / 255, green: 120 / 255, blue: 87 / 255)
    @Entry var isExpandedLayout = false
}

enum FormSurface {
    static let grouped = Color(uiColor: .systemGroupedBackground)
    static let transparent = Color.clear
}

enum Measure {
    static let none: CGFloat = 0
    static let indicatorWidth: CGFloat = 3
    static let pillInset: CGFloat = 3
    static let micro: CGFloat = 4
    static let compact: CGFloat = 6
    static let progressHeight: CGFloat = 6
    static let attentionDot: CGFloat = 7
    static let iconTileRadius: CGFloat = 7
    static let timelineDot: CGFloat = 9
    static let small: CGFloat = 10
    static let tilePadding: CGFloat = 11
    static let medium: CGFloat = 12
    static let cardCompact: CGFloat = 14
    static let regular: CGFloat = 16
    static let treeIndent: CGFloat = 16
    static let cardPadding: CGFloat = 18
    static let iconSmall: CGFloat = 16
    static let iconMedium: CGFloat = 20
    static let section: CGFloat = 24
    static let hingeGap: CGFloat = 24
    static let iconTile: CGFloat = 26
    static let wide: CGFloat = 32
    static let segmentHeight: CGFloat = 36
    static let touch: CGFloat = 44
    static let action: CGFloat = 50
    static let tabBarHeight: CGFloat = 52
    static let tabSymbolPointSize: CGFloat = 15.5
    static let railSlim: CGFloat = 76
    static let railSlimWide: CGFloat = 88
    static let railFab: CGFloat = 46
    static let railPillWidth: CGFloat = 48
    static let railPillHeight: CGFloat = 28
    static let periodBarWidth: CGFloat = 304
    static let chartBarHeight: CGFloat = 112
    static let chartBarWidth: CGFloat = 12
    static let chartBarMin: CGFloat = 6
    static let chartSwatch: CGFloat = 9
    static let barCorner: CGFloat = 4
    static let segmentedTwoMin: CGFloat = 216
    static let segmentedThreeMin: CGFloat = 300
    static let factsThreeColMin: CGFloat = 300
    static let twoPaneMin: CGFloat = 560
    static let fabClearance: CGFloat = 88
    static let fabShadowRadius: CGFloat = 10
    static let fabShadowY: CGFloat = 4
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

enum DashboardTypeScale {
    static let heroValue = Font.custom("PlusJakartaSans-Regular", size: 19, relativeTo: .title3).bold()
        .monospacedDigit()
    static let kpiValue = Font.custom("PlusJakartaSans-Regular", size: 16, relativeTo: .headline).bold()
        .monospacedDigit()
    static let econValue = Font.custom("PlusJakartaSans-Regular", size: 13.5, relativeTo: .subheadline).bold()
        .monospacedDigit()
    static let sectionTitle = Font.custom("PlusJakartaSans-Regular", size: 14.5, relativeTo: .headline).bold()
    static let body = Font.custom("IBMPlexSans-Regular", size: 12.5, relativeTo: .footnote)
    static let bodyStrong = Font.custom("IBMPlexSans-Regular", size: 12.5, relativeTo: .footnote).weight(.semibold)
        .monospacedDigit()
    static let label = Font.custom("IBMPlexSans-Regular", size: 12, relativeTo: .caption).weight(.medium)
    static let micro = Font.custom("IBMPlexSans-Regular", size: 11, relativeTo: .caption2).weight(.medium)
        .monospacedDigit()
    static let microStrong = Font.custom("IBMPlexSans-Regular", size: 11, relativeTo: .caption2).weight(.semibold)
        .monospacedDigit()
    static let tabLabel = Font.system(size: 10.5, weight: .medium, design: .default)
    static let tabLabelActive = Font.system(size: 10.5, weight: .semibold, design: .default)
    static let tabSymbol = Font.system(size: 21, weight: .regular)
    static let tabSymbolActive = Font.system(size: 21, weight: .medium)
}

private func chartExpenseColor(palette: String, dark: Bool) -> Color {
    switch palette {
    case "indigo-ink", "graphite":
        return dark
            ? Color(red: 94 / 255, green: 234 / 255, blue: 212 / 255)
            : Color(red: 13 / 255, green: 148 / 255, blue: 136 / 255)
    case "cobalt":
        return dark
            ? Color(red: 94 / 255, green: 234 / 255, blue: 212 / 255)
            : Color(red: 15 / 255, green: 118 / 255, blue: 110 / 255)
    case "lagoon":
        return dark
            ? Color(red: 251 / 255, green: 191 / 255, blue: 36 / 255)
            : Color(red: 217 / 255, green: 119 / 255, blue: 6 / 255)
    default:
        return dark
            ? Color(red: 110 / 255, green: 231 / 255, blue: 183 / 255)
            : Color(red: 4 / 255, green: 120 / 255, blue: 87 / 255)
    }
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
        let dark = scheme == .dark
        let brand = BrandTokens.resolve(palette: palette, dark: dark)
        let expense = chartExpenseColor(palette: palette, dark: dark)
        content
            .environment(\.brand, brand)
            .environment(\.chartExpense, expense)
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

struct FloatingCapsuleActionStyle: ButtonStyle {
    @Environment(\.brand) private var brand

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(DashboardTypeScale.bodyStrong)
            .foregroundStyle(brand.primaryFg)
            .padding(.horizontal, Measure.regular)
            .frame(minHeight: Measure.action)
            .background(
                configuration.isPressed ? brand.primaryActive : brand.primary,
                in: Capsule()
            )
            .shadow(
                color: Color.black.opacity(0.18),
                radius: Measure.fabShadowRadius,
                x: Measure.none,
                y: Measure.fabShadowY
            )
            .scaleEffect(configuration.isPressed ? 0.97 : 1)
            .contentShape(Capsule())
    }
}

struct BottomFooterBarSurface: ViewModifier {
    @Environment(\.brand) private var brand

    func body(content: Content) -> some View {
        content
            .padding(.horizontal, Measure.regular)
            .padding(.vertical, Measure.small)
            .background(.ultraThinMaterial, ignoresSafeAreaEdges: .bottom)
            .overlay(alignment: .top) {
                Rectangle()
                    .fill(brand.border)
                    .frame(height: Measure.hairline)
            }
    }
}

struct NativePillButtonStyle: ButtonStyle {
    @Environment(\.brand) private var brand
    @Environment(\.isEnabled) private var enabled
    let primary: Bool

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(DashboardTypeScale.bodyStrong)
            .padding(.horizontal, Measure.regular)
            .frame(minHeight: Measure.touch)
            .foregroundStyle(foreground)
            .background(background(pressed: configuration.isPressed), in: .rect(cornerRadius: Measure.controlRadius))
            .overlay {
                if !primary {
                    RoundedRectangle(cornerRadius: Measure.controlRadius)
                        .stroke(brand.borderStrong, lineWidth: Measure.hairline)
                }
            }
            .contentShape(Rectangle())
    }

    private var foreground: Color {
        if primary { return enabled ? brand.primaryFg : brand.muted }
        return enabled ? brand.ink : brand.muted
    }

    private func background(pressed: Bool) -> Color {
        if primary {
            guard enabled else { return brand.surface3 }
            return pressed ? brand.primaryActive : brand.primary
        }
        return pressed ? brand.surface2 : brand.surface
    }
}

struct SubtleSectionCard<Content: View>: View {
    @Environment(\.brand) private var brand
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            content()
        }
        .padding(Measure.cardPadding)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface2, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
    }
}

extension DynamicTypeSize {
    var approximateScale: CGFloat {
        switch self {
        case .xSmall, .small, .medium, .large: 1.0
        case .xLarge: 1.12
        case .xxLarge: 1.24
        case .xxxLarge: 1.35
        default: 1.55
        }
    }

    var prefersWideRail: Bool {
        self >= .xxLarge
    }
}

enum TabSymbol {
    static func image(named systemName: String, filled: Bool) -> Image {
        let name = filled ? "\(systemName).fill" : systemName
        let config = UIImage.SymbolConfiguration(pointSize: Measure.tabSymbolPointSize, weight: .medium)
        let resolved =
            UIImage(systemName: name, withConfiguration: config)
            ?? UIImage(systemName: systemName, withConfiguration: config)
        if let resolved {
            return Image(uiImage: resolved).renderingMode(.template)
        }
        return Image(systemName: systemName)
    }
}
