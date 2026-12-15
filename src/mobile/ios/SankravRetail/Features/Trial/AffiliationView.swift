import SwiftUI

extension LinkState {
    var heading: String {
        switch self {
        case .accounts(let accounts): accounts.isEmpty ? "billing_create_title" : "billing_choose"
        case .confirm: "billing_link_shop"
        case .review, .applied: "billing_account"
        case .consent(let detail):
            switch detail.status {
            case "AwaitingConsent": "affiliation_waiting"
            case "Granted": "affiliation_granted"
            case "Accepted": "affiliation_pending"
            default: "billing_account"
            }
        case .interrupted(let intent):
            switch intent.action {
            case .create: "billing_create_title"
            case .request: "affiliation_request"
            case .decide: "affiliation_consent"
            }
        case .awaitingConsentRead: "affiliation_consent"
        }
    }
}

struct AffiliationView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let state: LinkState

    var body: some View {
        Heading(state.heading)
        switch state {
        case .accounts(let accounts):
            choices(accounts)
        case .confirm(let account):
            permissionNote
            linkDetails(account.name, shop: model.account?.shop?.shopName)
            MainAction("affiliation_request") { model.link(.request(account)) }
        case .consent(let detail):
            consent(detail)
        case .interrupted(let intent):
            Notice(key: "billing_unconfirmed", tone: .attention)
            GroupedRows { retryDetails(intent.action) }
            MainAction("retry") { model.link(intent.action) }
        case .awaitingConsentRead:
            Notice(key: "billing_unconfirmed", tone: .attention)
        case .review:
            Notice(key: "affiliation_review", tone: .attention)
        case .applied:
            Notice(key: "affiliation_applied", tone: .success)
            coverageNote
        }
        if refreshOnly {
            MainAction("affiliation_refresh", action: model.refreshTrial)
        } else {
            LinkAction("affiliation_refresh", action: model.refreshTrial)
        }
    }

    private var refreshOnly: Bool {
        switch state {
        case .awaitingConsentRead, .review, .applied: true
        case .consent(let detail):
            !LinkDecision.grant.allowed(for: detail.status) && !LinkDecision.accept.allowed(for: detail.status)
        case .accounts, .confirm, .interrupted: false
        }
    }

    @ViewBuilder private func retryDetails(_ action: BillingAction) -> some View {
        switch action {
        case .create(let name):
            Fact(key: "billing_account") { Text(verbatim: name) }
        case .request(let account):
            Fact(key: "billing_account") { Text(verbatim: account.name) }
            if let shop = model.account?.shop { Fact(key: "shop_name") { Text(verbatim: shop.shopName) } }
            coverageNote
        case .decide(let request, let decision):
            let label =
                switch decision {
                case .grant: "affiliation_grant"
                case .accept: "affiliation_accept"
                case .revoke: "affiliation_revoke"
                }
            Fact(key: label) { Text(verbatim: request.accountName) }
            if let shop = model.account?.shop { Fact(key: "shop_name") { Text(verbatim: shop.shopName) } }
        }
    }

    @ViewBuilder private func choices(_ accounts: [BillingAccount]) -> some View {
        if accounts.isEmpty {
            newBillingAccount()
        } else {
            AdaptiveRow(split: .equal) {
                GroupedRows {
                    ForEach(accounts) { account in
                        Button {
                            model.selectBilling(account)
                        } label: {
                            HStack(spacing: Measure.small) {
                                VStack(alignment: .leading, spacing: Measure.micro) {
                                    Text(verbatim: account.name)
                                        .font(.headline)
                                        .foregroundStyle(brand.ink)
                                    Text(
                                        LocalizedStringKey(
                                            account.role == "Owner" ? "billing_owner_role" : "billing_manager_role"
                                        )
                                    )
                                    .font(.subheadline)
                                    .foregroundStyle(brand.muted)
                                }
                                .fixedSize(horizontal: false, vertical: true)
                                .multilineTextAlignment(.leading)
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
                        .buttonStyle(.plain)
                    }
                }
                newBillingAccount(header: "billing_another")
            }
        }
    }

    private func newBillingAccount(header: String? = nil) -> some View {
        @Bindable var state = model
        return GroupedSection(header: header) {
            FormField(key: "billing_name", value: $state.billingName, contentType: .organizationName)
            Text("billing_create_hint")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.muted)
                .fixedSize(horizontal: false, vertical: true)
            MainAction("billing_create") { model.link(.create(model.billingName)) }
                .disabled(model.billingName.trimmed.isEmpty)
        }
    }

    private var permissionNote: some View {
        Text("billing_permission_hint")
            .font(TypeScale.subheadline)
            .foregroundStyle(brand.ink2)
            .fixedSize(horizontal: false, vertical: true)
    }

    private var coverageNote: some View {
        Text("affiliation_none")
            .font(TypeScale.subheadline)
            .foregroundStyle(brand.ink2)
            .fixedSize(horizontal: false, vertical: true)
    }

    private func linkDetails(_ name: String, shop: String?, owner: String? = nil) -> some View {
        GroupedRows {
            Fact(key: "billing_account") { Text(verbatim: name) }
            if let shop { Fact(key: "shop_name") { Text(verbatim: shop) } }
            if let owner { Fact(key: "billing_shop_owner") { Text(verbatim: owner) } }
            coverageNote
        }
    }

    @ViewBuilder private func consent(_ detail: LinkConsent) -> some View {
        if detail.status == "AwaitingConsent" { permissionNote }
        linkDetails(detail.request.accountName, shop: detail.shopName, owner: detail.ownerName)
        switch detail.status {
        case "AwaitingConsent":
            MainAction("affiliation_grant") { model.link(.decide(detail.request, .grant)) }
        case "Granted":
            MainAction("affiliation_accept") { model.link(.decide(detail.request, .accept)) }
            Button(role: .destructive) {
                model.link(.decide(detail.request, .revoke))
            } label: {
                Text("affiliation_revoke")
            }
            .buttonStyle(SecondaryActionStyle())
            .accessibilityIdentifier("affiliation_revoke")
        case "Accepted":
            EmptyView()
        default:
            Notice(key: "affiliation_review", tone: .attention)
        }
    }
}
