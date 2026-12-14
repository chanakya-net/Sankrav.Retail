import Foundation

extension String {
    fileprivate var statePrefix: String {
        let prefix = String(self.prefix(2))
        return GSTRegistration.known(prefix) ? prefix : ""
    }

    fileprivate var panFromGST: String { count >= 12 ? String(dropFirst(2).prefix(10)) : "" }
}

extension CustomerDraft {
    mutating func useManualEntry() {
        let value = registeredChoice == true ? lookupGstin.trimmed.uppercased() : ""
        if value.isEmpty || value != gstin { registrationType = .automatic }
        gstin = value
        stateCode = value.statePrefix
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
        step = .form
    }

    mutating func editTaxNumber(_ value: String) {
        let next = value.trimmed.uppercased()
        guard next != gstin else { return }
        if stateCode.isEmpty || stateCode == gstin.statePrefix { stateCode = next.statePrefix }
        gstin = next
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
    }

    mutating func selectType(_ type: CustomerRegType) {
        guard registrationType != type else { return }
        registrationType = type
        if type == .uin { alsoAddAsSupplier = false }
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
    }
}

extension SupplierDraft {
    mutating func useManualEntry() {
        let value = registeredChoice == true ? lookupGstin.trimmed.uppercased() : ""
        registrationType = registeredChoice == true ? .choose : .unregistered
        gstin = value
        stateCode = value.statePrefix
        pan = value.panFromGST
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
        step = .form
    }

    mutating func editTaxNumber(_ value: String) {
        let next = value.trimmed.uppercased()
        guard next != gstin else { return }
        if stateCode.isEmpty || stateCode == gstin.statePrefix { stateCode = next.statePrefix }
        if pan.isEmpty || pan == gstin.panFromGST { pan = next.panFromGST }
        gstin = next
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
    }

    mutating func selectType(_ type: SupplierRegType) {
        guard registrationType != type else { return }
        registrationType = type
        lookupId = nil
        lookupStatus = nil
        lookupExpired = false
        if !type.requiresGSTIN {
            gstin = ""
            pan = ""
        }
        if type == .overseas {
            stateCode = "96"
            alsoAddAsCustomer = false
        } else if stateCode == "96" {
            stateCode = ""
        }
    }
}
