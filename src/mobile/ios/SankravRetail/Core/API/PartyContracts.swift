import Foundation

enum PartyConstants {
    static let maxCreditTermsDays = 365
    static let maxNameLength = 180
    static let maxSearchLength = 200
    static let rupeePrefix = "\u{20B9}"
}

struct CustomerDTO: Decodable, Equatable, Identifiable, Sendable {
    let customerId: String
    let name: String
    let phoneNumber: String
    let address: String?
    let isActive: Bool
    let creditLimit: Decimal
    let outstandingDue: Decimal?
    let gstin: String?
    let uin: String?
    let registrationType: String?
    let stateCode: String?
    let creditPolicyMode: String?
    let creditTermsDays: Int?

    var id: String { customerId }
}

struct SupplierDTO: Decodable, Equatable, Identifiable, Sendable {
    let supplierId: String
    let name: String
    let contactPersonName: String?
    let contactPersonPhone: String?
    let address: String?
    let city: String?
    let stateCode: String?
    let stateName: String?
    let pin: String?
    let isSystem: Bool?
    let registrationType: String?
    let gstin: String?
    let pan: String?
    let legalName: String?
    let isActive: Bool
    let isPreferred: Bool
    let balanceDue: Decimal

    var id: String { supplierId }
}

struct PartyGstAddressDTO: Decodable, Equatable, Sendable {
    let full: String?
    let city: String?
    let district: String?
    let state: String?
    let pincode: String?
}

struct PartyGstLookupDTO: Decodable, Equatable, Sendable {
    let gstin: String?
    let lookupId: String?
    let legalName: String?
    let tradeName: String?
    let status: String?
    let taxpayerType: String?
    let address: PartyGstAddressDTO?
    let retryAfterSeconds: Int?
}

enum PartyGstStep: Codable, Equatable, Sendable {
    case choice
    case lookup
    case form
}

enum CreditPolicyMode: String, Codable, CaseIterable, Equatable, Sendable {
    case noCredit = "NoCredit"
    case enforced = "Enforced"

    var labelKey: String {
        switch self {
        case .noCredit: "customer_credit_no"
        case .enforced: "customer_credit_enforced"
        }
    }

    var hintKey: String {
        switch self {
        case .noCredit: "customer_credit_no_hint"
        case .enforced: "customer_credit_enforced_hint"
        }
    }
}

enum CustomerRegType: String, Codable, CaseIterable, Equatable, Sendable {
    case automatic = ""
    case regular = "Regular"
    case composition = "Composition"
    case uin = "Uin"
    case sez = "Sez"

    var labelKey: String {
        switch self {
        case .automatic: "customer_gst_auto"
        case .regular: "supplier_gst_regular"
        case .composition: "supplier_gst_composition"
        case .uin: "supplier_gst_uin"
        case .sez: "supplier_gst_sez"
        }
    }
}

enum SupplierRegType: String, Codable, CaseIterable, Equatable, Sendable {
    case choose = ""
    case unregistered = "Unregistered"
    case regular = "Regular"
    case composition = "Composition"
    case sez = "Sez"
    case overseas = "Overseas"

    var labelKey: String {
        switch self {
        case .choose: "supplier_gst_type"
        case .unregistered: "supplier_gst_unregistered"
        case .regular: "supplier_gst_regular"
        case .composition: "supplier_gst_composition"
        case .sez: "supplier_gst_sez"
        case .overseas: "supplier_gst_overseas"
        }
    }

    var requiresGSTIN: Bool {
        self == .choose || self == .regular || self == .composition || self == .sez
    }
}

struct CustomerDraft: Codable, Equatable, Sendable {
    var step: PartyGstStep = .choice
    var registeredChoice: Bool?
    var lookupGstin = ""
    var lookupId: String?
    var lookupStatus: String?
    var lookupExpired = false
    var name = ""
    var phoneNumber = ""
    var address = ""
    var gstin = ""
    var registrationType: CustomerRegType = .automatic
    var stateCode = ""
    var creditPolicyMode: CreditPolicyMode = .noCredit
    var creditLimit = "0"
    var creditTermsDays = ""
    var isActive = true
    var alsoAddAsSupplier = false
    var supplierCity = ""
    var supplierPin = ""
    var prefillVersion = 0
}

struct SupplierDraft: Codable, Equatable, Sendable {
    var step: PartyGstStep = .choice
    var registeredChoice: Bool?
    var lookupGstin = ""
    var lookupId: String?
    var lookupStatus: String?
    var lookupExpired = false
    var name = ""
    var contactPersonName = ""
    var contactPersonPhone = ""
    var address = ""
    var city = ""
    var stateCode = ""
    var pin = ""
    var registrationType: SupplierRegType = .unregistered
    var gstin = ""
    var pan = ""
    var legalName = ""
    var isActive = true
    var isPreferred = false
    var alsoAddAsCustomer = false
    var prefillVersion = 0
}

extension SupplierDraft {
    // A pending draft from an older app may exceed the directory's search limit.
    var recoverySearch: String {
        let value = name.trimmed
        guard value.utf16.count > PartyConstants.maxSearchLength else { return value }
        var prefix = ""
        for character in value {
            if prefix.utf16.count + character.utf16.count > PartyConstants.maxSearchLength { break }
            prefix.append(character)
        }
        return prefix.trimmed
    }
}

struct PartiesState: Equatable, Sendable {
    var customerPage = 1
    var customerHasNext = false
    var customers: [CustomerDTO] = []
    var customersLoading = false
    var customersLoaded = false
    var customerSearch = ""
    var addingCustomer = false
    var customerDraft = CustomerDraft()
    var supplierPage = 1
    var supplierHasNext = false
    var suppliers: [SupplierDTO] = []
    var suppliersLoading = false
    var suppliersLoaded = false
    var supplierSearch = ""
    var addingSupplier = false
    var supplierDraft = SupplierDraft()
    var submitting = false
    var writing = false
    var pending: PartyKind?
    var throttled: [PartyOperation: Date] = [:]
    var errorKey: String?
}

struct AddCustomerPayload: Encodable, Sendable {
    let name: String
    let phoneNumber: String
    let address: String?
    let isActive: Bool
    let creditLimit: Decimal?
    let creditPolicyMode: String?
    let creditTermsDays: Int?
    let gstin: String?
    let uin: String?
    let registrationType: String?
    let stateCode: String?
    let gstLookupId: String?
    let alsoAddAsSupplier: Bool?
    let supplierCity: String?
    let supplierPin: String?
}

struct AddSupplierPayload: Encodable, Sendable {
    let name: String
    let contactPersonName: String?
    let contactPersonPhone: String?
    let address: String
    let city: String
    let stateCode: String?
    let pin: String
    let registrationType: String
    let gstin: String?
    let pan: String?
    let legalName: String?
    let gstLookupId: String?
    let isActive: Bool
    let isPreferred: Bool
    let alsoAddAsCustomer: Bool?
}

struct PartyGstLookupRequest: Encodable, Sendable {
    let gstin: String
    let partyType: String
}

enum PartyLogic {
    static func validateCustomer(_ draft: CustomerDraft, isOwner: Bool, canManageCredit: Bool) -> String? {
        if !(1...PartyConstants.maxNameLength).contains(draft.name.trimmed.utf16.count)
            || !GSTRegistration.validPhone(draft.phoneNumber)
        {
            return "validation_failed"
        }
        if let taxError = validateCustomerTax(draft) { return taxError }
        if canManageCredit, draft.creditPolicyMode == .enforced, let creditError = validateCustomerCredit(draft) {
            return creditError
        }
        let alsoSupplier = isOwner && draft.alsoAddAsSupplier && draft.registrationType != .uin
        if alsoSupplier {
            let missing =
                draft.address.trimmed.isEmpty || draft.stateCode.trimmed.isEmpty
                || draft.supplierCity.trimmed.isEmpty || draft.supplierPin.trimmed.isEmpty
            if missing { return "validation_failed" }
        }
        return nil
    }

    private static func validateCustomerTax(_ draft: CustomerDraft) -> String? {
        let taxId = draft.gstin.trimmed.uppercased()
        if draft.registeredChoice == true && (taxId.isEmpty || draft.registrationType == .automatic) {
            return "gst_invalid"
        }
        guard !taxId.isEmpty else { return draft.registrationType == .automatic ? nil : "gst_invalid" }
        let valid = draft.registrationType == .uin ? GSTRegistration.validUIN(taxId) : GSTRegistration.valid(taxId)
        guard valid else { return "gst_invalid" }
        let state = draft.stateCode.trimmed
        if !state.isEmpty && String(taxId.prefix(2)) != state { return "customer_gst_state_mismatch" }
        return nil
    }

    private static func validateCustomerCredit(_ draft: CustomerDraft) -> String? {
        guard let paise = GSTRegistration.parseCreditLimitPaise(draft.creditLimit) else {
            return "validation_failed"
        }
        if paise <= 0 { return "customer_credit_enforced_err" }
        let rawTerms = draft.creditTermsDays.trimmed
        if !rawTerms.isEmpty {
            guard let days = Int(rawTerms), (0...PartyConstants.maxCreditTermsDays).contains(days) else {
                return "validation_failed"
            }
        }
        return nil
    }

    static func validateSupplier(_ draft: SupplierDraft) -> String? {
        let basicsMissing =
            !(1...PartyConstants.maxNameLength).contains(draft.name.trimmed.utf16.count)
            || draft.address.trimmed.isEmpty
            || draft.city.trimmed.isEmpty || draft.pin.trimmed.isEmpty
        if basicsMissing || draft.registrationType == .choose { return "validation_failed" }
        let isOverseas = draft.registrationType == .overseas
        if !isOverseas && draft.stateCode.trimmed.isEmpty { return "validation_failed" }
        if draft.registrationType.requiresGSTIN {
            let gst = draft.gstin.trimmed.uppercased()
            guard GSTRegistration.valid(gst) else { return "gst_invalid" }
            if String(gst.prefix(2)) != draft.stateCode.trimmed { return "customer_gst_state_mismatch" }
            if let pan = draft.pan.nonempty, pan.uppercased() != String(gst.dropFirst(2).prefix(10)) {
                return "validation_failed"
            }
        }
        let pan = draft.pan.trimmed.uppercased()
        if !isOverseas && !pan.isEmpty && !GSTRegistration.validPAN(pan) { return "validation_failed" }
        let phoneRequired = !isOverseas && draft.alsoAddAsCustomer
        if (phoneRequired || draft.contactPersonPhone.nonempty != nil)
            && !GSTRegistration.validPhone(draft.contactPersonPhone)
        {
            return "invalid_phone"
        }
        return nil
    }

    static func buildCustomerPayload(
        _ draft: CustomerDraft,
        isOwner: Bool,
        canManageCredit: Bool
    ) -> AddCustomerPayload {
        let taxId = draft.gstin.trimmed.uppercased()
        let isUin = draft.registrationType == .uin
        let alsoSupplier = isOwner && draft.alsoAddAsSupplier && !isUin
        let state =
            draft.stateCode.trimmed.nonempty
            ?? (taxId.count >= 2 ? String(taxId.prefix(2)) : nil)
        let enforced = canManageCredit && draft.creditPolicyMode == .enforced
        let paise = enforced ? GSTRegistration.parseCreditLimitPaise(draft.creditLimit) ?? 0 : 0
        let limit = canManageCredit ? Decimal(paise) / Decimal(100) : nil
        let terms = enforced ? Int(draft.creditTermsDays.trimmed) : nil
        let regType =
            (!taxId.isEmpty && draft.registrationType != .automatic)
            ? draft.registrationType.rawValue
            : nil
        return AddCustomerPayload(
            name: draft.name.trimmed,
            phoneNumber: draft.phoneNumber.trimmed,
            address: draft.address.nonempty,
            isActive: draft.isActive,
            creditLimit: limit,
            creditPolicyMode: canManageCredit ? draft.creditPolicyMode.rawValue : nil,
            creditTermsDays: terms,
            gstin: (!taxId.isEmpty && !isUin) ? taxId : nil,
            uin: (!taxId.isEmpty && isUin) ? taxId : nil,
            registrationType: regType,
            stateCode: state,
            gstLookupId: !isUin && !taxId.isEmpty && taxId == draft.lookupGstin ? draft.lookupId?.nonempty : nil,
            alsoAddAsSupplier: alsoSupplier ? true : nil,
            supplierCity: alsoSupplier ? draft.supplierCity.nonempty : nil,
            supplierPin: alsoSupplier ? draft.supplierPin.nonempty : nil
        )
    }

    static func buildSupplierPayload(_ draft: SupplierDraft) -> AddSupplierPayload {
        let isOverseas = draft.registrationType == .overseas
        let gst = draft.gstin.trimmed.uppercased()
        let pan = draft.pan.trimmed.uppercased()
        return AddSupplierPayload(
            name: draft.name.trimmed,
            contactPersonName: draft.contactPersonName.nonempty,
            contactPersonPhone: draft.contactPersonPhone.nonempty,
            address: draft.address.trimmed,
            city: draft.city.trimmed,
            stateCode: isOverseas ? "96" : draft.stateCode.nonempty,
            pin: draft.pin.trimmed,
            registrationType: draft.registrationType.rawValue,
            gstin: draft.registrationType.requiresGSTIN ? gst.nonempty : nil,
            pan: !isOverseas ? pan.nonempty : nil,
            legalName: draft.legalName.nonempty,
            gstLookupId: draft.registrationType.requiresGSTIN && gst == draft.lookupGstin
                ? draft.lookupId?.nonempty : nil,
            isActive: draft.isActive,
            isPreferred: draft.isPreferred,
            alsoAddAsCustomer: (!isOverseas && draft.alsoAddAsCustomer) ? true : nil
        )
    }

    static func applyLookup(_ lookup: PartyGstLookupDTO, to draft: CustomerDraft) -> CustomerDraft {
        let gst = (lookup.gstin ?? draft.lookupGstin).trimmed.uppercased()
        let state = gst.count >= 2 ? String(gst.prefix(2)) : draft.stateCode
        let reg: CustomerRegType =
            switch GSTRegistration.classifyTaxpayerType(lookup.taxpayerType) {
            case .composition: .composition
            case .sez: .sez
            case .regular: .regular
            }
        var next = draft
        next.step = .form
        next.lookupGstin = gst
        next.lookupId = lookup.lookupId
        next.lookupStatus = lookup.status
        next.lookupExpired = false
        next.name = lookup.tradeName?.nonempty ?? lookup.legalName?.nonempty ?? draft.name
        next.address = lookup.address?.full?.nonempty ?? draft.address
        next.gstin = gst
        next.registrationType = lookup.status?.lowercased() == "active" ? reg : .automatic
        next.stateCode = state
        next.supplierCity = lookup.address?.city?.nonempty ?? lookup.address?.district?.nonempty ?? draft.supplierCity
        next.supplierPin = lookup.address?.pincode?.nonempty ?? draft.supplierPin
        next.prefillVersion += 1
        return next
    }

    static func applyLookup(_ lookup: PartyGstLookupDTO, to draft: SupplierDraft) -> SupplierDraft {
        let gst = (lookup.gstin ?? draft.lookupGstin).trimmed.uppercased()
        let state = gst.count >= 2 ? String(gst.prefix(2)) : draft.stateCode
        let pan = gst.count >= 12 ? String(gst.dropFirst(2).prefix(10)) : draft.pan
        let reg: SupplierRegType =
            switch GSTRegistration.classifyTaxpayerType(lookup.taxpayerType) {
            case .composition: .composition
            case .sez: .sez
            case .regular: .regular
            }
        var next = draft
        next.step = .form
        next.lookupGstin = gst
        next.lookupId = lookup.lookupId
        next.lookupStatus = lookup.status
        next.lookupExpired = false
        next.name = lookup.tradeName?.nonempty ?? lookup.legalName?.nonempty ?? draft.name
        next.legalName = lookup.legalName?.nonempty ?? draft.legalName
        next.address = lookup.address?.full?.nonempty ?? draft.address
        next.city = lookup.address?.city?.nonempty ?? lookup.address?.district?.nonempty ?? draft.city
        next.pin = lookup.address?.pincode?.nonempty ?? draft.pin
        next.gstin = gst
        next.registrationType = lookup.status?.lowercased() == "active" ? reg : .choose
        next.stateCode = state
        next.pan = pan
        next.prefillVersion += 1
        return next
    }

    static func formatAmount(_ amount: Decimal) -> String {
        let formatter = NumberFormatter()
        formatter.locale = .retailDisplay
        formatter.numberStyle = .currency
        formatter.currencyCode = "INR"
        var rounded = Decimal()
        var value = amount
        NSDecimalRound(&rounded, &value, 0, .plain)
        formatter.maximumFractionDigits = (rounded == amount) ? 0 : 2
        return formatter.string(from: NSDecimalNumber(decimal: amount)) ?? ""
    }
}
