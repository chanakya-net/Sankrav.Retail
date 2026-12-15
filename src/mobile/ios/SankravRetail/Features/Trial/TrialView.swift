import SwiftUI

struct TrialView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand

    var body: some View {
        if let account = model.account, let shop = account.shop {
            let restriction = IssuanceRestriction.reason(account, reservation: nil)
            if case .affiliation = model.trial {
                Label {
                    Text(verbatim: shop.shopName)
                        .fixedSize(horizontal: false, vertical: true)
                } icon: {
                    Image(systemName: "storefront")
                }
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                trialContent
                SectionDivider()
                Text(LocalizedStringKey(restriction.rawValue))
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            } else {
                Text(verbatim: shop.shopName)
                    .font(TypeScale.heading)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityAddTraits(.isHeader)
                trialContent
                Notice(key: restriction.rawValue, tone: .information)
            }
        }
    }

    @ViewBuilder private var trialContent: some View {
        switch model.trial {
        case .affiliation(let state): AffiliationView(state: state)
        case .loading:
            if model.busy {
                GroupedSection {
                    ProgressView("loading")
                        .frame(maxWidth: .infinity)
                        .padding(.vertical, Measure.regular)
                }
            } else {
                refresh
            }
        case .eligible(let preview, let policy):
            terms(preview, policy)
        case .ineligible(let reason):
            Notice(key: TrialReason.key(reason), tone: .attention)
            refresh
        case .pending(let deadline):
            Notice(key: "trial_pending", tone: .attention)
            if let deadline { GroupedRows { date("trial_deadline", deadline) } }
            refresh
        case .active(let end):
            Notice(key: "sub_state_active", tone: .success)
            GroupedRows { date("sub_valid_until", end) }
            refresh
        case .review(let reason):
            Notice(key: "trial_review", tone: .attention)
            if reason != nil {
                GroupedSection {
                    Text(LocalizedStringKey(TrialReason.key(reason)))
                        .foregroundStyle(brand.ink2)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            refresh
        case .denied:
            Notice(key: "trial_owner", tone: .attention)
            refresh
        case .uncertain:
            Notice(key: "trial_unknown", tone: .attention)
            MainAction("trial_retry", action: model.retryTrial)
            refresh
        }
    }

    private var refresh: some View {
        LinkAction("refresh", action: model.refreshTrial)
    }

    @ViewBuilder private func terms(_ preview: TrialPreview, _ policy: TrialPolicy) -> some View {
        @Bindable var state = model
        if policy.developmentFixture { Notice(key: "trial_fixture", tone: .attention) }
        HighlightCard {
            Text("trial_title")
                .font(TypeScale.title3)
                .foregroundStyle(brand.ink)
                .fixedSize(horizontal: false, vertical: true)
            Text("trial_capabilities")
                .font(TypeScale.body)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
            Notice(key: "trial_no_charge", tone: .success)
        }
        AdaptiveRow(split: .trialColumns) {
            GroupedRows(header: "trial_terms") {
                Fact(key: "trial_terms") {
                    Text(verbatim: "\(policy.termsVersion) (\(policy.policyRevision))")
                }
                if let members = preview.activeMembers {
                    Fact(key: "trial_member_cap") {
                        Text(verbatim: "\(members) / \(policy.memberCap)")
                    }
                }
                Fact(key: "trial_account_cap") { Text(policy.accountTrialCap, format: .number) }
                date("trial_end", preview.prospectiveEnd)
            }
            GroupedSection {
                Toggle("trial_accept", isOn: $state.consent)
                    .toggleStyle(.switch)
                    .frame(minHeight: Measure.touch)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityIdentifier("trial_accept")
                MainAction("trial_start", action: model.acceptTrial).disabled(!model.consent)
            }
        }
    }

    private func date(_ key: String, _ instant: Date) -> some View {
        Fact(key: key) {
            Text(instant, format: .dateTime.day().month(.wide).year().hour().minute().timeZone())
                .environment(\.timeZone, TimeZone(identifier: "Asia/Kolkata") ?? .gmt)
                .monospacedDigit()
        }
    }
}
