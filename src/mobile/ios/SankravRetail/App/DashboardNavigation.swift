import Foundation

enum MenuRole: String, Sendable {
    case owner = "Owner"
    case manager = "Manager"
    case staff = "Staff"
}

struct DashboardNavigation {
    struct MenuItem: Identifiable, Sendable {
        let id: String
        let symbol: String
        let roles: Set<MenuRole>
    }

    struct MenuGroup: Identifiable, Sendable {
        let id: String
        let symbol: String
        let items: [MenuItem]

        var entries: [String] { items.map(\.id) }
    }

    private static let allRoles: Set<MenuRole> = [.owner, .manager, .staff]
    private static let managerUp: Set<MenuRole> = [.owner, .manager]
    private static let ownerOnly: Set<MenuRole> = [.owner]

    static let sections: [MenuGroup] = [
        MenuGroup(
            id: "nav_sales",
            symbol: "indianrupeesign.circle",
            items: [
                MenuItem(id: "nav_sales_history", symbol: "receipt", roles: allRoles),
                MenuItem(id: "nav_credit_notes", symbol: "doc.text", roles: allRoles),
                MenuItem(id: "nav_customers", symbol: "person.2", roles: managerUp),
                MenuItem(id: "nav_offline_sales", symbol: "arrow.clockwise", roles: allRoles),
            ]
        ),
        MenuGroup(
            id: "nav_inventory",
            symbol: "shippingbox",
            items: [
                MenuItem(id: "nav_products", symbol: "cube.box", roles: managerUp),
                MenuItem(id: "nav_services", symbol: "briefcase", roles: managerUp),
                MenuItem(id: "nav_receive_stock", symbol: "tray.and.arrow.down", roles: managerUp),
                MenuItem(id: "nav_stock_batches", symbol: "square.stack.3d.up", roles: managerUp),
                MenuItem(id: "nav_stock_adjustments", symbol: "clock.arrow.circlepath", roles: allRoles),
            ]
        ),
        MenuGroup(
            id: "nav_purchasing",
            symbol: "cart",
            items: [
                MenuItem(id: "nav_purchase_orders", symbol: "list.clipboard", roles: allRoles),
                MenuItem(id: "nav_supplier_bills", symbol: "doc.plaintext", roles: managerUp),
                MenuItem(id: "nav_suppliers", symbol: "truck.box", roles: ownerOnly),
                MenuItem(id: "nav_supplier_returns", symbol: "arrow.uturn.backward.circle", roles: ownerOnly),
            ]
        ),
        MenuGroup(
            id: "nav_finance",
            symbol: "building.columns",
            items: [
                MenuItem(id: "nav_tills", symbol: "banknote", roles: allRoles),
                MenuItem(id: "nav_expenses", symbol: "wallet.bifold", roles: managerUp),
                MenuItem(id: "nav_bank_accounts", symbol: "building.columns", roles: ownerOnly),
                MenuItem(id: "nav_profit_loss", symbol: "chart.line.uptrend.xyaxis", roles: managerUp),
                MenuItem(id: "nav_gst_returns", symbol: "tablecells", roles: managerUp),
                MenuItem(id: "nav_tally_export", symbol: "square.and.arrow.up", roles: managerUp),
            ]
        ),
        MenuGroup(
            id: "nav_shop_settings",
            symbol: "storefront",
            items: [
                MenuItem(id: "nav_discount_rules", symbol: "percent", roles: managerUp),
                MenuItem(id: "nav_audit_log", symbol: "clock", roles: ownerOnly),
                MenuItem(id: "nav_subscription", symbol: "creditcard", roles: allRoles),
            ]
        ),
    ]

    static func visibleSections(for roleName: String?) -> [MenuGroup] {
        let role = resolveRole(roleName)
        return sections.compactMap { group in
            let filtered = group.items.filter { $0.roles.contains(role) }
            return filtered.isEmpty ? nil : MenuGroup(id: group.id, symbol: group.symbol, items: filtered)
        }
    }

    static func availableSections(for roleName: String?) -> [MenuGroup] {
        let available = ["nav_products", "nav_customers", "nav_suppliers", "nav_subscription"]
        return visibleSections(for: roleName)
            .compactMap { group in
                let items = group.items.filter { available.contains($0.id) }
                return items.isEmpty ? nil : MenuGroup(id: group.id, symbol: group.symbol, items: items)
            }
    }

    static func groupID(for destination: String) -> String? {
        if destination == "dashboard_title" { return "dashboard_title" }
        return sections.first { $0.entries.contains(destination) }?.id
    }

    private static func resolveRole(_ raw: String?) -> MenuRole {
        guard let normalized = raw?.trimmed.lowercased() else { return .staff }
        switch normalized {
        case "manager": return .manager
        case "staff": return .staff
        case "owner": return .owner
        default: return .staff
        }
    }

    var drawerOpen = false
    var expanded: String?
    private(set) var selection = "dashboard_title"

    mutating func select(_ key: String) {
        selection = key
        expanded = Self.sections.first { $0.entries.contains(key) }?.id
        drawerOpen = false
    }

    mutating func collapseSidebar() {
        expanded = nil
    }
}
