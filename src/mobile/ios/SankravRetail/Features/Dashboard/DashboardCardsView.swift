import SwiftUI

struct HeroEarningsCardView: View {
    @Environment(\.brand) private var brand
    let overview: DashboardOverviewDTO
    let detailsExpanded: Bool
    let onToggleDetails: () -> Void

    var body: some View {
        let amount = DashboardFormat.formatINR(overview.cancellationAmount)
        let count = DashboardFormat.formatCount(overview.cancellationCount)
        GroupBox {
            VStack(alignment: .leading, spacing: Measure.small) {
                sales
                Divider()
                profit
                DashboardValueRow(label: "dashboard_cancellations", value: "\(amount) · \(count)")
                Divider()
                calculations
            }
        }
        .backgroundStyle(brand.surface)
        .accessibilityIdentifier("dashboard-hero")
    }

    private var sales: some View {
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .firstTextBaseline, spacing: Measure.regular) {
                revenue.fixedSize(horizontal: true, vertical: false)
                Spacer(minLength: Measure.none)
                invoiceCount.fixedSize(horizontal: true, vertical: false)
            }
            VStack(alignment: .leading, spacing: Measure.small) {
                revenue
                DashboardValueRow(label: "dashboard_invoices", value: DashboardFormat.formatCount(overview.salesCount))
            }
        }
    }

    private var revenue: some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text("dashboard_sales_revenue").font(.subheadline).foregroundStyle(brand.ink2)
            Text(verbatim: DashboardFormat.formatINR(overview.salesRevenue))
                .font(.largeTitle.bold().monospacedDigit())
                .foregroundStyle(brand.ink)
        }
        .accessibilityElement(children: .combine)
        .accessibilityIdentifier("sales-revenue-card")
    }

    private var invoiceCount: some View {
        VStack(alignment: .trailing, spacing: Measure.micro) {
            Text("dashboard_invoices").font(.subheadline).foregroundStyle(brand.ink2)
            Text(verbatim: DashboardFormat.formatCount(overview.salesCount))
                .font(.title2.bold().monospacedDigit())
                .foregroundStyle(brand.ink)
        }
        .accessibilityElement(children: .combine)
    }

    @ViewBuilder private var profit: some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            DashboardValueRow(
                label: "dashboard_gross_profit",
                value: DashboardFormat.formatINR(overview.tradingProfit)
            )
            if let delta = overview.profitChangePercent {
                HStack(spacing: Measure.micro) {
                    Text(verbatim: DashboardFormat.formatSignedPercent(delta))
                    Text("dashboard_vs_previous")
                }
                .font(.footnote)
                .foregroundStyle(deltaColor(delta))
            }
        }
        .accessibilityElement(children: .combine)
        .accessibilityIdentifier("gross-profit-card")
        if let operating = overview.economics?.operatingProfit {
            VStack(alignment: .leading, spacing: Measure.micro) {
                DashboardValueRow(
                    label: "dashboard_operating_profit",
                    value: DashboardFormat.formatINR(operating, decimals: 2)
                )
                if let status = DashboardFormat.operatingStatusKey(overview.economics?.operatingProfitStatus) {
                    Text(LocalizedStringKey(status)).font(.footnote).foregroundStyle(brand.ink2)
                }
            }
            .accessibilityElement(children: .combine)
        }
    }

    private func deltaColor(_ delta: Decimal) -> Color {
        if delta > .zero { return brand.successFg }
        if delta < .zero { return brand.dangerFg }
        return brand.ink2
    }

    @ViewBuilder private var calculations: some View {
        let limitations = (overview.economics?.limitations ?? []).compactMap(DashboardFormat.limitationKey)
        if limitations.isEmpty {
            Text("dashboard_cost_basis").font(.footnote).foregroundStyle(brand.ink2)
        } else {
            let expanded = Binding(
                get: { detailsExpanded },
                set: { if $0 != detailsExpanded { onToggleDetails() } }
            )
            DisclosureGroup(isExpanded: expanded) {
                VStack(alignment: .leading, spacing: Measure.small) {
                    ForEach(limitations, id: \.self) { key in
                        Text(LocalizedStringKey(key))
                    }
                }
                .font(.subheadline)
                .foregroundStyle(brand.ink2)
                .frame(maxWidth: .infinity, alignment: .leading)
            } label: {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text("dashboard_calc_details").font(.body).foregroundStyle(brand.primaryInk)
                    Text("dashboard_cost_basis").font(.footnote).foregroundStyle(brand.ink2)
                }
                .frame(minHeight: Measure.touch)
            }
            .accessibilityIdentifier("dashboard-calc-details")
        }
    }
}

struct SecondaryKpiGridView: View {
    @Environment(\.brand) private var brand
    let overview: DashboardOverviewDTO

    var body: some View {
        GroupBox {
            VStack(spacing: Measure.small) {
                DashboardValueRow(
                    label: "dashboard_low_stock",
                    value: DashboardFormat.formatCount(overview.lowStockItemCount),
                    tint: overview.lowStockItemCount > 0 ? brand.dangerFg : brand.ink
                )
                Divider()
                DashboardValueRow(label: "dashboard_stock_value", value: DashboardFormat.formatINR(overview.stockValue))
                Divider()
                DashboardValueRow(
                    label: "dashboard_customer_due",
                    value: DashboardFormat.formatINR(overview.customerCreditDue)
                )
                Divider()
                DashboardValueRow(
                    label: "dashboard_supplier_payables",
                    value: DashboardFormat.formatINR(overview.supplierPayables)
                )
                Divider()
                DashboardValueRow(label: "dashboard_expenses", value: DashboardFormat.formatINR(overview.netExpense))
            }
        }
        .backgroundStyle(brand.surface)
    }
}

private struct DashboardValueRow: View {
    @Environment(\.brand) private var brand
    let label: LocalizedStringKey
    let value: String
    var tint: Color?

    var body: some View {
        ViewThatFits(in: .horizontal) {
            LabeledContent {
                amount.fixedSize(horizontal: true, vertical: true)
            } label: {
                caption.fixedSize(horizontal: true, vertical: true)
            }
            VStack(alignment: .leading, spacing: Measure.micro) {
                caption
                amount
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }

    private var caption: some View {
        Text(label).font(.subheadline).foregroundStyle(brand.ink2)
    }

    private var amount: some View {
        Text(verbatim: value).font(.body.weight(.semibold).monospacedDigit()).foregroundStyle(tint ?? brand.ink)
    }
}
