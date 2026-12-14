enum TrialReason {
    static func key(_ value: String?) -> String {
        switch value {
        case "PolicyChanged": "trial_changed"
        case "AlreadyUsed": "trial_used"
        case "CoverageExists": "trial_covered"
        case "PolicyUnavailable": "trial_unavailable"
        case "AffiliationRequired": "trial_affiliation"
        case "MemberCap": "trial_member_limit"
        case "AccountCap": "trial_account_limit"
        case "ConsentOutsideWindow": "trial_outside"
        default: "trial_ineligible"
        }
    }
}
