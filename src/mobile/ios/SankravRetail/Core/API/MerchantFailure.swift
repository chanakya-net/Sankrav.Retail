import Foundation

enum MerchantFailure: Error, Equatable {
    case rejected(status: Int, code: String?, retryAfter: Date?, enforced: Bool? = nil)
    case expired
    case offline
    case invalidResponse
    case storage
    case unconfigured
    case superseded
    case invalidInput
    case partyUncertain
    case shopUncertain
    case trialUncertain

    var retryAt: Date? {
        if case .rejected(_, _, let retry, _) = self { return retry }
        return nil
    }

    var message: String {
        switch self {
        case .expired: "session_expired"
        case .offline: "offline"
        case .storage: "storage_unavailable"
        case .partyUncertain: "party_save_unknown"
        case .shopUncertain: "shop_unknown"
        case .trialUncertain: "trial_unknown"
        case .invalidInput: "validation_failed"
        case .rejected(let status, let code, _, _): Self.rejection(status, code)
        case .unconfigured, .invalidResponse, .superseded: "error_generic"
        }
    }

    private static func rejection(_ status: Int, _ code: String?) -> String {
        if status == 429 { return "throttled" }
        switch code {
        case "Auth.InvalidChallenge": return "invalid_code"
        case "Auth.InvalidCredentials": return "invalid_credentials"
        case "Auth.UserLoginDisabled": return "login_disabled"
        case "Auth.PhoneDeliveryUnavailable", "Auth.PhoneEnrollmentUnavailable", "Auth.PhoneUnavailable":
            return "phone_unavailable"
        case "Auth.RecoverySupportRequired": return "recovery_required"
        case "Auth.InvalidEmail": return "invalid_email"
        case "Auth.EmailDeliveryUnavailable": return "email_unavailable"
        case "Auth.InvalidPhoneNumber": return "invalid_phone"
        case "Auth.SessionInvalidated", "Billing.SessionInvalid": return "session_expired"
        case "Shop.GstLookupPending": return "loading"
        case "Shop.GstLookupExpired": return "gst_expired"
        case "Shop.GstLookupUnavailable": return "gst_unavailable"
        case "Shop.GstNumberInvalid", "Shop.GstLookupInvalidGstin", "Shop.GstLookupNotFound": return "gst_invalid"
        case "Shop.SelectExistingShop": return "shop_recovery"
        case "Item.BarcodeAlreadyExists": return "product_barcode_taken"
        case "Item.NameAlreadyExists": return "product_name_taken"
        case "Trial.OwnerRequired": return "trial_owner"
        case "Trial.OperationPending": return "trial_pending"
        case "Trial.AcceptanceRequired": return "trial_changed"
        default: break
        }
        switch status {
        case 400, 422: return "validation_failed"
        case 401: return "invalid_credentials"
        case 403: return "access_denied"
        default: return "error_generic"
        }
    }
}
