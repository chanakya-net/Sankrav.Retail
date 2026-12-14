import SwiftUI

struct NeedsAttentionCardView: View {
    @Environment(\.brand) private var brand
    let alerts: [DashboardAlertDTO]
    let page: Int
    let onPageChange: (Int) -> Void
    let onOpenDestination: (String) -> Void

    var body: some View {
        let ordered = DashboardFormat.prioritizedAlerts(alerts)
        let pageSize = DashboardFormat.alertsPageSize
        let totalPages = max(1, (ordered.count + pageSize - 1) / pageSize)
        let currentPage = min(max(1, page), totalPages)
        let start = (currentPage - 1) * pageSize
        let visible = Array(ordered.dropFirst(start).prefix(pageSize))

        VStack(alignment: .leading, spacing: Measure.small) {
            HStack {
                Text("dashboard_attention")
                    .font(DashboardTypeScale.sectionTitle)
                    .foregroundStyle(brand.ink)
                Spacer(minLength: Measure.none)
                if !ordered.isEmpty {
                    DashboardStatusPill(
                        label: DashboardFormat.formatCount(ordered.count),
                        background: brand.warnBg,
                        border: brand.warnBorder,
                        foreground: brand.warnFg
                    )
                }
            }
            if ordered.isEmpty {
                Text("dashboard_alerts_empty")
                    .font(DashboardTypeScale.body)
                    .foregroundStyle(brand.muted)
            } else {
                ForEach(Array(visible.enumerated()), id: \.element.id) { index, alert in
                    if index > 0 { SectionDivider() }
                    alertRow(alert)
                }
                if ordered.count > pageSize {
                    SectionDivider()
                    pagerRow(
                        start: start + 1,
                        end: min(ordered.count, start + visible.count),
                        total: ordered.count,
                        currentPage: currentPage,
                        totalPages: totalPages
                    )
                }
            }
        }
        .padding(Measure.cardCompact)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
        .accessibilityIdentifier("dashboard-alerts-card")
    }

    private func alertRow(_ alert: DashboardAlertDTO) -> some View {
        let style = alertColors(alert.alertType)
        return VStack(alignment: .leading, spacing: Measure.micro) {
            HStack {
                DashboardStatusPill(
                    label: alert.title,
                    background: style.bg,
                    border: style.border,
                    foreground: style.fg
                )
                Spacer(minLength: Measure.none)
                Button {
                    onOpenDestination(DashboardFormat.alertDestination(alert.actionRoute))
                } label: {
                    Text("dashboard_alert_view")
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(brand.primaryInk)
                        .padding(.horizontal, Measure.compact)
                        .padding(.vertical, Measure.micro)
                }
                .buttonStyle(.plain)
            }
            Text(verbatim: alert.message)
                .font(DashboardTypeScale.body)
                .foregroundStyle(brand.ink2)
        }
    }

    private func alertColors(_ type: String) -> (bg: Color, border: Color, fg: Color) {
        switch type {
        case "ExpiringBatch": (brand.dangerBg, brand.dangerBorder, brand.dangerFg)
        case "PendingPurchaseOrder": (brand.infoBg, brand.infoBorder, brand.infoFg)
        default: (brand.warnBg, brand.warnBorder, brand.warnFg)
        }
    }

    private func pagerRow(
        start: Int,
        end: Int,
        total: Int,
        currentPage: Int,
        totalPages: Int
    ) -> some View {
        HStack {
            Text(verbatim: "\(start)–\(end) / \(total)")
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
            Spacer(minLength: Measure.none)
            HStack(spacing: Measure.small) {
                pagerButton("dashboard_prev", enabled: currentPage > 1) { onPageChange(currentPage - 1) }
                pagerButton("dashboard_next", enabled: currentPage < totalPages) { onPageChange(currentPage + 1) }
            }
        }
    }

    private func pagerButton(_ key: String, enabled: Bool, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(LocalizedStringKey(key))
                .font(DashboardTypeScale.microStrong)
                .foregroundStyle(enabled ? brand.ink : brand.muted)
                .padding(.horizontal, Measure.small)
                .frame(minHeight: Measure.segmentHeight)
                .background(brand.surface2, in: .rect(cornerRadius: Measure.pillRadius))
                .overlay {
                    RoundedRectangle(cornerRadius: Measure.pillRadius)
                        .stroke(brand.border, lineWidth: Measure.hairline)
                }
        }
        .buttonStyle(.plain)
        .disabled(!enabled)
    }
}

struct LatestSalesCardView: View {
    @Environment(\.brand) private var brand
    let sales: [DashboardLatestSaleDTO]
    let onViewAll: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            HStack {
                Text("dashboard_latest_sales")
                    .font(DashboardTypeScale.sectionTitle)
                    .foregroundStyle(brand.ink)
                Spacer(minLength: Measure.none)
                Button(action: onViewAll) {
                    Text("dashboard_view_sales")
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(brand.primaryInk)
                        .padding(.horizontal, Measure.compact)
                        .padding(.vertical, Measure.micro)
                }
                .buttonStyle(.plain)
                .accessibilityIdentifier("dashboard-view-all-sales")
            }
            if sales.isEmpty {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text("dashboard_sales_empty_title")
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(brand.ink)
                    Text("dashboard_sales_empty_body")
                        .font(DashboardTypeScale.body)
                        .foregroundStyle(brand.muted)
                }
            } else {
                ForEach(Array(sales.enumerated()), id: \.element.id) { index, sale in
                    if index > 0 { SectionDivider() }
                    saleRow(sale)
                }
            }
        }
        .padding(Measure.cardCompact)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
        .accessibilityIdentifier("dashboard-sales-card")
    }

    private func saleRow(_ sale: DashboardLatestSaleDTO) -> some View {
        VStack(alignment: .leading, spacing: Measure.pillInset) {
            HStack {
                Text(verbatim: sale.invoiceNumber)
                    .font(DashboardTypeScale.bodyStrong)
                    .foregroundStyle(brand.ink)
                    .lineLimit(1)
                Spacer(minLength: Measure.none)
                Text(verbatim: DashboardFormat.formatINR(sale.totalAmount))
                    .font(DashboardTypeScale.econValue)
                    .foregroundStyle(brand.ink)
                    .lineLimit(1)
            }
            HStack {
                Text(verbatim: sale.customerDisplayName)
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.muted)
                    .lineLimit(1)
                Spacer(minLength: Measure.none)
                Text(verbatim: DashboardFormat.formatSaleTimestamp(sale.soldAt))
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.muted)
                    .lineLimit(1)
            }
            if sale.status == "Cancelled" {
                cancelledTag(sale)
            }
        }
    }

    private func cancelledTag(_ sale: DashboardLatestSaleDTO) -> some View {
        let extra = [sale.cancellationReference, DashboardFormat.formatISOShortDate(sale.cancelledAt)]
            .compactMap { $0 }
            .filter { !$0.isEmpty }
        return HStack(spacing: Measure.micro) {
            Text("dashboard_cancelled")
            if !extra.isEmpty {
                Text(verbatim: "· " + extra.joined(separator: " · "))
            }
        }
        .font(DashboardTypeScale.microStrong)
        .foregroundStyle(brand.dangerFg)
        .padding(.horizontal, Measure.compact)
        .padding(.vertical, Measure.pillInset)
        .background(brand.dangerBg, in: .rect(cornerRadius: Measure.pillRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.pillRadius)
                .stroke(brand.dangerBorder, lineWidth: Measure.hairline)
        }
    }
}

struct DashboardStatusPill: View {
    let label: String
    let background: Color
    let border: Color
    let foreground: Color

    var body: some View {
        Text(verbatim: label)
            .font(DashboardTypeScale.microStrong)
            .foregroundStyle(foreground)
            .padding(.horizontal, Measure.compact)
            .padding(.vertical, Measure.pillInset)
            .background(background, in: .rect(cornerRadius: Measure.pillRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.pillRadius)
                    .stroke(border, lineWidth: Measure.hairline)
            }
    }
}
