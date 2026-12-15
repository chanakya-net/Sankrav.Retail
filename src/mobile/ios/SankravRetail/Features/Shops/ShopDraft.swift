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
        case .registration: "shop_registration"
        case .details: "shop_setup"
        case .review: "gst_review"
        }
    }
}

private struct LookupFields: Codable, Equatable {
    var name = ""
    var legalName = ""
    var address = ""
    var city = ""
    var pincode = ""
}

extension RegistrationLookup {
    fileprivate var details: LookupFields {
        LookupFields(
            name: String((tradeName?.nonempty ?? legalName ?? "").prefix(120)),
            legalName: String((legalName ?? "").prefix(200)),
            address: String((address?.full ?? "").prefix(320)),
            city: String((address?.city ?? address?.district ?? "").prefix(120)),
            pincode: String((address?.pincode ?? "").prefix(16))
        )
    }
}

struct ShopDraft: Equatable, Codable {
    var step = ShopStep.registration
    var registered: Bool?
    private(set) var gstin = ""
    private(set) var lookup: RegistrationLookup?
    private var imported: LookupFields?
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
        let prior = normalizedGST == draft.gstNumber ? imported : nil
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
        imported = prior
        if imported == nil, draft.gstLookupId != nil {
            // A recovered submission may have only the payload, without the original lookup.
            imported = LookupFields(name: name, legalName: legalName, address: address, city: city, pincode: pincode)
        }
    }

    mutating func chooseRegistration(_ value: Bool) {
        guard registered != value else { return }
        clearRegistration()
        registered = value
        regime = value ? nil : .unregistered
    }

    mutating func discardLookupProof() {
        // Older saved forms retain the lookup but have no separate record of its values.
        if imported == nil { imported = lookup?.details }
        lookup = nil
    }

    private mutating func clearRegistration() {
        discardLookupProof()
        if let imported {
            if name.trimmed == imported.name.trimmed { name = "" }
            if legalName.trimmed == imported.legalName.trimmed { legalName = "" }
            if address.trimmed == imported.address.trimmed { address = "" }
            if city.trimmed == imported.city.trimmed { city = "" }
            if pincode.trimmed == imported.pincode.trimmed { pincode = "" }
        }
        imported = nil
        gstin = ""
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
        let values = result.details
        var filled = imported ?? lookup?.details ?? LookupFields()
        if name.trimmed.isEmpty {
            name = values.name
            filled.name = name
        }
        if legalName.trimmed.isEmpty {
            legalName = values.legalName
            filled.legalName = legalName
        }
        if address.trimmed.isEmpty {
            address = values.address
            filled.address = address
        }
        if city.trimmed.isEmpty {
            city = values.city
            filled.city = city
        }
        if pincode.trimmed.isEmpty {
            pincode = values.pincode
            filled.pincode = pincode
        }
        imported = filled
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
        discardLookupProof()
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
