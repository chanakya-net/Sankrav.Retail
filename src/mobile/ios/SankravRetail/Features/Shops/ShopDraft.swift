import Foundation

enum ShopStep: Int, CaseIterable, Codable {
    case registration
    case details
    case review

    var title: String {
        switch self {
        case .registration: "gst_question"
        case .details: "shop_setup"
        case .review: "review_shop"
        }
    }

    var shortTitle: String {
        switch self {
        case .registration: "gstin"
        case .details: "shop_setup"
        case .review: "gst_review"
        }
    }
}

struct ShopDraft: Equatable, Codable {
    var step = ShopStep.registration
    var registered: Bool?
    var gstin = ""
    var lookup: RegistrationLookup?
    var name = ""
    var address = ""
    var city = ""
    var state = ""
    var pincode = ""
    var contact = ""
    var phone = ""
    var stateCode = ""
    var legalName = ""
    var regime: TaxRegime?
    var attestation: ElectronicInvoice?
    var invoiceSeries = "A"
    var creditSeries = "CN"

    mutating func selectState(_ code: String) {
        stateCode = code
        state = GstStates.all.first { $0.code == code }?.name ?? ""
    }

    var normalizedGST: String { gstin.trimmed.uppercased() }

    mutating func restore(_ draft: FirstShop) {
        self = ShopDraft()
        registered = draft.taxProfile.taxRegime != .unregistered
        regime = draft.taxProfile.taxRegime
        attestation = draft.taxProfile.eInvoiceStatus
        name = draft.name
        address = draft.address
        city = draft.city
        pincode = draft.pincode
        state = draft.state
        stateCode = draft.taxProfile.stateCode
        contact = draft.contactPerson ?? ""
        phone = draft.mobileNumber ?? ""
        legalName = draft.taxProfile.legalName ?? ""
        gstin = draft.gstNumber ?? ""
        invoiceSeries = draft.taxProfile.invoiceSeriesCode ?? ""
        creditSeries = draft.taxProfile.creditNoteSeriesCode ?? ""
    }

    mutating func chooseRegistration(_ value: Bool) {
        guard registered != value else { return }
        clearRegistration()
        registered = value
        regime = value ? nil : .unregistered
    }

    private mutating func clearRegistration() {
        gstin = ""
        lookup = nil
        stateCode = ""
        state = ""
        regime = nil
        attestation = nil
    }

    mutating func updateNumber(_ value: String) {
        if value.trimmed.uppercased() != normalizedGST {
            clearRegistration()
        }
        gstin = value
    }

    mutating func acceptLookup(_ result: RegistrationLookup) {
        guard result.gstin == normalizedGST else { return }
        if name.trimmed.isEmpty { name = String((result.tradeName?.nonempty ?? result.legalName ?? "").prefix(120)) }
        if legalName.trimmed.isEmpty { legalName = String((result.legalName ?? "").prefix(200)) }
        if address.trimmed.isEmpty { address = String((result.address?.full ?? "").prefix(320)) }
        if city.trimmed.isEmpty { city = String((result.address?.city ?? result.address?.district ?? "").prefix(120)) }
        if pincode.trimmed.isEmpty { pincode = String((result.address?.pincode ?? "").prefix(16)) }
        if regime == nil, result.status?.lowercased() == "active" {
            switch result.taxpayerType?.lowercased() {
            case "composition": regime = .composition
            case "regular": regime = .regular
            default: break
            }
        }
        lookup = result
        selectState(String(result.gstin.prefix(2)))
        step = .details
    }

    mutating func enterManually() throws {
        guard let registered else { throw MerchantFailure.invalidInput }
        if registered {
            guard GSTRegistration.valid(normalizedGST) else {
                throw MerchantFailure.rejected(status: 400, code: "Shop.GstNumberInvalid", retryAfter: nil)
            }
            selectState(String(normalizedGST.prefix(2)))
        }
        lookup = nil
        step = .details
    }

    func payload() throws -> FirstShop {
        guard let registered, let regime, registered == (regime != .unregistered),
            validDetails, validSeries, GSTRegistration.known(stateCode.trimmed),
            regime != .regular || attestation != nil
        else { throw MerchantFailure.invalidInput }
        if registered && (!GSTRegistration.valid(normalizedGST) || !normalizedGST.hasPrefix(stateCode.trimmed)) {
            throw MerchantFailure.rejected(status: 400, code: "Shop.GstNumberInvalid", retryAfter: nil)
        }
        let tax = TaxRegistration(
            legalName: legalName.nonempty,
            stateCode: stateCode.trimmed,
            taxRegime: regime,
            invoiceSeriesCode: invoiceSeries.nonempty?.uppercased(),
            eInvoiceStatus: regime == .regular ? attestation : nil,
            creditNoteSeriesCode: creditSeries.nonempty?.uppercased()
        )
        return FirstShop(
            name: name.trimmed,
            address: address.trimmed,
            city: city.trimmed,
            state: state.trimmed,
            pincode: pincode.trimmed,
            contactPerson: contact.nonempty,
            mobileNumber: phone.nonempty,
            gstNumber: registered ? normalizedGST : nil,
            gstLookupId: registered && lookup?.gstin == normalizedGST ? lookup?.lookupId : nil,
            taxProfile: tax
        )
    }

    private var validDetails: Bool {
        let required = [(name, 120), (address, 320), (city, 120), (state, 120), (pincode, 16)]
        let optional = [(contact, 120), (phone, 32), (legalName, 200)]
        return required.allSatisfy { $0.0.nonempty != nil && $0.0.trimmed.count <= $0.1 }
            && optional.allSatisfy { $0.0.trimmed.count <= $0.1 }
    }

    private var validSeries: Bool {
        let invoice = invoiceSeries.nonempty?.uppercased() ?? "A"
        let credit = creditSeries.nonempty?.uppercased() ?? "CN"
        return invoice != credit
            && [invoice, credit]
                .allSatisfy {
                    $0.range(of: "^[A-Z0-9]{1,4}$", options: .regularExpression) != nil
                }
    }
}
