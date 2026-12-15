import Foundation

struct DashboardEconomicsDTO: Decodable, Equatable, Sendable {
    let grossTradingProfit: Decimal?
    let operatingProfit: Decimal?
    let operatingProfitStatus: String?
    let limitations: [String]

    init(
        grossTradingProfit: Decimal? = nil,
        operatingProfit: Decimal? = nil,
        operatingProfitStatus: String? = nil,
        limitations: [String] = []
    ) {
        self.grossTradingProfit = grossTradingProfit
        self.operatingProfit = operatingProfit
        self.operatingProfitStatus = operatingProfitStatus
        self.limitations = limitations
    }

    enum CodingKeys: String, CodingKey {
        case grossTradingProfit
        case operatingProfit
        case operatingProfitStatus
        case limitations
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        grossTradingProfit = try container.decodeIfPresent(Decimal.self, forKey: .grossTradingProfit)
        operatingProfit = try container.decodeIfPresent(Decimal.self, forKey: .operatingProfit)
        operatingProfitStatus = try container.decodeIfPresent(String.self, forKey: .operatingProfitStatus)
        limitations = try container.decodeIfPresent([String].self, forKey: .limitations) ?? []
    }
}

struct DashboardAlertDTO: Decodable, Equatable, Sendable, Identifiable {
    let alertType: String
    let priority: Int
    let title: String
    let message: String
    let actionLabel: String
    let actionRoute: String

    var labelKey: String {
        switch alertType {
        case "LowStock": "dashboard_low_stock"
        case "ExpiringBatch": "nav_stock_batches"
        case "PendingPurchaseOrder": "nav_purchase_orders"
        default: "dashboard_attention"
        }
    }

    var id: String { "\(alertType)-\(actionRoute)-\(message)" }
}

struct SalesTrendPointDTO: Decodable, Equatable, Sendable {
    let date: String
    let amount: Decimal
    let netAmount: Decimal
    let cancellationAmount: Decimal

    init(date: String, amount: Decimal, netAmount: Decimal, cancellationAmount: Decimal = .zero) {
        self.date = date
        self.amount = amount
        self.netAmount = netAmount
        self.cancellationAmount = cancellationAmount
    }

    enum CodingKeys: String, CodingKey {
        case date
        case amount
        case netAmount
        case cancellationAmount
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        date = try container.decode(String.self, forKey: .date)
        amount = try container.decode(Decimal.self, forKey: .amount)
        netAmount = try container.decode(Decimal.self, forKey: .netAmount)
        cancellationAmount = try container.decode(Decimal.self, forKey: .cancellationAmount)
    }
}

struct RevenueVsExpensesPointDTO: Decodable, Equatable, Sendable {
    let date: String
    let revenue: Decimal
    let expenses: Decimal
}

struct DashboardLatestSaleDTO: Decodable, Equatable, Sendable, Identifiable {
    let saleId: String
    let invoiceNumber: String
    let customerDisplayName: String
    let soldAt: String
    let totalAmount: Decimal
    let status: String?
    let cancellationReference: String?
    let cancelledAt: String?

    var id: String { saleId }
}

struct DashboardOverviewDTO: Decodable, Equatable, Sendable {
    var startDate = ""
    var endDate = ""
    var salesCount = 0
    var salesRevenue: Decimal?
    var customerCreditDue: Decimal = .zero
    var netProfit: Decimal?
    var netProfitChangePercent: Decimal?
    var netExpense: Decimal?
    var supplierPayables: Decimal = .zero
    var lowStockItemCount = 0
    var alerts: [DashboardAlertDTO] = []
    var salesTrendSeries: [SalesTrendPointDTO] = []
    var revenueVsExpenses: [RevenueVsExpensesPointDTO] = []
    var latestSales: [DashboardLatestSaleDTO] = []
    var stockValue: Decimal?
    var economics: DashboardEconomicsDTO?
    var grossTradingProfitChangePercent: Decimal?
    var cancellationAmount: Decimal = .zero
    var cancellationCount = 0

    var tradingProfit: Decimal? {
        economics?.grossTradingProfit
    }

    var profitChangePercent: Decimal? {
        tradingProfit == nil ? nil : grossTradingProfitChangePercent
    }

    enum CodingKeys: String, CodingKey {
        case startDate
        case endDate
        case salesCount
        case salesRevenue
        case customerCreditDue
        case netProfit
        case netProfitChangePercent
        case netExpense
        case supplierPayables
        case lowStockItemCount
        case alerts
        case salesTrendSeries
        case revenueVsExpenses
        case latestSales
        case stockValue
        case economics
        case grossTradingProfitChangePercent
        case cancellationAmount
        case cancellationCount
    }

    init() {}

    init(from decoder: Decoder) throws {
        let box = try decoder.container(keyedBy: CodingKeys.self)
        startDate = try box.decode(String.self, forKey: .startDate)
        endDate = try box.decode(String.self, forKey: .endDate)
        salesCount = try box.decode(Int.self, forKey: .salesCount)
        salesRevenue = try box.decodeIfPresent(Decimal.self, forKey: .salesRevenue)
        customerCreditDue = try box.decode(Decimal.self, forKey: .customerCreditDue)
        netProfit = try box.decodeIfPresent(Decimal.self, forKey: .netProfit)
        netProfitChangePercent = try box.decodeIfPresent(Decimal.self, forKey: .netProfitChangePercent)
        netExpense = try box.decodeIfPresent(Decimal.self, forKey: .netExpense)
        supplierPayables = try box.decode(Decimal.self, forKey: .supplierPayables)
        lowStockItemCount = try box.decode(Int.self, forKey: .lowStockItemCount)
        alerts = try box.decode([DashboardAlertDTO].self, forKey: .alerts)
        salesTrendSeries = try box.decodeIfPresent([SalesTrendPointDTO].self, forKey: .salesTrendSeries) ?? []
        revenueVsExpenses = try box.decodeIfPresent([RevenueVsExpensesPointDTO].self, forKey: .revenueVsExpenses) ?? []
        latestSales = try box.decode([DashboardLatestSaleDTO].self, forKey: .latestSales)
        stockValue = try box.decodeIfPresent(Decimal.self, forKey: .stockValue)
        economics = try box.decodeIfPresent(DashboardEconomicsDTO.self, forKey: .economics)
        grossTradingProfitChangePercent = try box.decodeIfPresent(
            Decimal.self,
            forKey: .grossTradingProfitChangePercent
        )
        cancellationAmount = try box.decode(Decimal.self, forKey: .cancellationAmount)
        cancellationCount = try box.decode(Int.self, forKey: .cancellationCount)
    }
}

enum DashboardPeriod: Equatable, Sendable {
    case last7
    case last30
    case custom
}

enum DashboardChartMode: Equatable, Sendable {
    case compare
    case sales
}

struct DashboardRange: Equatable, Sendable {
    let from: String
    let to: String
}

struct DashboardState: Equatable, Sendable {
    var period = DashboardPeriod.last7
    var customFrom: Date?
    var customTo: Date?
    var chartMode = DashboardChartMode.compare
    var selectedBarIndex: Int?
    var alertsPage = 1
    var detailsExpanded = false
    var loading = false
    var restricted = false
    var errorKey: String?
    var overview: DashboardOverviewDTO?

    var reversedRange: Bool {
        guard period == .custom, let from = customFrom, let to = customTo else { return false }
        return DashboardFormat.daySpan(from: from, to: to) < 0
    }

    var customRangeTooLong: Bool {
        guard period == .custom, let from = customFrom, let to = customTo else { return false }
        let days = DashboardFormat.daySpan(from: from, to: to)
        return days >= DashboardFormat.maxRangeDays
    }
}

enum DashboardFormat {
    static let maxRangeDays = 90
    static let alertsPageSize = 5

    static func isRoleAllowed(_ role: String?) -> Bool {
        guard let role else { return false }
        return role.caseInsensitiveCompare("Owner") == .orderedSame
            || role.caseInsensitiveCompare("Manager") == .orderedSame
    }

    static func daySpan(from: Date, to: Date) -> Int {
        let cal = Calendar(identifier: .gregorian)
        let start = cal.startOfDay(for: from)
        let end = cal.startOfDay(for: to)
        return cal.dateComponents([.day], from: start, to: end).day ?? 0
    }

    static func isoDate(_ date: Date) -> String {
        let formatter = DateFormatter()
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter.string(from: date)
    }

    static func parseISODate(_ value: String) -> Date? {
        let formatter = DateFormatter()
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "yyyy-MM-dd"
        return formatter.date(from: value)
    }

    static func resolveRange(
        period: DashboardPeriod,
        today: Date = .now,
        customFrom: Date?,
        customTo: Date?
    ) -> DashboardRange? {
        let cal = Calendar(identifier: .gregorian)
        let end = cal.startOfDay(for: today)
        switch period {
        case .last7:
            guard let start = cal.date(byAdding: .day, value: -6, to: end) else { return nil }
            return DashboardRange(from: isoDate(start), to: isoDate(end))
        case .last30:
            guard let start = cal.date(byAdding: .day, value: -29, to: end) else { return nil }
            return DashboardRange(from: isoDate(start), to: isoDate(end))
        case .custom:
            guard let from = customFrom, let to = customTo else { return nil }
            let span = daySpan(from: from, to: to)
            guard span >= 0, span < maxRangeDays else { return nil }
            return DashboardRange(from: isoDate(from), to: isoDate(to))
        }
    }

    static func prioritizedAlerts(_ alerts: [DashboardAlertDTO]) -> [DashboardAlertDTO] {
        alerts.sorted {
            ($0.priority, $0.alertType, $0.message) < ($1.priority, $1.alertType, $1.message)
        }
    }

    // DatePicker edits a civil date, not an instant in the device's business zone.
    static func businessDay(_ now: Date, zone: TimeZone) -> Date {
        var business = Calendar(identifier: .gregorian)
        business.timeZone = zone
        let local = Calendar(identifier: .gregorian)
        return local.date(from: business.dateComponents([.year, .month, .day], from: now)) ?? now
    }

    static func formatINR(_ amount: Decimal?, decimals: Int = 0) -> String {
        guard var value = amount else { return "—" }
        var rounded = Decimal.zero
        NSDecimalRound(&rounded, &value, decimals, .plain)
        let negative = rounded < .zero
        let absolute = negative ? -rounded : rounded
        let raw = NSDecimalNumber(decimal: absolute).stringValue
        let parts = raw.split(separator: ".", maxSplits: 1).map(String.init)
        let grouped = groupIndianDigits(parts.first ?? "0")
        let fraction =
            decimals > 0
            ? "." + (parts.count > 1 ? parts[1] : "").padding(toLength: decimals, withPad: "0", startingAt: 0)
            : ""
        return (negative ? "-" : "") + "₹" + grouped + fraction
    }

    static func formatCount(_ value: Int) -> String {
        let prefix = value < 0 ? "-" : ""
        return prefix + groupIndianDigits(String(abs(value)))
    }

    static func formatSignedPercent(_ value: Decimal) -> String {
        var source = value
        var rounded = Decimal.zero
        NSDecimalRound(&rounded, &source, 1, .plain)
        let sign = rounded > .zero ? "+" : ""
        let raw = NSDecimalNumber(decimal: rounded).stringValue
        let formatted = raw.contains(".") ? raw : raw + ".0"
        return "\(sign)\(formatted)%"
    }

    static func formatDateRange(start: String, end: String, locale: Locale) -> String {
        guard let from = parseISODate(start), let to = parseISODate(end) else {
            return "\(start) – \(end)"
        }
        let cal = Calendar(identifier: .gregorian)
        let sameYear = cal.component(.year, from: from) == cal.component(.year, from: to)
        let startText = formatDay(from, pattern: sameYear ? "d MMM" : "d MMM yyyy", locale: locale)
        let endText = formatDay(to, pattern: "d MMM yyyy", locale: locale)
        return "\(startText) – \(endText)"
    }

    static func formatShortDay(_ iso: String) -> String {
        guard let date = parseISODate(iso) else { return iso }
        return formatDay(date, pattern: "d MMM")
    }

    static func formatSaleTimestamp(_ iso: String, zone: TimeZone) -> String {
        let parsed =
            (try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(iso))
            ?? (try? Date.ISO8601FormatStyle().parse(iso))
        guard let parsed else { return iso }
        return formatDay(parsed, pattern: "dd MMM, h:mm a", zone: zone)
    }

    static func formatISOShortDate(_ iso: String?, zone: TimeZone) -> String {
        guard let iso, !iso.isEmpty else { return "" }
        if let parsed = (try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(iso))
            ?? (try? Date.ISO8601FormatStyle().parse(iso))
        {
            return formatDay(parsed, pattern: "d MMM yyyy", zone: zone)
        }
        if let local = parseISODate(iso) { return formatDay(local, pattern: "d MMM yyyy") }
        return iso
    }

    static func operatingStatusKey(_ status: String?) -> String? {
        switch status {
        case "Complete": "dashboard_status_complete"
        case "FilteredActivity": "dashboard_status_filtered"
        case "UnclassifiedExpenses": "dashboard_status_unclassified"
        default: nil
        }
    }

    static func limitationKey(_ code: String) -> String? {
        switch code {
        case "purchase-tax-recoverability-unmodeled": "dashboard_limit_tax"
        case "historical-cost-snapshots-preserved": "dashboard_limit_cost"
        case "receipt-cost-corrections-not-revalued": "dashboard_limit_reval"
        case "filtered-activity": "dashboard_limit_filtered"
        case "unclassified-expenses": "dashboard_limit_unclassified"
        default: nil
        }
    }

    private static func formatDay(
        _ date: Date,
        pattern: String,
        zone: TimeZone = .current,
        locale: Locale = .retailDisplay
    ) -> String {
        let formatter = DateFormatter()
        formatter.locale = locale
        formatter.timeZone = zone
        formatter.dateFormat = pattern
        return formatter.string(from: date)
    }

    private static func groupIndianDigits(_ digits: String) -> String {
        guard digits.count > 3 else { return digits }
        let tail = String(digits.suffix(3))
        let head = Array(digits.dropLast(3).reversed())
        var pairs: [String] = []
        var idx = 0
        while idx < head.count {
            let end = min(idx + 2, head.count)
            pairs.append(String(head[idx..<end].reversed()))
            idx = end
        }
        return pairs.reversed().joined(separator: ",") + "," + tail
    }
}
