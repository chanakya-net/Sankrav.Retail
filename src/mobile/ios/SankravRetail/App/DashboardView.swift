import SwiftUI

struct DashboardNavigation {
    struct MenuGroup: Identifiable {
        let id: String
        let symbol: String
        let entries: [String]
    }

    static let sections = [
        MenuGroup(id: "nav_sales", symbol: "receipt", entries: ["nav_sales_history", "nav_credit_notes"]),
        MenuGroup(id: "nav_inventory", symbol: "shippingbox", entries: ["nav_stock_batches", "nav_stock_adjustments"]),
        MenuGroup(
            id: "nav_purchasing",
            symbol: "cart",
            entries: ["nav_purchase_orders", "nav_suppliers", "nav_supplier_returns"]
        ),
        MenuGroup(
            id: "nav_finance",
            symbol: "building.columns",
            entries: ["nav_expenses", "nav_bank_accounts", "nav_profit_loss"]
        ),
        MenuGroup(id: "nav_shop_settings", symbol: "storefront", entries: ["nav_discount_rules", "nav_subscription"]),
    ]

    var drawerOpen = false
    var expanded: String?
    private(set) var selection = "dashboard_title"

    mutating func select(_ key: String) {
        selection = key
        expanded = Self.sections.first { $0.entries.contains(key) }?.id
        drawerOpen = false
    }
}

struct DashboardView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let shop: Membership
    let preferences: PreferencesMenu
    @Binding var confirmingDeletion: Bool
    @State private var navigation = DashboardNavigation()

    private var motion: Animation? { reduceMotion ? nil : .snappy }

    private var dateSubtitle: String? {
        guard let overview = model.dashboard.overview, !overview.startDate.isEmpty, !overview.endDate.isEmpty else {
            return nil
        }
        return DashboardFormat.formatDateRange(start: overview.startDate, end: overview.endDate)
    }

    var body: some View {
        GeometryReader { proxy in
            let slim = navigation.selection == "dashboard_title" && navigation.expanded == nil
            let regions = AdaptiveRegions(proxy, text: textSize, dashboard: true, slimRail: slim)
            let compact = regions.aside == nil
            let wideBody = !compact && regions.form.width >= Measure.twoPaneMin && !textSize.isAccessibilitySize
            ZStack {
                if let aside = regions.aside {
                    asideView(slim: slim && aside.width <= Measure.railSlim)
                        .placed(in: aside)
                }
                ZStack(alignment: .leading) {
                    page(compact: compact, wideBody: wideBody)
                        .accessibilityHidden(compact && navigation.drawerOpen)
                    if compact && navigation.drawerOpen {
                        drawerOverlay(width: regions.form.width)
                    }
                }
                .placed(in: regions.form)
            }
            .onChange(of: compact) { _, _ in navigation.drawerOpen = false }
        }
    }

    @ViewBuilder private func asideView(slim: Bool) -> some View {
        if slim {
            slimRail
        } else {
            sidebar(compact: false)
        }
    }

    @ViewBuilder private func drawerOverlay(width: CGFloat) -> some View {
        brand.backdrop
            .onTapGesture { close() }
            .accessibilityHidden(true)
            .transition(.opacity)
        sidebar(compact: true)
            .frame(width: min(Measure.paneMinimum, max(Measure.none, width - Measure.touch)))
            .transition(.move(edge: .leading))
            .accessibilityAction(.escape, close)
            .simultaneousGesture(
                DragGesture(minimumDistance: Measure.regular)
                    .onEnded { drag in
                        let delta = drag.translation
                        if -delta.width > max(Measure.touch, abs(delta.height)) { close() }
                    }
            )
    }

    private func close() {
        withAnimation(motion) { navigation.drawerOpen = false }
    }

    private var slimRail: some View {
        ScrollView {
            VStack(spacing: Measure.small) {
                Button {
                    withAnimation(motion) { navigation.select("dashboard_action_new_sale") }
                } label: {
                    Image(systemName: "plus")
                        .font(TypeScale.title3)
                        .foregroundStyle(brand.primaryFg)
                        .frame(width: Measure.railFab, height: Measure.railFab)
                        .background(brand.primary, in: .rect(cornerRadius: Measure.controlRadius))
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text("dashboard_action_new_sale"))
                .accessibilityIdentifier("dashboard-new-sale")

                railButton(key: "dashboard_title", symbol: "square.grid.2x2", selected: true) {
                    withAnimation(motion) { navigation.select("dashboard_title") }
                }
                ForEach(DashboardNavigation.sections.prefix(4)) { group in
                    railButton(key: group.id, symbol: group.symbol, selected: false) {
                        withAnimation(motion) { navigation.expanded = group.id }
                    }
                }
                railButton(key: "appearance", symbol: "slider.horizontal.3", selected: false) {
                    withAnimation(motion) { navigation.expanded = "nav_shop_settings" }
                }
            }
            .padding(.horizontal, Measure.micro)
            .padding(.vertical, Measure.medium)
        }
        .modifier(SidebarSurface())
    }

    private func railButton(key: String, symbol: String, selected: Bool, action: @escaping () -> Void) -> some View {
        let tint = selected ? brand.primaryInk : brand.muted
        return Button(action: action) {
            VStack(spacing: Measure.pillInset) {
                Image(systemName: symbol)
                    .font(TypeScale.subheadline)
                    .foregroundStyle(tint)
                    .frame(width: Measure.railPillWidth, height: Measure.railPillHeight)
                    .background(selected ? brand.primarySoft : brand.rail, in: Capsule())
                Text(LocalizedStringKey(key))
                    .font(selected ? DashboardTypeScale.microStrong : DashboardTypeScale.micro)
                    .foregroundStyle(tint)
                    .lineLimit(1)
            }
            .frame(maxWidth: .infinity)
            .padding(.vertical, Measure.micro)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }

    private func page(compact: Bool, wideBody: Bool) -> some View {
        VStack(spacing: Measure.none) {
            if compact {
                compactHeader
            } else if navigation.selection == "dashboard_title" {
                expandedHeader(showPeriodInHeader: wideBody)
            }
            if navigation.selection == "dashboard_title" {
                DashboardLedgerBodyView(
                    shopName: shop.shopName,
                    compact: compact,
                    wideBody: wideBody
                ) { key in
                    withAnimation(motion) { navigation.select(key) }
                }
            } else {
                secondaryDestination(compact: compact)
            }
        }
    }

    private var compactHeader: some View {
        HStack(spacing: Measure.small) {
            Button {
                withAnimation(motion) { navigation.drawerOpen = true }
            } label: {
                Image(systemName: "line.3.horizontal")
                    .font(TypeScale.title3)
                    .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    .contentShape(Rectangle())
            }
            .accessibilityLabel(Text("nav_menu"))
            .accessibilityIdentifier("dashboard-menu")
            ShopMonogram(name: shop.shopName)
            VStack(alignment: .leading, spacing: Measure.none) {
                Text(verbatim: shop.shopName)
                    .font(DashboardTypeScale.sectionTitle)
                    .lineLimit(1)
                if let dateSubtitle {
                    Text(verbatim: dateSubtitle)
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                        .lineLimit(1)
                } else {
                    Text("dashboard_subtitle")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                        .lineLimit(1)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            refreshButton
        }
        .modifier(TopBarSurface())
    }

    private func expandedHeader(showPeriodInHeader: Bool) -> some View {
        HStack(spacing: Measure.medium) {
            ShopMonogram(name: shop.shopName)
            VStack(alignment: .leading, spacing: Measure.none) {
                Text(verbatim: shop.shopName)
                    .font(DashboardTypeScale.sectionTitle)
                    .lineLimit(1)
                if let dateSubtitle {
                    Text(verbatim: dateSubtitle)
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                        .lineLimit(1)
                } else {
                    Text("dashboard_subtitle")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                        .lineLimit(1)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            if showPeriodInHeader {
                DashboardPeriodToggle(period: model.dashboard.period) { model.selectDashboardPeriod($0) }
                    .frame(width: Measure.periodBarWidth)
            }
            refreshButton
        }
        .modifier(TopBarSurface())
    }

    private var refreshButton: some View {
        Button {
            model.refreshDashboard()
        } label: {
            Image(systemName: "arrow.clockwise")
                .font(TypeScale.headline)
                .foregroundStyle(brand.ink)
                .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                .contentShape(Rectangle())
        }
        .disabled(model.dashboard.loading)
        .accessibilityLabel(Text("refresh"))
        .accessibilityIdentifier("dashboard-refresh")
    }

    private func secondaryDestination(compact: Bool) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                if let notice = model.notice { Notice(key: notice, tone: .error) }
                if model.deletionRequested { Notice(key: "deletion_requested", tone: .success) }
                if model.busy { ProgressView("loading") }
                Heading(navigation.selection)
                if navigation.selection == "nav_subscription" {
                    TrialView().disabled(model.busy)
                } else {
                    GroupedSection {
                        Text("mobile_unavailable").foregroundStyle(brand.ink2)
                    }
                }
                if compact {
                    LinkAction("dashboard_title") { navigation.select("dashboard_title") }
                }
            }
            .frame(maxWidth: Measure.wideFormWidth, alignment: .leading)
            .padding(Measure.regular)
            .frame(maxWidth: .infinity)
        }
        .id(navigation.selection)
    }

    private func sidebar(compact: Bool) -> some View {
        VStack(spacing: Measure.none) {
            sidebarHeader(compact: compact)
            SectionDivider()
            ScrollView {
                VStack(spacing: Measure.micro) {
                    destination("dashboard_title", symbol: "square.grid.2x2")
                    ForEach(DashboardNavigation.sections) { group in
                        section(group)
                    }
                    SectionDivider().padding(.vertical, Measure.small)
                    preferences.disabled(model.busy)
                    if let account = model.account, account.memberships.count > 1 {
                        Button(action: model.chooseShop) {
                            DashboardRow(key: "switch_shop", symbol: "arrow.left.arrow.right")
                        }
                        .disabled(model.busy)
                    }
                    Button(action: model.logout) {
                        DashboardRow(key: "logout", symbol: "rectangle.portrait.and.arrow.right")
                    }
                    .disabled(model.busy)
                }
                .padding(Measure.medium)
            }
        }
        .buttonStyle(.plain)
        .modifier(SidebarSurface())
    }

    private func sidebarHeader(compact: Bool) -> some View {
        HStack(spacing: Measure.small) {
            BrandMark(size: Measure.monogramSize)
            Menu {
                if let account = model.account, account.memberships.count > 1 {
                    Button("switch_shop") { model.chooseShop() }
                }
                Button("logout") { model.logout() }
                Divider()
                Button("delete_account", role: .destructive) { confirmingDeletion = true }
                    .disabled(model.deletionRequested)
            } label: {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(verbatim: shop.shopName).font(TypeScale.headline).lineLimit(2)
                    HStack(spacing: Measure.micro) {
                        Text("app_name").font(TypeScale.footnote)
                        Image(systemName: "chevron.down").font(TypeScale.footnote)
                    }
                    .foregroundStyle(brand.ink2)
                }
                .frame(maxWidth: .infinity, minHeight: Measure.touch, alignment: .leading)
                .contentShape(Rectangle())
            }
            .accessibilityIdentifier("accountMenu")
            .disabled(model.busy)
            if compact {
                Button(action: close) {
                    Image(systemName: "xmark")
                        .font(TypeScale.headline)
                        .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                        .contentShape(Rectangle())
                }
                .accessibilityLabel(Text("nav_close"))
            }
        }
        .padding(Measure.medium)
    }

    @ViewBuilder private func section(_ group: DashboardNavigation.MenuGroup) -> some View {
        let expanded = navigation.expanded == group.id
        Button {
            withAnimation(motion) { navigation.expanded = expanded ? nil : group.id }
        } label: {
            DashboardRow(
                key: group.id,
                symbol: group.symbol,
                selected: !expanded && group.entries.contains(navigation.selection),
                expanded: expanded
            )
        }
        .accessibilityIdentifier(group.id)
        if expanded {
            ForEach(group.entries, id: \.self) { key in
                destination(key, symbol: nil).padding(.leading, Measure.wide)
            }
        }
    }

    private func destination(_ key: String, symbol: String?) -> some View {
        let selected = navigation.selection == key
        return Button {
            withAnimation(motion) { navigation.select(key) }
        } label: {
            DashboardRow(key: key, symbol: symbol, selected: selected)
        }
        .accessibilityIdentifier(key)
        .accessibilityAddTraits(selected ? .isSelected : [])
    }
}

struct DashboardRow: View {
    @Environment(\.brand) private var brand
    let key: String
    let symbol: String?
    var selected = false
    var expanded: Bool?

    var body: some View {
        let active = selected || expanded == true
        HStack(spacing: Measure.small) {
            if let symbol {
                Image(systemName: symbol)
                    .font(TypeScale.headline)
                    .frame(width: Measure.section)
                    .foregroundStyle(active ? brand.primaryInk : brand.ink2)
            }
            Text(LocalizedStringKey(key))
                .font(symbol == nil && !selected ? TypeScale.body : TypeScale.headline)
                .foregroundStyle(active ? brand.primaryInk : (symbol == nil ? brand.ink2 : brand.ink))
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
            if let expanded {
                Image(systemName: "chevron.forward")
                    .font(TypeScale.footnote)
                    .rotationEffect(.degrees(expanded ? 90 : 0))
                    .foregroundStyle(active ? brand.primaryInk : brand.ink2)
            }
        }
        .padding(.horizontal, Measure.small)
        .padding(.vertical, Measure.compact)
        .frame(minHeight: Measure.touch)
        .background(selected ? brand.primarySoft : brand.rail, in: .rect(cornerRadius: Measure.fieldRadius))
        .contentShape(Rectangle())
    }
}
