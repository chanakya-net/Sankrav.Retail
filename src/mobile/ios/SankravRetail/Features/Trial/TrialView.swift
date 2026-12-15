import SwiftUI

struct TrialView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.isExpandedLayout) private var isExpanded

    var body: some View {
        if let account = model.account, let shop = account.shop {
            let restriction = IssuanceRestriction.reason(account, reservation: nil)
            if !isExpanded || model.trial.isLinkingAccount {
                Label {
                    Text(verbatim: shop.shopName)
                        .fixedSize(horizontal: false, vertical: true)
                } icon: {
                    Image(systemName: "storefront")
                }
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
            }
            trialContent
            SectionDivider()
            Text(LocalizedStringKey(restriction.rawValue))
                .font(TypeScale.footnote)
                .foregroundStyle(brand.muted)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    @ViewBuilder private var trialContent: some View {
        switch model.trial {
        case .affiliation(let state):
            AffiliationView(state: state)
        case .loading:
            if model.busy {
                ProgressView("loading")
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, Measure.regular)
            } else {
                refresh
            }
        case .eligible(let preview, let policy):
            terms(preview, policy)
        case .ineligible(let reason):
            Heading("trial_status")
            Notice(key: TrialReason.key(reason), tone: .attention)
            secondaryRefresh
        case .pending(let deadline):
            Heading("trial_pending")
            if let deadline { GroupedRows { date("trial_deadline", deadline) } }
            Text("trial_check_hint")
                .font(TypeScale.body)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
            refresh
        case .active(let end):
            Notice(key: "sub_state_active", tone: .success)
            GroupedRows { date("sub_valid_until", end) }
            refresh
        case .review(let reason):
            Heading("trial_review")
            if let reason { Notice(key: TrialReason.key(reason), tone: .attention) }
            refresh
        case .denied:
            Heading("trial_status")
            Notice(key: "trial_owner", tone: .attention)
            secondaryRefresh
        case .uncertain:
            Heading("trial_status")
            Notice(key: "trial_unknown", tone: .attention)
            MainAction("trial_retry", action: model.retryTrial)
            secondaryRefresh
        }
    }

    private var secondaryRefresh: some View {
        SecondaryAction("affiliation_refresh", action: model.refreshTrial)
            .accessibilityIdentifier("refresh")
    }

    private var refresh: some View {
        MainAction("affiliation_refresh", action: model.refreshTrial)
            .accessibilityIdentifier("refresh")
    }

    @ViewBuilder private func terms(_ preview: TrialPreview, _ policy: TrialPolicy) -> some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            Heading("trial_title")
            Text("trial_capabilities")
                .font(TypeScale.body)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
        if policy.developmentFixture { Notice(key: "trial_fixture", tone: .attention) }
        AdaptiveRow(split: .trialColumns) {
            GroupedRows {
                date("trial_end", preview.prospectiveEnd)
                if let members = preview.activeMembers {
                    Fact(key: "trial_member_cap") {
                        Text(verbatim: "\(members) / \(policy.memberCap)")
                            .monospacedDigit()
                    }
                }
                Fact(key: "trial_account_cap") { Text(policy.accountTrialCap, format: .number) }
                Fact(key: "trial_terms") {
                    Text(verbatim: "\(policy.termsVersion) (\(policy.policyRevision))")
                }
            }
            consent
        }
    }

    private var consent: some View {
        @Bindable var state = model
        return VStack(alignment: .leading, spacing: Measure.medium) {
            Text("trial_no_charge")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
            Toggle("trial_accept", isOn: $state.consent)
                .toggleStyle(.switch)
                .frame(minHeight: Measure.touch)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityIdentifier("trial_accept")
            MainAction("trial_start", action: model.acceptTrial)
                .disabled(!model.consent)
        }
    }

    private func date(_ key: String, _ instant: Date) -> some View {
        HStack(spacing: Measure.medium) {
            Image(systemName: "clock")
                .font(.title2)
                .foregroundStyle(brand.primaryInk)
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: Measure.micro) {
                Text(LocalizedStringKey(key))
                    .font(TypeScale.subheadline)
                    .foregroundStyle(brand.muted)
                Text(instant, format: .dateTime.day().month().year().hour().minute().timeZone())
                    .environment(\.timeZone, TimeZone(identifier: "Asia/Kolkata") ?? .gmt)
                    .font(TypeScale.headline)
                    .monospacedDigit()
            }
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .accessibilityElement(children: .combine)
    }
}

extension TrialState {
    var isLinkingAccount: Bool {
        if case .affiliation = self { return true }
        return false
    }

    var taskTitle: String {
        switch self {
        case .affiliation(let state): state.heading
        case .eligible: "trial_title"
        case .pending: "trial_pending"
        case .review: "trial_review"
        case .active: "sub_state_active"
        case .loading: "loading"
        case .ineligible, .uncertain, .denied: "trial_status"
        }
    }
}
