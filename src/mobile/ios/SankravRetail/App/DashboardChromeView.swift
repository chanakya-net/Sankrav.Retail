import SwiftUI

struct NativeBottomTabItem: Identifiable {
    let id: String
    let symbol: String
    let destination: String?
    var attention: AttentionLevel = .none
    var accessibilityId: String?
}

enum BottomTabCatalog {
    static func tabs(role: String?, attention: AttentionLevel) -> [NativeBottomTabItem] {
        let normalized = role?.trimmed.lowercased() ?? "owner"
        let isOwner = normalized == "owner"
        let isManager = isOwner || normalized == "manager"
        let second =
            if isManager {
                NativeBottomTabItem(id: "nav_customers", symbol: "person.2", destination: "nav_customers")
            } else {
                NativeBottomTabItem(id: "nav_sales_history", symbol: "receipt", destination: "nav_sales_history")
            }
        let third =
            if isOwner {
                NativeBottomTabItem(id: "nav_suppliers", symbol: "truck.box", destination: "nav_suppliers")
            } else {
                NativeBottomTabItem(
                    id: "nav_subscription",
                    symbol: "creditcard",
                    destination: "nav_subscription",
                    attention: attention
                )
            }
        return [
            NativeBottomTabItem(id: "dashboard_title", symbol: "square.grid.2x2", destination: "dashboard_title"),
            second,
            third,
            NativeBottomTabItem(
                id: "nav_more",
                symbol: "ellipsis.circle",
                destination: nil,
                attention: isOwner ? attention : .none,
                accessibilityId: "dashboard-menu"
            ),
        ]
    }
}

struct DashboardSlimRailView: View {
    @Environment(\.brand) private var brand
    let role: String?
    let selection: String
    let attention: AttentionLevel
    let onNewSale: () -> Void
    let onSelectDestination: (String) -> Void
    let onExpandGroup: (String) -> Void

    var body: some View {
        let activeGroup = DashboardNavigation.groupID(for: selection)
        let groups = DashboardNavigation.visibleSections(for: role)
        ScrollView {
            VStack(spacing: Measure.small) {
                Button(action: onNewSale) {
                    Image(systemName: "plus")
                        .font(TypeScale.title3)
                        .foregroundStyle(brand.primaryFg)
                        .frame(width: Measure.railFab, height: Measure.railFab)
                        .background(brand.primary, in: .rect(cornerRadius: Measure.controlRadius))
                }
                .buttonStyle(.plain)
                .accessibilityLabel(Text("dashboard_action_new_sale"))
                .accessibilityIdentifier("dashboard-new-sale")

                railItem(
                    key: "dashboard_title",
                    symbol: "square.grid.2x2",
                    selected: activeGroup == "dashboard_title",
                    attention: .none
                ) { onSelectDestination("dashboard_title") }

                ForEach(groups) { group in
                    railItem(
                        key: group.id,
                        symbol: group.symbol,
                        selected: activeGroup == group.id,
                        attention: group.id == "nav_shop_settings" ? attention : .none
                    ) { onExpandGroup(group.id) }
                }

                railItem(
                    key: "appearance",
                    symbol: "slider.horizontal.3",
                    selected: false,
                    attention: .none
                ) { onExpandGroup("nav_shop_settings") }
            }
            .padding(.horizontal, Measure.micro)
            .padding(.vertical, Measure.medium)
        }
        .modifier(SidebarSurface())
    }

    private func railItem(
        key: String,
        symbol: String,
        selected: Bool,
        attention: AttentionLevel,
        action: @escaping () -> Void
    ) -> some View {
        let tint = selected ? brand.primaryInk : brand.muted
        return Button(action: action) {
            VStack(spacing: Measure.pillInset) {
                ZStack(alignment: .topTrailing) {
                    Image(systemName: symbol)
                        .font(TypeScale.subheadline)
                        .symbolVariant(selected ? .fill : .none)
                        .foregroundStyle(tint)
                        .frame(width: Measure.railPillWidth, height: Measure.railPillHeight)
                        .background(selected ? brand.primarySoft : brand.rail, in: Capsule())
                    if attention != .none {
                        AttentionDotView(level: attention)
                            .padding(Measure.micro)
                    }
                }
                Text(LocalizedStringKey(key))
                    .font(selected ? DashboardTypeScale.microStrong : DashboardTypeScale.micro)
                    .foregroundStyle(tint)
                    .multilineTextAlignment(.center)
                    .lineLimit(2)
            }
            .frame(maxWidth: .infinity)
            .padding(.vertical, Measure.micro)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }
}

struct DashboardSubmenuRow: View {
    @Environment(\.brand) private var brand
    let key: String
    let symbol: String
    let selected: Bool
    var attention: AttentionLevel = .none

    var body: some View {
        HStack(spacing: Measure.small) {
            if selected {
                RoundedRectangle(cornerRadius: Measure.pillInset)
                    .fill(brand.primary)
                    .frame(width: Measure.indicatorWidth, height: Measure.iconTile)
            }
            Image(systemName: symbol)
                .font(DashboardTypeScale.bodyStrong)
                .foregroundStyle(selected ? brand.primaryFg : brand.primaryInk)
                .frame(width: Measure.iconTile, height: Measure.iconTile)
                .background(
                    selected ? brand.primary : brand.primarySoft,
                    in: .rect(cornerRadius: Measure.iconTileRadius)
                )
            Text(LocalizedStringKey(key))
                .font(selected ? TypeScale.headline : TypeScale.body)
                .foregroundStyle(selected ? brand.primaryInk : brand.ink2)
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
            AttentionDotView(level: attention)
        }
        .padding(.horizontal, Measure.small)
        .padding(.vertical, Measure.compact)
        .frame(minHeight: Measure.touch)
        .background(selected ? brand.primarySoft : brand.rail, in: .rect(cornerRadius: Measure.fieldRadius))
        .contentShape(Rectangle())
    }
}

struct DashboardRow: View {
    @Environment(\.brand) private var brand
    let key: String
    let symbol: String?
    var selected = false
    var expanded: Bool?
    var attention: AttentionLevel = .none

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
            if expanded != true {
                AttentionDotView(level: attention)
            }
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

struct DashboardMoreListView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let shop: Membership
    let preferences: PreferencesMenu
    @Binding var navigation: DashboardNavigation
    @Binding var confirmingDeletion: Bool
    let motion: Animation?

    private var isOwner: Bool { shop.role == "Owner" }

    var body: some View {
        let groups = DashboardNavigation.visibleSections(for: shop.role)
        NavigationStack {
            List {
                Section {
                    Button {
                        withAnimation(motion) { navigation.select("dashboard_action_new_sale") }
                    } label: {
                        Label("dashboard_action_new_sale", systemImage: "plus.circle.fill")
                            .font(TypeScale.headline)
                            .foregroundStyle(brand.primary)
                    }
                    if isOwner {
                        Button {
                            withAnimation(motion) { navigation.select("nav_subscription") }
                        } label: {
                            HStack {
                                Label("nav_subscription", systemImage: "creditcard")
                                    .foregroundStyle(brand.ink)
                                Spacer()
                                AttentionDotView(level: model.subscription.attention)
                            }
                        }
                    }
                }
                Section {
                    ForEach(groups) { group in
                        disclosureGroup(group)
                    }
                }
                Section {
                    preferences.disabled(model.busy)
                    if let account = model.account, account.memberships.count > 1 {
                        Button(action: model.chooseShop) {
                            Label("switch_shop", systemImage: "arrow.left.arrow.right")
                                .foregroundStyle(brand.ink)
                        }
                        .disabled(model.busy)
                    }
                    Button(role: .destructive, action: model.logout) {
                        Label("logout", systemImage: "rectangle.portrait.and.arrow.right")
                    }
                    .disabled(model.busy)
                }
            }
            .listStyle(.insetGrouped)
            .scrollContentBackground(.hidden)
            .background(brand.bg)
            .navigationTitle(Text(verbatim: shop.shopName))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    accountMenu
                }
            }
        }
    }

    private func disclosureGroup(_ group: DashboardNavigation.MenuGroup) -> some View {
        let expanded = Binding<Bool>(
            get: { navigation.expanded == group.id },
            set: { next in withAnimation(motion) { navigation.expanded = next ? group.id : nil } }
        )
        return DisclosureGroup(isExpanded: expanded) {
            ForEach(group.items) { item in
                Button {
                    withAnimation(motion) { navigation.select(item.id) }
                } label: {
                    DashboardSubmenuRow(
                        key: item.id,
                        symbol: item.symbol,
                        selected: navigation.selection == item.id,
                        attention: item.id == "nav_subscription" ? model.subscription.attention : .none
                    )
                }
                .buttonStyle(.plain)
            }
        } label: {
            Label(LocalizedStringKey(group.id), systemImage: group.symbol)
                .font(TypeScale.headline)
                .foregroundStyle(brand.ink)
        }
        .tint(brand.primaryInk)
    }

    private var accountMenu: some View {
        Menu {
            if let account = model.account, account.memberships.count > 1 {
                Button("switch_shop") { model.chooseShop() }
            }
            Button("logout") { model.logout() }
            Divider()
            Button("delete_account", role: .destructive) { confirmingDeletion = true }
                .disabled(model.deletionRequested)
        } label: {
            Image(systemName: "person.crop.circle")
        }
        .accessibilityIdentifier("accountMenu")
        .disabled(model.busy)
    }
}
