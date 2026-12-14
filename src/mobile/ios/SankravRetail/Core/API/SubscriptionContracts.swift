import Foundation

enum AttentionLevel: Equatable, Sendable {
    case none
    case warning
    case danger
}

enum SubscriptionTone: Equatable, Sendable {
    case success
    case warning
    case danger
    case info
    case neutral
}

struct SubscriptionCommercialDTO: Decodable, Equatable, Sendable {
    let pricePaise: Int64?
    let currency: String?
    let planVersionId: String?
}

struct SubscriptionTermDTO: Decodable, Equatable, Sendable {
    let termId: String?
    let state: String?
    let evidenceState: String?
    let basis: String?
    let billingPeriod: String?
    let timeZone: String?
    let startsAt: String?
    let paidThrough: String?
    let graceEndsAt: String?
    let accessEndsAt: String?
    let nextDeadline: String?
    let nextPeriodEndsAt: String?
    let coverageMode: String?
    let purchasedCapacity: Int?
    let memberAllowance: Int?
    let commercial: SubscriptionCommercialDTO?
}

struct SubscriptionSuspensionDTO: Decodable, Equatable, Sendable {
    let mode: String?
    let effectiveAt: String?
    let customerExplanation: String?
}

struct SubscriptionSyncDTO: Decodable, Equatable, Sendable {
    let state: String?
    let delivery: String?
    let savedAccountRevision: Int64?
    let savedShopRevision: Int64?
    let appliedAccountRevision: Int64?
    let appliedShopRevision: Int64?
    let lastSynchronizedAt: String?
    let attention: String?
}

struct ShopSubscriptionStatusDTO: Decodable, Equatable, Sendable {
    let schemaVersion: Int?
    let shopId: String?
    let evaluatedAt: String?
    let state: String
    let term: SubscriptionTermDTO?
    let accountId: String?
    let closedAt: String?
    let observeOnly: Bool?
    let enforcedSuspensionMode: String?
    let suspension: SubscriptionSuspensionDTO?
    let entitlementSynchronization: String?
    let synchronization: SubscriptionSyncDTO?
}

struct ShopTradingAuthorityDTO: Decodable, Equatable, Sendable {
    let schemaVersion: Int?
    let shopId: String?
    let authorityVerifiedAt: String?
    let validUntil: String?
    let enforced: Bool
}

struct SubscriptionViewState: Equatable, Sendable {
    var loading = false
    var loaded = false
    var status: ShopSubscriptionStatusDTO?
    var authority: ShopTradingAuthorityDTO?
    var billingAccountName: String?
    var errorKey: String?
    var authorityErrorKey: String?
    var denialEnforced: Bool?
    var detailsExpanded = false

    var needsAttention: Bool {
        if authorityErrorKey != nil || errorKey != nil { return true }
        guard let status else { return false }
        if let sync = status.entitlementSynchronization, ["Pending", "NeedsReview"].contains(sync) { return true }
        if status.closedAt != nil { return true }
        let flagged = ["Grace", "Expired", "Suspended", "PendingActivation", "NeedsReview", "EvidenceIncomplete"]
        return flagged.contains(status.state) || status.enforcedSuspensionMode != nil
    }

    var isCritical: Bool {
        guard let status else { return false }
        return denialEnforced == true || status.closedAt != nil
            || ["Expired", "Suspended", "NeedsReview"].contains(status.state)
            || status.enforcedSuspensionMode != nil
    }

    var attention: AttentionLevel {
        if isCritical { return .danger }
        if needsAttention { return .warning }
        return .none
    }
}

enum SubscriptionFormat {
    private static let istZone = TimeZone(identifier: "Asia/Kolkata") ?? .gmt

    static func parseISO(_ raw: String?) -> Date? {
        guard let raw, !raw.trimmed.isEmpty else { return nil }
        if let date = try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(raw) {
            return date
        }
        return try? Date.ISO8601FormatStyle().parse(raw)
    }

    static func formatISTDate(_ raw: String?) -> String {
        guard let date = parseISO(raw) else { return "" }
        let formatter = DateFormatter()
        formatter.locale = .retailDisplay
        formatter.timeZone = istZone
        formatter.dateFormat = "dd MMM yyyy"
        return formatter.string(from: date)
    }

    static func formatISTDateTime(_ raw: String?) -> String {
        guard let date = parseISO(raw) else { return "" }
        let formatter = DateFormatter()
        formatter.locale = .retailDisplay
        formatter.timeZone = istZone
        formatter.dateFormat = "dd MMM yyyy, hh:mm a 'IST'"
        return formatter.string(from: date)
    }

    static func paidEndISO(_ term: SubscriptionTermDTO?) -> String? {
        term?.paidThrough?.nonempty ?? term?.accessEndsAt?.nonempty
    }

    static func summaryEndISO(_ status: ShopSubscriptionStatusDTO) -> String? {
        if status.state == "Grace" {
            return status.term?.graceEndsAt?.nonempty ?? status.term?.accessEndsAt?.nonempty
                ?? status.term?.paidThrough?.nonempty
        }
        return paidEndISO(status.term)
    }

    static func termProgress(_ term: SubscriptionTermDTO?, now: Date = .now) -> Double? {
        guard let term, let start = parseISO(term.startsAt),
            let end = parseISO(paidEndISO(term)),
            end > start
        else { return nil }
        let total = end.timeIntervalSince(start)
        let elapsed = now.timeIntervalSince(start)
        return min(max(elapsed / total, 0), 1)
    }

    static func daysRemaining(_ status: ShopSubscriptionStatusDTO, now: Date = .now) -> Int? {
        guard let end = parseISO(summaryEndISO(status)) else { return nil }
        let seconds = end.timeIntervalSince(now)
        return seconds > 0 ? Int(ceil(seconds / 86_400)) : 0
    }

    static func formatPaisePrice(_ commercial: SubscriptionCommercialDTO?) -> String {
        guard let paise = commercial?.pricePaise else { return "" }
        let rupees = Decimal(paise) / Decimal(100)
        let formatter = NumberFormatter()
        formatter.locale = .retailDisplay
        formatter.numberStyle = .currency
        formatter.currencyCode = commercial?.currency?.nonempty ?? "INR"
        formatter.maximumFractionDigits = (paise % 100 == 0) ? 0 : 2
        return formatter.string(from: NSDecimalNumber(decimal: rupees)) ?? ""
    }

    static func stateLabel(_ state: String) -> String {
        switch state {
        case "PendingActivation": "sub_state_pending"
        case "Scheduled": "sub_state_scheduled"
        case "Active": "sub_state_active"
        case "Grace": "sub_state_grace"
        case "Expired": "sub_state_expired"
        case "Suspended": "sub_state_suspended"
        case "EvidenceIncomplete": "sub_state_incomplete"
        case "NeedsReview": "sub_state_review"
        default: "sub_state_pending"
        }
    }

    static func stateTone(_ state: String) -> SubscriptionTone {
        switch state {
        case "Active": .success
        case "Grace", "EvidenceIncomplete": .warning
        case "Expired", "Suspended", "NeedsReview": .danger
        case "Scheduled", "PendingActivation": .info
        default: .neutral
        }
    }

    static func basisLabel(_ basis: String?) -> String? {
        switch basis {
        case "Paid": "sub_basis_paid"
        case "Trial": "sub_basis_trial"
        case "Complimentary": "sub_basis_complimentary"
        case "Temporary": "sub_basis_temporary"
        default: nil
        }
    }

    static func headlineLabel(_ status: ShopSubscriptionStatusDTO) -> String {
        switch status.state {
        case "PendingActivation": "sub_no_plan_heading"
        case "Grace": "sub_grace_heading"
        case "Expired": "sub_expired_heading"
        case "Suspended": "sub_suspended_heading"
        default: basisLabel(status.term?.basis) ?? stateLabel(status.state)
        }
    }

    static func syncLabel(_ syncState: String?) -> String {
        switch syncState {
        case "Applied": "sub_sync_applied"
        case "NeedsReview": "sub_sync_review"
        default: "sub_sync_pending"
        }
    }

    struct TimelineStep: Equatable, Sendable {
        let heading: String
        let body: String
        let active: Bool
    }

    static func timelineSteps(_ status: ShopSubscriptionStatusDTO, isOwner: Bool) -> [TimelineStep] {
        if status.closedAt?.nonempty != nil
            || status.enforcedSuspensionMode?.nonempty != nil
            || status.state == "Suspended"
        {
            return []
        }
        switch status.state {
        case "Active":
            let isTrial = status.term?.basis == "Trial"
            return [
                TimelineStep(heading: "sub_timeline_today", body: "sub_state_active", active: true),
                TimelineStep(
                    heading: "sub_valid_until",
                    body: isTrial ? "sub_timeline_trial_by" : "sub_timeline_paid_by",
                    active: false
                ),
                TimelineStep(
                    heading: "sub_grace_ends",
                    body: isTrial ? "sub_timeline_trial_after" : "sub_timeline_paid_after",
                    active: false
                ),
            ]
        case "Grace":
            return [
                TimelineStep(heading: "sub_timeline_today", body: "sub_timeline_grace_by", active: true),
                TimelineStep(heading: "sub_grace_ends", body: "sub_timeline_grace_after", active: false),
            ]
        case "Expired":
            return [
                TimelineStep(heading: "sub_timeline_what_works", body: "sub_timeline_expired_works", active: true),
                TimelineStep(
                    heading: "sub_timeline_next_step",
                    body: isOwner ? "sub_renew_web" : "sub_timeline_expired_member",
                    active: false
                ),
            ]
        default:
            return [
                TimelineStep(heading: "sub_timeline_today", body: "sub_timeline_pending_today", active: true),
                TimelineStep(heading: "sub_timeline_what_works", body: "sub_timeline_pending_works", active: false),
            ]
        }
    }
}
