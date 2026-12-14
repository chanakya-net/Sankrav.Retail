import Foundation

extension RetailModel {
    func resetWorkspace() {
        subscriptionTask?.cancel()
        customersTask?.cancel()
        suppliersTask?.cancel()
        partyWriteTask?.cancel()
        subscription = SubscriptionViewState()
        parties = PartiesState()
    }

    func refreshSubscription() {
        guard let active = account, dashboardShop != nil else { return }
        subscriptionTask?.cancel()
        subscription.loading = true
        subscription.errorKey = nil
        let service = sessionService
        subscriptionTask = Task { [weak self] in
            do {
                let snapshot = try await service.loadSubscriptionSnapshot(for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.subscription.loading = false
                self.subscription.loaded = true
                self.subscription.status = snapshot.status
                self.subscription.authority = snapshot.authority
                self.subscription.authorityErrorKey = snapshot.authorityErrorKey
                self.subscription.billingAccountName = snapshot.billingAccountName
                self.subscription.errorKey = nil
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.handleSubscriptionError(error)
            }
        }
    }

    func toggleSubscriptionDetails() {
        subscription.detailsExpanded.toggle()
    }

    func refreshCustomers() {
        guard let active = account, dashboardShop != nil else { return }
        customersTask?.cancel()
        parties.customersLoading = true
        parties.errorKey = nil
        let service = sessionService
        customersTask = Task { [weak self] in
            do {
                let list = try await service.loadCustomers(for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.customersLoading = false
                self.parties.customersLoaded = true
                self.parties.customers = list
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.customersLoading = false
                self.handlePartyError(error, forCustomer: true)
            }
        }
    }

    func refreshSuppliers() {
        guard let active = account, dashboardShop != nil else { return }
        suppliersTask?.cancel()
        parties.suppliersLoading = true
        parties.errorKey = nil
        let service = sessionService
        suppliersTask = Task { [weak self] in
            do {
                let list = try await service.loadSuppliers(for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.suppliersLoading = false
                self.parties.suppliersLoaded = true
                self.parties.suppliers = list
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.suppliersLoading = false
                self.handlePartyError(error, forCustomer: false)
            }
        }
    }

    func openAddCustomer() {
        parties.addingCustomer = true
        parties.customerDraft = CustomerDraft()
        parties.errorKey = nil
    }

    func closeAddCustomer() {
        parties.addingCustomer = false
        parties.errorKey = nil
    }

    func openAddSupplier() {
        guard account?.shop?.role == "Owner" else {
            parties.errorKey = "access_denied"
            return
        }
        parties.addingSupplier = true
        parties.supplierDraft = SupplierDraft()
        parties.errorKey = nil
    }

    func closeAddSupplier() {
        parties.addingSupplier = false
        parties.errorKey = nil
    }

    func lookupCustomerGST() {
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.customerDraft.lookupGstin
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "customer", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.parties.customerDraft = PartyLogic.applyLookup(dto, to: self.parties.customerDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.handlePartyError(error, forCustomer: true)
            }
        }
    }

    func lookupSupplierGST() {
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.supplierDraft.lookupGstin
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "supplier", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.parties.supplierDraft = PartyLogic.applyLookup(dto, to: self.parties.supplierDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.handlePartyError(error, forCustomer: false)
            }
        }
    }

    func submitCustomer() {
        guard let active = account, !parties.submitting else { return }
        let role = active.shop?.role
        let isOwner = role == "Owner"
        let canManageCredit = isOwner || role == "Manager"
        if let validationError = PartyLogic.validateCustomer(
            parties.customerDraft,
            isOwner: isOwner,
            canManageCredit: canManageCredit
        ) {
            parties.errorKey = validationError
            return
        }
        let payload = PartyLogic.buildCustomerPayload(
            parties.customerDraft,
            isOwner: isOwner,
            canManageCredit: canManageCredit
        )
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let created = try await service.addCustomer(payload, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.parties.addingCustomer = false
                self.parties.customerDraft = CustomerDraft()
                self.parties.customers = [created] + self.parties.customers.filter { $0.id != created.id }
                self.parties.customersLoaded = true
                self.parties.suppliersLoaded = false
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.handlePartyError(error, forCustomer: true)
            }
        }
    }

    func submitSupplier() {
        guard let active = account, !parties.submitting else { return }
        guard active.shop?.role == "Owner" else {
            parties.errorKey = "access_denied"
            return
        }
        if let validationError = PartyLogic.validateSupplier(parties.supplierDraft) {
            parties.errorKey = validationError
            return
        }
        let payload = PartyLogic.buildSupplierPayload(parties.supplierDraft)
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let created = try await service.addSupplier(payload, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.parties.addingSupplier = false
                self.parties.supplierDraft = SupplierDraft()
                self.parties.suppliers = [created] + self.parties.suppliers.filter { $0.id != created.id }
                self.parties.suppliersLoaded = true
                self.parties.customersLoaded = false
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.submitting = false
                self.handlePartyError(error, forCustomer: false)
            }
        }
    }

    private func handleSubscriptionError(_ error: Error) {
        subscription.loading = false
        guard let failure = error as? MerchantFailure else {
            subscription.errorKey = "sub_unavailable"
            return
        }
        switch failure {
        case .expired: expireSessionFromWorkspace()
        case .superseded: return
        default: subscription.errorKey = failure.message
        }
    }

    private func handlePartyError(_ error: Error, forCustomer: Bool) {
        guard let failure = error as? MerchantFailure else {
            parties.errorKey = "error_generic"
            return
        }
        switch failure {
        case .expired: expireSessionFromWorkspace()
        case .superseded: return
        case .rejected(_, "Shop.GstLookupExpired", _):
            if forCustomer {
                parties.customerDraft.lookupExpired = true
            } else {
                parties.supplierDraft.lookupExpired = true
            }
            parties.errorKey = "gst_expired"
        default:
            parties.errorKey = failure.message
        }
    }
}
