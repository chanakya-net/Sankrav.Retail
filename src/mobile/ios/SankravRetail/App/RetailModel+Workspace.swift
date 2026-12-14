import Foundation

extension RetailModel {
    func resetWorkspace() {
        subscriptionTask?.cancel()
        customersTask?.cancel()
        suppliersTask?.cancel()
        partyLookupTask?.cancel()
        partyWriteTask?.cancel()
        partyLookupTask = nil
        partyWriteTask = nil
        customerDraftGeneration &+= 1
        supplierDraftGeneration &+= 1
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
        partyLookupTask?.cancel()
        partyLookupTask = nil
        customerDraftGeneration &+= 1
        parties.addingCustomer = true
        parties.customerDraft = CustomerDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func closeAddCustomer() {
        partyLookupTask?.cancel()
        partyLookupTask = nil
        customerDraftGeneration &+= 1
        parties.addingCustomer = false
        parties.submitting = false
        parties.errorKey = nil
    }

    func invalidateCustomerLookup() {
        guard partyLookupTask != nil else { return }
        partyLookupTask?.cancel()
        partyLookupTask = nil
        customerDraftGeneration &+= 1
        parties.submitting = false
    }

    func openAddSupplier() {
        guard account?.shop?.role == "Owner" else {
            parties.errorKey = "access_denied"
            return
        }
        partyLookupTask?.cancel()
        partyLookupTask = nil
        supplierDraftGeneration &+= 1
        parties.addingSupplier = true
        parties.supplierDraft = SupplierDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func closeAddSupplier() {
        partyLookupTask?.cancel()
        partyLookupTask = nil
        supplierDraftGeneration &+= 1
        parties.addingSupplier = false
        parties.submitting = false
        parties.errorKey = nil
    }

    func invalidateSupplierLookup() {
        guard partyLookupTask != nil else { return }
        partyLookupTask?.cancel()
        partyLookupTask = nil
        supplierDraftGeneration &+= 1
        parties.submitting = false
    }

    func lookupCustomerGST() {
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.customerDraft.lookupGstin
        let requestedGstin = gstin.trimmed.uppercased()
        let generation = customerDraftGeneration
        partyLookupTask?.cancel()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyLookupTask = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "customer", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.customerDraftGeneration == generation && self.parties.addingCustomer
                    && self.parties.customerDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                guard sameDraft else {
                    self.partyLookupTask = nil
                    if self.customerDraftGeneration == generation { self.parties.submitting = false }
                    return
                }
                self.partyLookupTask = nil
                self.parties.submitting = false
                self.parties.customerDraft = PartyLogic.applyLookup(dto, to: self.parties.customerDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.customerDraftGeneration == generation && self.parties.addingCustomer
                    && self.parties.customerDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                self.partyLookupTask = nil
                if sameDraft {
                    self.parties.submitting = false
                    self.handlePartyError(error, forCustomer: true)
                } else if case MerchantFailure.expired = error {
                    self.expireSessionFromWorkspace()
                }
            }
        }
    }

    func lookupSupplierGST() {
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.supplierDraft.lookupGstin
        let requestedGstin = gstin.trimmed.uppercased()
        let generation = supplierDraftGeneration
        partyLookupTask?.cancel()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyLookupTask = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "supplier", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.supplierDraftGeneration == generation && self.parties.addingSupplier
                    && self.parties.supplierDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                guard sameDraft else {
                    self.partyLookupTask = nil
                    if self.supplierDraftGeneration == generation { self.parties.submitting = false }
                    return
                }
                self.partyLookupTask = nil
                self.parties.submitting = false
                self.parties.supplierDraft = PartyLogic.applyLookup(dto, to: self.parties.supplierDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.supplierDraftGeneration == generation && self.parties.addingSupplier
                    && self.parties.supplierDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                self.partyLookupTask = nil
                if sameDraft {
                    self.parties.submitting = false
                    self.handlePartyError(error, forCustomer: false)
                } else if case MerchantFailure.expired = error {
                    self.expireSessionFromWorkspace()
                }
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
        let alsoSupplier = parties.customerDraft.alsoAddAsSupplier
        let payload = PartyLogic.buildCustomerPayload(
            parties.customerDraft,
            isOwner: isOwner,
            canManageCredit: canManageCredit
        )
        let generation = customerDraftGeneration
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let created = try await service.addCustomer(payload, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.partyWriteTask = nil
                self.parties.customers = [created] + self.parties.customers.filter { $0.id != created.id }
                self.parties.customersLoaded = true
                if alsoSupplier { self.parties.suppliersLoaded = false }
                if self.customerDraftGeneration == generation && self.parties.addingCustomer {
                    self.parties.submitting = false
                    self.parties.addingCustomer = false
                    self.parties.customerDraft = CustomerDraft()
                }
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.partyWriteTask = nil
                if self.customerDraftGeneration == generation && self.parties.addingCustomer {
                    self.parties.submitting = false
                    self.handlePartyError(error, forCustomer: true)
                } else if case MerchantFailure.expired = error {
                    self.expireSessionFromWorkspace()
                }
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
        let alsoCustomer = parties.supplierDraft.alsoAddAsCustomer
        let payload = PartyLogic.buildSupplierPayload(parties.supplierDraft)
        let generation = supplierDraftGeneration
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        partyWriteTask = Task { [weak self] in
            do {
                let created = try await service.addSupplier(payload, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.partyWriteTask = nil
                self.parties.suppliers = [created] + self.parties.suppliers.filter { $0.id != created.id }
                self.parties.suppliersLoaded = true
                if alsoCustomer { self.parties.customersLoaded = false }
                if self.supplierDraftGeneration == generation && self.parties.addingSupplier {
                    self.parties.submitting = false
                    self.parties.addingSupplier = false
                    self.parties.supplierDraft = SupplierDraft()
                }
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.partyWriteTask = nil
                if self.supplierDraftGeneration == generation && self.parties.addingSupplier {
                    self.parties.submitting = false
                    self.handlePartyError(error, forCustomer: false)
                } else if case MerchantFailure.expired = error {
                    self.expireSessionFromWorkspace()
                }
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
