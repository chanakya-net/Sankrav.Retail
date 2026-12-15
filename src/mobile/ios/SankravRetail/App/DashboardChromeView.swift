import SwiftUI

struct NativeBottomTabItem: Identifiable {
    let id: String
    let symbol: String
    let destination: String?
    var attention: AttentionLevel = .none
    var accessibilityId: String?
}

enum BottomTabCatalog {
    static func moreItems(role: String?) -> [DashboardNavigation.MenuItem] {
        let pinned = Set(tabs(role: role, attention: .none).compactMap(\.destination))
        return DashboardNavigation.availableSections(for: role).flatMap(\.items).filter { !pinned.contains($0.id) }
    }

    static func tabs(role: String?, attention: AttentionLevel) -> [NativeBottomTabItem] {
        let normalized = role?.trimmed.lowercased() ?? "staff"
        let isOwner = normalized == "owner"
        let isManager = isOwner || normalized == "manager"
        let second =
            isManager ? NativeBottomTabItem(id: "nav_customers", symbol: "person.2", destination: "nav_customers") : nil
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
        .compactMap { $0 }
    }
}

struct DashboardSlimRailView: View {
    @Environment(\.brand) private var brand
    let role: String?
    let selection: String
    let attention: AttentionLevel
    let onSelectDestination: (String) -> Void
    let onExpandGroup: (String) -> Void
    let openPreferences: () -> Void

    var body: some View {
        let activeGroup = DashboardNavigation.groupID(for: selection)
        let groups = DashboardNavigation.availableSections(for: role)
        ScrollView {
            VStack(spacing: Measure.small) {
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
                ) { openPreferences() }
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
    @Environment(\.locale) private var locale
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let shop: Membership
    let preferences: PreferencesMenu
    @Binding var navigation: DashboardNavigation
    @Binding var confirmingDeletion: Bool
    let motion: Animation?

    var body: some View {
        let items = BottomTabCatalog.moreItems(role: shop.role)
        NavigationStack {
            List {
                Section {
                    HStack(spacing: Measure.medium) {
                        if !textSize.isAccessibilitySize { ShopMonogram(name: shop.shopName) }
                        VStack(alignment: .leading, spacing: Measure.micro) {
                            Text(verbatim: shop.shopName).font(.headline)
                            Text(LocalizedStringKey(shop.roleKey)).font(.subheadline).foregroundStyle(brand.muted)
                        }
                        .fixedSize(horizontal: false, vertical: true)
                    }
                    if let account = model.account, account.memberships.count > 1 {
                        Button(action: model.chooseShop) {
                            Label("switch_shop", systemImage: "arrow.left.arrow.right")
                        }
                        .disabled(model.busy)
                    }
                }
                if !items.isEmpty {
                    Section {
                        ForEach(items) { item in
                            Button {
                                withAnimation(motion) { navigation.select(item.id) }
                            } label: {
                                HStack {
                                    if textSize.isAccessibilitySize {
                                        Text(LocalizedStringKey(item.id))
                                    } else {
                                        Label(LocalizedStringKey(item.id), systemImage: item.symbol)
                                    }
                                    Spacer()
                                    if item.id == "nav_subscription" {
                                        AttentionDotView(level: model.subscription.attention)
                                    }
                                    if !textSize.isAccessibilitySize {
                                        Image(systemName: "chevron.forward")
                                            .font(.footnote)
                                            .foregroundStyle(.tertiary)
                                            .accessibilityHidden(true)
                                    }
                                }
                            }
                            .accessibilityIdentifier(item.id)
                        }
                    }
                }
                Section {
                    Button(action: preferences.open) {
                        Label("appearance_language", systemImage: "slider.horizontal.3")
                    }
                    .accessibilityIdentifier("preferencesMenu")
                    .disabled(model.busy)
                }
                Section {
                    Button(role: .destructive, action: model.logout) {
                        Label("logout", systemImage: "rectangle.portrait.and.arrow.right")
                            .foregroundStyle(brand.dangerFg)
                    }
                    .disabled(model.busy)
                }
            }
            .font(.body)
            .tint(brand.primaryInk)
            .listStyle(.insetGrouped)
            .scrollContentBackground(.hidden)
            .background(brand.bg)
            .navigationTitle(Text(verbatim: locale.catalogValue("nav_more")))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) { accountMenu }
            }
        }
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
