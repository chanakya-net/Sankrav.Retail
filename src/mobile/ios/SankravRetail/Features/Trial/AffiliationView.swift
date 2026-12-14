import SwiftUI

struct AffiliationView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let state: LinkState

    var body: some View {
        Text("affiliation_consent")
            .font(TypeScale.title3)
            .foregroundStyle(brand.ink)
            .fixedSize(horizontal: false, vertical: true)
        switch state {
        case .accounts(let accounts):
            choices(accounts)
        case .confirm(let account):
            GroupedRows(header: "billing_account") {
                Fact(key: "billing_account") { Text(verbatim: account.name) }
            }
            Notice(key: "affiliation_none")
            MainAction("affiliation_request") { model.link(.request(account)) }
        case .consent(let detail):
            consent(detail)
        case .interrupted(let intent):
            Notice(key: "affiliation_pending", tone: .attention)
            retryDetails(intent.action)
            MainAction("retry") { model.link(intent.action) }
        case .awaitingConsentRead: Notice(key: "affiliation_pending", tone: .attention)
        case .review:
            Notice(key: "affiliation_review", tone: .attention)
        case .applied:
            Notice(key: "affiliation_applied", tone: .success)
        }
        LinkAction("affiliation_refresh", action: model.refreshTrial)
    }

    @ViewBuilder private func retryDetails(_ action: BillingAction) -> some View {
        switch action {
        case .create(let name):
            Fact(key: "billing_create") { Text(verbatim: name) }
        case .request(let account):
            Fact(key: "affiliation_request") { Text(verbatim: account.name) }
        case .decide(let request, let decision):
            let label =
                switch decision {
                case .grant: "affiliation_grant"
                case .accept: "affiliation_accept"
                case .revoke: "affiliation_revoke"
                }
            Fact(key: label) { Text(verbatim: request.accountName) }
        }
    }

    @ViewBuilder private func choices(_ accounts: [BillingAccount]) -> some View {
        Notice(key: "trial_affiliation")
        if !accounts.isEmpty {
            AdaptiveRow(split: .equal) {
                GroupedRows(header: "billing_choose") {
                    ForEach(accounts) { account in
                        Button {
                            model.selectBilling(account)
                        } label: {
                            HStack(spacing: Measure.small) {
                                Text(verbatim: account.name)
                                    .font(TypeScale.body)
                                    .foregroundStyle(brand.ink)
                                    .fixedSize(horizontal: false, vertical: true)
                                Spacer(minLength: Measure.small)
                                Image(systemName: "chevron.forward")
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                    .accessibilityHidden(true)
                            }
                            .frame(minHeight: Measure.touch)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .contentShape(Rectangle())
                        }
                    }
                }
                newBillingAccount
            }
        } else {
            newBillingAccount
        }
    }

    @ViewBuilder private var newBillingAccount: some View {
        @Bindable var state = model
        GroupedSection(header: "billing_create") {
            FormField(key: "billing_name", value: $state.billingName, contentType: .organizationName)
            MainAction("billing_create") { model.link(.create(model.billingName)) }
                .disabled(model.billingName.trimmed.isEmpty)
        }
    }

    @ViewBuilder private func consent(_ detail: LinkConsent) -> some View {
        GroupedRows(header: "affiliation_consent") {
            Fact(key: "billing_account") { Text(verbatim: detail.request.accountName) }
            Fact(key: "shop_name") { Text(verbatim: detail.shopName) }
            Text(verbatim: detail.ownerName)
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
        Notice(key: "affiliation_none")
        switch detail.status {
        case "AwaitingConsent":
            Notice(key: "affiliation_waiting")
            MainAction("affiliation_grant") { model.link(.decide(detail.request, .grant)) }
        case "Granted":
            Notice(key: "affiliation_granted")
            MainAction("affiliation_accept") { model.link(.decide(detail.request, .accept)) }
            LinkAction("affiliation_revoke") { model.link(.decide(detail.request, .revoke)) }
        case "Accepted":
            Notice(key: "affiliation_pending", tone: .attention)
        default:
            Notice(key: "affiliation_review", tone: .attention)
        }
    }
}
