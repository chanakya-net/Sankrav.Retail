import Foundation

enum ShopStep: Int, CaseIterable {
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

struct ShopDraft: Equatable {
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
        self = ShopDraft()
        registered = value
        regime = value ? nil : .unregistered
    }

    mutating func updateNumber(_ value: String) {
        if value.trimmed.uppercased() != normalizedGST {
            if lookup != nil {
                self = ShopDraft()
                registered = true
            }
            attestation = nil
            stateCode = ""
        }
        gstin = value
    }

    mutating func acceptLookup(_ result: RegistrationLookup) {
        guard result.gstin == normalizedGST else { return }
        if lookup?.gstin != result.gstin {
            name = String((result.tradeName?.nonempty ?? result.legalName ?? "").prefix(120))
            legalName = String((result.legalName ?? "").prefix(180))
            address = String((result.address?.full ?? "").prefix(320))
            city = String((result.address?.city ?? result.address?.district ?? "").prefix(120))
            state = String((result.address?.state ?? "").prefix(120))
            pincode = String((result.address?.pincode ?? "").prefix(16))
            attestation = nil
            if let payer = result.taxpayerType?.lowercased() {
                if payer.contains("composition") { regime = .composition }
                if payer.contains("regular") { regime = .regular }
            }
        }
        lookup = result
        stateCode = String(result.gstin.prefix(2))
        step = .details
    }

    mutating func enterManually() throws {
        guard let registered else { throw MerchantFailure.invalidInput }
        if registered {
            guard GSTRegistration.valid(normalizedGST) else {
                throw MerchantFailure.rejected(status: 400, code: "Shop.GstNumberInvalid", retryAfter: nil)
            }
            stateCode = String(normalizedGST.prefix(2))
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

enum GSTRegistration {
    static func known(_ code: String) -> Bool {
        GstStates.all.contains { $0.code == code }
    }

    static func valid(_ number: String) -> Bool {
        let shape = "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$"
        guard number.count == 15, number.range(of: shape, options: .regularExpression) != nil,
            known(String(number.prefix(2)))
        else { return false }
        let alphabet = Array("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        var sum = 0
        for (index, character) in number.dropLast().enumerated() {
            guard let value = alphabet.firstIndex(of: character) else { return false }
            let product = value * (index.isMultiple(of: 2) ? 1 : 2)
            sum += product / alphabet.count + product % alphabet.count
        }
        return number.last == alphabet[(alphabet.count - sum % alphabet.count) % alphabet.count]
    }
}
