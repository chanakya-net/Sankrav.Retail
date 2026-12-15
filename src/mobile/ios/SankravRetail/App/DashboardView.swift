import SwiftUI

struct DashboardView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.locale) private var locale
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    let shop: Membership
    let preferences: PreferencesMenu
    @Binding var confirmingDeletion: Bool
    @State private var navigation = DashboardNavigation()

    private var motion: Animation? { reduceMotion ? nil : .snappy }
    private var isOwner: Bool { shop.role == "Owner" }
    private var canManageCredit: Bool { isOwner || shop.role == "Manager" }

    private var isFocusedForm: Bool {
        (navigation.selection == "nav_customers" && model.parties.addingCustomer && canManageCredit)
            || (navigation.selection == "nav_suppliers" && model.parties.addingSupplier && isOwner)
    }

    private var dateSubtitle: String? {
        guard let overview = model.dashboard.overview, !overview.startDate.isEmpty, !overview.endDate.isEmpty else {
            return nil
        }
        return DashboardFormat.formatDateRange(start: overview.startDate, end: overview.endDate, locale: locale)
    }

    var body: some View {
        GeometryReader { proxy in
            let slim = navigation.expanded == nil
            let regions = AdaptiveRegions(proxy, text: textSize, dashboard: true, slimRail: slim)
            let compact = regions.aside == nil
            let wideBody =
                regions.form.width >= Measure.twoPaneMin * textSize.approximateScale
                && !textSize.isAccessibilitySize
            ZStack {
                if isFocusedForm {
                    destinationView(for: navigation.selection, compact: compact, wideBody: wideBody)
                        .placed(in: regions.form)
                } else if let aside = regions.aside {
                    asideView(slim: slim && aside.width <= Measure.railSlimWide)
                        .placed(in: aside)
                    expandedPage(wideBody: wideBody)
                        .placed(in: regions.form)
                } else if regions.form == CGRect(origin: .zero, size: proxy.size) {
                    // System tabs can occupy the trailing safe area on a folded display.
                    compactTabShell(wideBody: wideBody)
                } else {
                    compactTabShell(wideBody: wideBody)
                        .placed(in: regions.form)
                }
            }
            .onAppear {
                if model.parties.addingCustomer || model.parties.pending == .customer {
                    navigation.select("nav_customers")
                } else if model.parties.addingSupplier || model.parties.pending == .supplier {
                    navigation.select("nav_suppliers")
                } else if model.products.edit != nil && canManageCredit {
                    navigation.select("nav_products")
                }
            }
            .onChange(of: compact) { _, _ in navigation.drawerOpen = false }
            .onChange(of: isFocusedForm) { _, focused in
                if focused { withAnimation(motion) { navigation.collapseSidebar() } }
            }
            .onChange(of: navigation.selection) { _, next in
                if isFocusedForm { withAnimation(motion) { navigation.collapseSidebar() } }
                triggerDestinationLoad(next)
            }
        }
        .sheet(isPresented: productEditor) {
            ProductEditorView()
                .presentationSizing(.form)
        }
    }

    private var productEditor: Binding<Bool> {
        Binding(
            get: { navigation.selection == "nav_products" && canManageCredit && model.products.adding },
            set: { shown in
                if !shown && model.products.adding { model.closeProduct() }
            }
        )
    }

    private func triggerDestinationLoad(_ key: String) {
        switch key {
        case "nav_subscription":
            if !model.subscription.loaded && !model.subscription.loading { model.refreshSubscription() }
        case "nav_customers" where canManageCredit:
            if !model.parties.customersLoaded && !model.parties.customersLoading { model.refreshCustomers() }
        case "nav_suppliers" where isOwner:
            if !model.parties.suppliersLoaded && !model.parties.suppliersLoading { model.refreshSuppliers() }
        default: break
        }
    }

    @ViewBuilder private func asideView(slim: Bool) -> some View {
        if slim {
            DashboardSlimRailView(
                role: shop.role,
                selection: navigation.selection,
                attention: model.subscription.attention,
                onSelectDestination: { key in withAnimation(motion) { navigation.select(key) } },
                onExpandGroup: { group in withAnimation(motion) { navigation.expanded = group } },
                openPreferences: preferences.open
            )
        } else {
            sidebar(inMoreTab: false)
        }
    }

    private func compactTabShell(wideBody: Bool) -> some View {
        let tabs = BottomTabCatalog.tabs(role: shop.role, attention: model.subscription.attention)
        let tabSelection = Binding<String>(
            get: {
                if tabs.contains(where: { $0.destination == navigation.selection }) {
                    return navigation.selection
                }
                return "nav_more"
            },
            set: { next in
                withAnimation(motion) { navigation.select(next) }
            }
        )
        return TabView(selection: tabSelection) {
            ForEach(tabs) { tab in
                let selected = tabSelection.wrappedValue == tab.id
                Tab(value: tab.id) {
                    compactTabBody(for: tab, wideBody: wideBody)
                        .toolbarVisibility(isFocusedForm ? .hidden : .visible, for: .tabBar)
                } label: {
                    Label {
                        Text(LocalizedStringKey(tab.id))
                    } icon: {
                        TabSymbol.image(named: tab.symbol, filled: selected)
                    }
                }
                .badge(tab.attention == .none ? 0 : 1)
            }
        }
        .tint(brand.primary)
    }

    @ViewBuilder private func compactTabBody(for tab: NativeBottomTabItem, wideBody: Bool) -> some View {
        if let destination = tab.destination {
            if destination == "dashboard_title" {
                VStack(spacing: Measure.none) {
                    compactDashboardHeader
                    DashboardLedgerBodyView(
                        compact: true,
                        wideBody: wideBody
                    )
                }
            } else {
                destinationView(for: destination, compact: true, wideBody: wideBody)
            }
        } else if navigation.selection == "nav_more" {
            moreList
        } else {
            moreDetailView(wideBody: wideBody)
        }
    }

    private var moreList: some View {
        DashboardMoreListView(
            shop: shop,
            preferences: preferences,
            navigation: $navigation,
            confirmingDeletion: $confirmingDeletion,
            motion: motion
        )
    }

    @ViewBuilder private func moreDetailView(wideBody: Bool) -> some View {
        if navigation.selection == "nav_products" && canManageCredit {
            ProductsView(wideBody: wideBody) { navigation.select("nav_more") }
        } else if navigation.selection == "nav_subscription" {
            VStack(spacing: Measure.none) {
                SubscriptionView(
                    state: model.subscription,
                    isOwner: isOwner,
                    wideBody: wideBody,
                    onRefresh: model.refreshSubscription,
                    onToggleDetails: model.toggleSubscriptionDetails
                )
                .onAppear { triggerDestinationLoad("nav_subscription") }
            }
            .overlay(alignment: .bottomLeading) {
                Button {
                    withAnimation(motion) { navigation.select("nav_more") }
                } label: {
                    HStack(spacing: Measure.micro) {
                        Image(systemName: "chevron.backward")
                        Text("nav_more")
                    }
                }
                .buttonStyle(NativePillButtonStyle(primary: false))
                .padding(Measure.regular)
            }
        } else {
            secondaryPlaceholder(compact: true, returnKey: "nav_more")
        }
    }

    private func expandedPage(wideBody: Bool) -> some View {
        VStack(spacing: Measure.none) {
            if navigation.selection == "nav_more" {
                moreList
            } else if navigation.selection == "dashboard_title" {
                expandedHeader(showPeriodInHeader: wideBody)
                DashboardLedgerBodyView(
                    compact: false,
                    wideBody: wideBody
                )
            } else {
                destinationView(for: navigation.selection, compact: false, wideBody: wideBody)
            }
        }
    }

    @ViewBuilder private func destinationView(for key: String, compact: Bool, wideBody: Bool) -> some View {
        switch key {
        case "nav_subscription":
            SubscriptionView(
                state: model.subscription,
                isOwner: isOwner,
                wideBody: wideBody,
                onRefresh: model.refreshSubscription,
                onToggleDetails: model.toggleSubscriptionDetails
            )
            .onAppear { triggerDestinationLoad("nav_subscription") }
        case "nav_products" where canManageCredit:
            ProductsView(wideBody: wideBody, back: nil)
        case "nav_customers" where canManageCredit:
            CustomersView(isOwner: isOwner, canManageCredit: canManageCredit, wideBody: wideBody)
                .onAppear { triggerDestinationLoad("nav_customers") }
        case "nav_suppliers" where isOwner:
            SuppliersView(isOwner: isOwner, wideBody: wideBody)
                .onAppear { triggerDestinationLoad("nav_suppliers") }
        default:
            secondaryPlaceholder(compact: compact, returnKey: "dashboard_title")
        }
    }

    private var compactDashboardHeader: some View {
        HStack(spacing: Measure.small) {
            if !textSize.isAccessibilitySize { ShopMonogram(name: shop.shopName) }
            shopTitleBlock
            refreshButton
        }
        .modifier(TopBarSurface())
    }

    private func expandedHeader(showPeriodInHeader: Bool) -> some View {
        HStack(spacing: Measure.medium) {
            if !textSize.isAccessibilitySize { ShopMonogram(name: shop.shopName) }
            shopTitleBlock
            if showPeriodInHeader {
                DashboardPeriodToggle(period: model.dashboard.period) { model.selectDashboardPeriod($0) }
                    .frame(width: Measure.periodBarWidth)
            }
            refreshButton
        }
        .modifier(TopBarSurface())
    }

    private var shopTitleBlock: some View {
        VStack(alignment: .leading, spacing: Measure.none) {
            Text(verbatim: shop.shopName)
                .font(.headline)
                .lineLimit(2)
            if let dateSubtitle {
                Text(verbatim: dateSubtitle)
                    .font(.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            } else {
                Text("dashboard_subtitle")
                    .font(.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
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

    private func secondaryPlaceholder(compact: Bool, returnKey: String) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                if let notice = model.notice { Notice(key: notice, tone: .error) }
                if model.deletionRequested { Notice(key: "deletion_requested", tone: .success) }
                if model.busy { ProgressView("loading") }
                Heading(navigation.selection)
                GroupedSection {
                    Text("mobile_unavailable").foregroundStyle(brand.ink2)
                }
                if compact {
                    LinkAction(returnKey == "nav_more" ? "back" : "dashboard_title") {
                        withAnimation(motion) { navigation.select(returnKey) }
                    }
                }
            }
            .frame(maxWidth: Measure.wideFormWidth, alignment: .leading)
            .padding(Measure.regular)
            .frame(maxWidth: .infinity)
        }
        .id(navigation.selection)
    }

    private func sidebar(inMoreTab: Bool) -> some View {
        let groups = DashboardNavigation.availableSections(for: shop.role)
        return VStack(spacing: Measure.none) {
            sidebarHeader(inMoreTab: inMoreTab)
            SectionDivider()
            ScrollView {
                VStack(spacing: Measure.micro) {
                    topDestination("dashboard_title", symbol: "square.grid.2x2")
                    ForEach(groups) { group in
                        menuSection(group)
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
        .background(brand.rail)
        .overlay(alignment: .trailing) {
            if !inMoreTab {
                Rectangle()
                    .fill(brand.border)
                    .frame(width: Measure.hairline)
            }
        }
    }

    private func sidebarHeader(inMoreTab: Bool) -> some View {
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
            if !inMoreTab {
                Button {
                    withAnimation(motion) { navigation.collapseSidebar() }
                } label: {
                    Image(systemName: "sidebar.left")
                        .font(TypeScale.headline)
                        .foregroundStyle(brand.ink2)
                        .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                        .contentShape(Rectangle())
                }
                .accessibilityLabel(Text("nav_collapse_sidebar"))
                .accessibilityIdentifier("collapse-sidebar")
            }
        }
        .padding(Measure.medium)
    }

    @ViewBuilder private func menuSection(_ group: DashboardNavigation.MenuGroup) -> some View {
        let isExpanded = navigation.expanded == group.id
        let groupAttention = group.id == "nav_shop_settings" ? model.subscription.attention : .none
        Button {
            withAnimation(motion) { navigation.expanded = isExpanded ? nil : group.id }
        } label: {
            DashboardRow(
                key: group.id,
                symbol: group.symbol,
                selected: !isExpanded && group.entries.contains(navigation.selection),
                expanded: isExpanded,
                attention: groupAttention
            )
        }
        .accessibilityIdentifier(group.id)
        if isExpanded {
            HStack(spacing: Measure.small) {
                Rectangle()
                    .fill(brand.primaryBorder)
                    .frame(width: Measure.focusStroke)
                    .padding(.vertical, Measure.compact)
                VStack(spacing: Measure.micro) {
                    ForEach(group.items) { item in
                        submenuDestination(item)
                    }
                }
            }
            .padding(.leading, Measure.treeIndent)
        }
    }

    private func topDestination(_ key: String, symbol: String, attention: AttentionLevel = .none) -> some View {
        let selected = navigation.selection == key
        return Button {
            withAnimation(motion) { navigation.select(key) }
        } label: {
            DashboardRow(key: key, symbol: symbol, selected: selected, attention: attention)
        }
        .accessibilityIdentifier(key)
        .accessibilityAddTraits(selected ? .isSelected : [])
    }

    private func submenuDestination(_ item: DashboardNavigation.MenuItem) -> some View {
        let selected = navigation.selection == item.id
        let itemAttention = item.id == "nav_subscription" ? model.subscription.attention : .none
        return Button {
            withAnimation(motion) { navigation.select(item.id) }
        } label: {
            DashboardSubmenuRow(
                key: item.id,
                symbol: item.symbol,
                selected: selected,
                attention: itemAttention
            )
        }
        .accessibilityIdentifier(item.id)
        .accessibilityAddTraits(selected ? .isSelected : [])
    }
}
