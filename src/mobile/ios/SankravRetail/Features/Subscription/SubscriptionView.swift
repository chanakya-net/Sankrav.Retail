import SwiftUI

struct SubscriptionView: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let state: SubscriptionViewState
    let isOwner: Bool
    let wideBody: Bool
    let onRefresh: () -> Void
    let onToggleDetails: () -> Void

    var body: some View {
        VStack(spacing: Measure.none) {
            header
            if state.loading {
                ProgressView()
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, Measure.micro)
            }
            if let status = state.status {
                if wideBody {
                    wideContent(status)
                } else {
                    compactContent(status)
                }
            } else {
                emptyOrErrorBody
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .task(id: state.authority) {
            guard let end = SubscriptionFormat.parseISO(state.authority?.validUntil) else { return }
            let wait = end.timeIntervalSinceNow
            guard wait > 0 else { return }
            try? await Task.sleep(for: .seconds(wait))
            if !Task.isCancelled { onRefresh() }
        }
    }

    private var header: some View {
        HStack(spacing: Measure.small) {
            VStack(alignment: .leading, spacing: Measure.none) {
                Heading("nav_subscription")
                Text("sub_shop_desc")
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.muted)
                    .lineLimit(2)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            if let status = state.status {
                StatusPillBadge(
                    key: SubscriptionFormat.stateLabel(status.state),
                    tone: SubscriptionFormat.stateTone(status.state)
                )
            }
            Button(action: onRefresh) {
                Image(systemName: "arrow.clockwise")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
                    .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    .contentShape(Rectangle())
            }
            .disabled(state.loading)
            .accessibilityLabel(Text("sub_refresh"))
            .accessibilityIdentifier("subscription-refresh")
        }
        .modifier(TopBarSurface())
    }

    private var emptyOrErrorBody: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                if let errorKey = state.errorKey {
                    Notice(key: errorKey, tone: .error)
                    SecondaryAction("sub_refresh", action: onRefresh)
                } else {
                    GroupedSection {
                        ProgressView("loading")
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, Measure.regular)
                    }
                }
            }
            .padding(Measure.regular)
        }
    }

    private func compactContent(_ status: ShopSubscriptionStatusDTO) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                if let errorKey = state.errorKey { Notice(key: errorKey, tone: .attention) }
                suspensionNotice(status)
                summaryCard(status)
                timelineCard(status)
                tradingAuthorityCard
                termDatesCard(status)
                syncDetailsCard(status)
            }
            .padding(Measure.regular)
        }
        .refreshable { onRefresh() }
    }

    private func wideContent(_ status: ShopSubscriptionStatusDTO) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                if let errorKey = state.errorKey { Notice(key: errorKey, tone: .attention) }
                suspensionNotice(status)
                HStack(alignment: .top, spacing: Measure.hingeGap) {
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        summaryCard(status)
                        tradingAuthorityCard
                    }
                    .frame(maxWidth: .infinity)
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        timelineCard(status)
                        termDatesCard(status)
                        syncDetailsCard(status)
                    }
                    .frame(maxWidth: .infinity)
                }
            }
            .padding(Measure.regular)
        }
        .refreshable { onRefresh() }
    }

    @ViewBuilder private func suspensionNotice(_ status: ShopSubscriptionStatusDTO) -> some View {
        if let enforced = status.enforcedSuspensionMode?.nonempty {
            let key =
                enforced.caseInsensitiveCompare("Security") == .orderedSame
                ? "sub_suspension_security"
                : "sub_suspension_trading"
            Notice(key: key, tone: .error)
        }
        if let recorded = status.suspension, let mode = recorded.mode?.nonempty {
            let titleKey =
                mode.caseInsensitiveCompare("Security") == .orderedSame
                ? "sub_suspension_saved_security"
                : "sub_suspension_saved_trading"
            let effective = SubscriptionFormat.formatISTDateTime(recorded.effectiveAt)
            GroupedSection {
                Text(LocalizedStringKey(titleKey))
                    .font(DashboardTypeScale.sectionTitle)
                    .foregroundStyle(brand.ink)
                if let explanation = recorded.customerExplanation?.nonempty {
                    Text(verbatim: explanation)
                        .font(DashboardTypeScale.body)
                        .foregroundStyle(brand.ink)
                        .fixedSize(horizontal: false, vertical: true)
                }
                if !effective.isEmpty {
                    detailColumn(caption: "sub_starts_at", value: effective)
                }
            }
        }
    }

    private func summaryCard(_ status: ShopSubscriptionStatusDTO) -> some View {
        let progress = status.state == "Active" ? SubscriptionFormat.termProgress(status.term) : nil
        let remaining = status.state == "Active" ? SubscriptionFormat.daysRemaining(status) : nil
        let endDate = SubscriptionFormat.formatISTDate(SubscriptionFormat.summaryEndISO(status))
        let observe = status.observeOnly ?? false
        return GroupedSection {
            WrappingChipLayout(spacing: Measure.small) {
                StatusPillBadge(
                    key: SubscriptionFormat.stateLabel(status.state),
                    tone: SubscriptionFormat.stateTone(status.state)
                )
                if let basisKey = SubscriptionFormat.basisLabel(status.term?.basis) {
                    StatusPillBadge(key: basisKey, tone: .neutral)
                }
                StatusPillBadge(
                    key: observe ? "sub_enforcement_observe" : "sub_enforcement_enforced",
                    tone: observe ? .info : .success
                )
            }
            Text(LocalizedStringKey(SubscriptionFormat.headlineLabel(status)))
                .font(TypeScale.title3)
                .foregroundStyle(brand.ink)
            if !endDate.isEmpty {
                detailColumn(caption: "sub_valid_until", value: endDate)
            }
            if status.state == "PendingActivation" {
                Notice(key: isOwner ? "sub_renew_web" : "sub_no_plan_member", tone: .information)
            }
            if let progress {
                termProgressBar(fraction: progress)
            }
            summaryFacts(status, remaining: remaining)
        }
    }

    private func termProgressBar(fraction: Double) -> some View {
        ProgressView(value: min(max(fraction, 0), 1))
            .progressViewStyle(.linear)
            .tint(brand.primary)
    }

    @ViewBuilder private func summaryFacts(_ status: ShopSubscriptionStatusDTO, remaining: Int?) -> some View {
        let shops = status.term?.purchasedCapacity.map(String.init)
        let members = status.term?.memberAllowance.map(String.init)
        let thirdCaption = isOwner ? "billing_account" : "sub_valid_until"
        let thirdValue =
            isOwner
            ? state.billingAccountName
            : SubscriptionFormat.formatISTDate(SubscriptionFormat.summaryEndISO(status)).nonempty
        SectionDivider()
        let threeMin = Measure.factsThreeColMin * textSize.approximateScale
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .top, spacing: Measure.regular) {
                factCell(caption: "sub_shops_covered", value: shops).frame(maxWidth: .infinity, alignment: .leading)
                factCell(caption: "sub_members_allowed", value: members).frame(maxWidth: .infinity, alignment: .leading)
                factCell(caption: thirdCaption, value: thirdValue).frame(maxWidth: .infinity, alignment: .leading)
            }
            .frame(minWidth: threeMin)
            VStack(alignment: .leading, spacing: Measure.small) {
                HStack(alignment: .top, spacing: Measure.regular) {
                    factCell(caption: "sub_shops_covered", value: shops).frame(maxWidth: .infinity, alignment: .leading)
                    factCell(caption: "sub_members_allowed", value: members)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                factCell(caption: thirdCaption, value: thirdValue)
            }
        }
        if let remaining, remaining > 0 {
            let paid = SubscriptionFormat.formatISTDateTime(SubscriptionFormat.paidEndISO(status.term))
            if !paid.isEmpty {
                detailColumn(caption: "sub_paid_through", value: paid)
            }
        }
    }

    private func factCell(caption: String, value: String?) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(LocalizedStringKey(caption))
                .font(DashboardTypeScale.body)
                .foregroundStyle(brand.muted)
            if let value, !value.isEmpty {
                Text(verbatim: value)
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
            } else {
                Text("sub_not_recorded")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
            }
        }
    }

    private func detailColumn(caption: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(LocalizedStringKey(caption))
                .font(DashboardTypeScale.body)
                .foregroundStyle(brand.muted)
            Text(verbatim: value)
                .font(TypeScale.headline)
                .foregroundStyle(brand.ink)
        }
    }

    @ViewBuilder private func timelineCard(_ status: ShopSubscriptionStatusDTO) -> some View {
        let steps = SubscriptionFormat.timelineSteps(status, isOwner: isOwner)
        if !steps.isEmpty {
            GroupedSection {
                Text("sub_timeline_heading")
                    .font(DashboardTypeScale.sectionTitle)
                    .foregroundStyle(brand.ink)
                ForEach(Array(steps.enumerated()), id: \.offset) { _, step in
                    HStack(alignment: .top, spacing: Measure.small) {
                        Circle()
                            .fill(step.active ? brand.primary : brand.borderStrong)
                            .frame(width: Measure.timelineDot, height: Measure.timelineDot)
                            .padding(.top, Measure.micro)
                        VStack(alignment: .leading, spacing: Measure.micro) {
                            Text(LocalizedStringKey(step.heading))
                                .font(DashboardTypeScale.microStrong)
                                .foregroundStyle(brand.muted)
                            Text(LocalizedStringKey(step.body))
                                .font(DashboardTypeScale.body)
                                .foregroundStyle(brand.ink)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                }
            }
        }
    }

    private var tradingAuthorityCard: some View {
        GroupedSection {
            Text("sub_authority_heading")
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.ink)
            Text("sub_zone")
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
            if let authority = state.authority,
                let verified = SubscriptionFormat.parseISO(authority.authorityVerifiedAt),
                let end = SubscriptionFormat.parseISO(authority.validUntil), verified <= .now, end > .now
            {
                Notice(key: authority.enforced ? "sub_enforced" : "sub_observe_only", tone: .success)
                let until = SubscriptionFormat.formatISTDateTime(authority.validUntil)
                if !until.isEmpty {
                    detailColumn(caption: "sub_valid_until", value: until)
                }
            } else {
                Notice(key: state.authorityErrorKey ?? "sub_authority_unavailable", tone: .attention)
                if state.denialEnforced == false { Notice(key: "sub_observe_only") }
            }
        }
    }

    private func termDatesCard(_ status: ShopSubscriptionStatusDTO) -> some View {
        let term = status.term
        let endKey =
            switch term?.basis {
            case "Trial": "trial_deadline"
            case "Complimentary": "sub_courtesy_ends"
            default: "sub_paid_through"
            }
        let starts = SubscriptionFormat.formatISTDateTime(term?.startsAt)
        let ends = SubscriptionFormat.formatISTDateTime(SubscriptionFormat.paidEndISO(term))
        let grace = SubscriptionFormat.formatISTDateTime(term?.graceEndsAt)
        let price = SubscriptionFormat.formatPaisePrice(term?.commercial)
        return GroupedSection {
            Text("sub_heading")
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.ink)
            factRow(caption: "sub_starts_at", value: starts.nonempty, fallback: "sub_not_recorded")
            SectionDivider()
            factRow(caption: endKey, value: ends.nonempty, fallback: "sub_not_recorded")
            SectionDivider()
            factRow(caption: "sub_grace_ends", value: grace.nonempty, fallback: "sub_no_grace")
            SectionDivider()
            factRow(caption: "sub_price", value: price.nonempty, fallback: "sub_not_recorded")
            SectionDivider()
            factRow(caption: "sub_timezone", value: nil, fallback: "sub_zone")
        }
    }

    private func factRow(caption: String, value: String?, fallback: String) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(LocalizedStringKey(caption))
                .font(DashboardTypeScale.body)
                .foregroundStyle(brand.muted)
            if let value {
                Text(verbatim: value)
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
            } else {
                Text(LocalizedStringKey(fallback))
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
            }
        }
    }

    private func syncDetailsCard(_ status: ShopSubscriptionStatusDTO) -> some View {
        let syncState = status.synchronization?.state?.nonempty ?? status.entitlementSynchronization
        let expanded = Binding<Bool>(
            get: { state.detailsExpanded },
            set: { next in if next != state.detailsExpanded { onToggleDetails() } }
        )
        return GroupedSection {
            DisclosureGroup(isExpanded: expanded) {
                let sync = status.synchronization
                let last = SubscriptionFormat.formatISTDateTime(sync?.lastSynchronizedAt)
                VStack(alignment: .leading, spacing: Measure.small) {
                    SectionDivider()
                    factRow(caption: "sub_sync_delivery", value: sync?.delivery?.nonempty, fallback: "sub_not_recorded")
                    SectionDivider()
                    factRow(caption: "sub_sync_last", value: last.nonempty, fallback: "sub_not_recorded")
                }
                .padding(.top, Measure.small)
            } label: {
                HStack(spacing: Measure.small) {
                    Text("sub_sync_heading")
                        .font(DashboardTypeScale.sectionTitle)
                        .foregroundStyle(brand.ink)
                        .frame(maxWidth: .infinity, alignment: .leading)
                    StatusPillBadge(
                        key: SubscriptionFormat.syncLabel(syncState),
                        tone: syncState == "Applied" ? .success : .warning
                    )
                }
            }
            .tint(brand.muted)
        }
    }
}
