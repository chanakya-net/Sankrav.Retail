import Foundation

struct WorkspaceTasks {
    var subscription: Task<Void, Never>?
    var cooldowns: [PartyOperation: Task<Void, Never>] = [:]
    var customers: Task<Void, Never>?
    var suppliers: Task<Void, Never>?
    var partyLookup: Task<Void, Never>?
    var partyWrites: [UUID: Task<Void, Never>] = [:]
    var customerDraftGeneration: UInt64 = 0
    var supplierDraftGeneration: UInt64 = 0
    var customersListRevision: UInt64 = 0
    var suppliersListRevision: UInt64 = 0
}

extension RetailModel {
    func resetWorkspace() {
        productTask?.cancel()
        productDraftTask?.cancel()
        productCooldown?.cancel()
        products = ProductsState()
        workspaceTasks.subscription?.cancel()
        workspaceTasks.customers?.cancel()
        workspaceTasks.suppliers?.cancel()
        workspaceTasks.partyLookup?.cancel()
        for task in workspaceTasks.partyWrites.values { task.cancel() }
        workspaceTasks.subscription = nil
        workspaceTasks.customers = nil
        workspaceTasks.suppliers = nil
        workspaceTasks.partyLookup = nil
        workspaceTasks.partyWrites.removeAll()
        for task in workspaceTasks.cooldowns.values { task.cancel() }
        workspaceTasks.cooldowns.removeAll()
        workspaceTasks.customerDraftGeneration &+= 1
        workspaceTasks.supplierDraftGeneration &+= 1
        workspaceTasks.customersListRevision &+= 1
        workspaceTasks.suppliersListRevision &+= 1
        subscription = SubscriptionViewState()
        parties = PartiesState()
    }

    func refreshSubscription() {
        guard let active = account, dashboardShop != nil else { return }
        workspaceTasks.subscription?.cancel()
        subscription.loading = true
        subscription.authority = nil
        subscription.errorKey = nil
        let service = sessionService
        workspaceTasks.subscription = Task { [weak self] in
            do {
                let snapshot = try await service.loadSubscriptionSnapshot(for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.subscription.loading = false
                self.subscription.loaded = true
                self.subscription.status = snapshot.status
                self.subscription.authority = snapshot.authority
                self.subscription.denialEnforced = snapshot.denialEnforced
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

    func openAddCustomer() {
        guard !parties.writing, parties.pending == nil else { return }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.customerDraftGeneration &+= 1
        parties.addingCustomer = true
        parties.customerDraft = CustomerDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func closeAddCustomer() {
        guard !parties.writing else { return }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.customerDraftGeneration &+= 1
        parties.addingCustomer = false
        parties.customerDraft = CustomerDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func invalidateCustomerLookup() {
        guard workspaceTasks.partyLookup != nil else { return }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.customerDraftGeneration &+= 1
        parties.submitting = false
    }

    func openAddSupplier() {
        guard !parties.writing, parties.pending == nil else { return }
        guard account?.shop?.role == "Owner" else {
            parties.errorKey = "access_denied"
            return
        }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.supplierDraftGeneration &+= 1
        parties.addingSupplier = true
        parties.supplierDraft = SupplierDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func closeAddSupplier() {
        guard !parties.writing else { return }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.supplierDraftGeneration &+= 1
        parties.addingSupplier = false
        parties.supplierDraft = SupplierDraft()
        parties.submitting = false
        parties.errorKey = nil
    }

    func invalidateSupplierLookup() {
        guard workspaceTasks.partyLookup != nil else { return }
        workspaceTasks.partyLookup?.cancel()
        workspaceTasks.partyLookup = nil
        workspaceTasks.supplierDraftGeneration &+= 1
        parties.submitting = false
    }

    func lookupCustomerGST() {
        guard !parties.throttled.keys.contains(.customerLookup), parties.pending == nil else { return }
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.customerDraft.lookupGstin
        let requestedGstin = gstin.trimmed.uppercased()
        let generation = workspaceTasks.customerDraftGeneration
        workspaceTasks.partyLookup?.cancel()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.partyLookup = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "customer", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.workspaceTasks.customerDraftGeneration == generation && self.parties.addingCustomer
                    && self.parties.customerDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                guard sameDraft else {
                    self.workspaceTasks.partyLookup = nil
                    if self.workspaceTasks.customerDraftGeneration == generation { self.parties.submitting = false }
                    return
                }
                self.workspaceTasks.partyLookup = nil
                self.parties.submitting = false
                self.parties.customerDraft = PartyLogic.applyLookup(dto, to: self.parties.customerDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.workspaceTasks.customerDraftGeneration == generation && self.parties.addingCustomer
                    && self.parties.customerDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                self.workspaceTasks.partyLookup = nil
                if sameDraft {
                    self.parties.submitting = false
                    self.throttleParty(.customerLookup, error: error)
                    self.handlePartyError(error, forCustomer: true)
                } else if let failure = error as? MerchantFailure, failure == .expired || failure == .secondFactor {
                    self.expireSessionFromWorkspace(failure)
                }
            }
        }
    }

    func lookupSupplierGST() {
        guard !parties.throttled.keys.contains(.supplierLookup), parties.pending == nil else { return }
        guard let active = account, !parties.submitting else { return }
        let gstin = parties.supplierDraft.lookupGstin
        let requestedGstin = gstin.trimmed.uppercased()
        let generation = workspaceTasks.supplierDraftGeneration
        workspaceTasks.partyLookup?.cancel()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.partyLookup = Task { [weak self] in
            do {
                let dto = try await service.lookupPartyGST(gstin: gstin, partyType: "supplier", for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.workspaceTasks.supplierDraftGeneration == generation && self.parties.addingSupplier
                    && self.parties.supplierDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                guard sameDraft else {
                    self.workspaceTasks.partyLookup = nil
                    if self.workspaceTasks.supplierDraftGeneration == generation { self.parties.submitting = false }
                    return
                }
                self.workspaceTasks.partyLookup = nil
                self.parties.submitting = false
                self.parties.supplierDraft = PartyLogic.applyLookup(dto, to: self.parties.supplierDraft)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                let sameDraft =
                    self.workspaceTasks.supplierDraftGeneration == generation && self.parties.addingSupplier
                    && self.parties.supplierDraft.lookupGstin.trimmed.uppercased() == requestedGstin
                self.workspaceTasks.partyLookup = nil
                if sameDraft {
                    self.parties.submitting = false
                    self.throttleParty(.supplierLookup, error: error)
                    self.handlePartyError(error, forCustomer: false)
                } else if let failure = error as? MerchantFailure, failure == .expired || failure == .secondFactor {
                    self.expireSessionFromWorkspace(failure)
                }
            }
        }
    }

    func submitCustomer() {
        guard parties.addingCustomer, !parties.throttled.keys.contains(.customerSave),
            !parties.customerDraft.lookupExpired,
            parties.pending == nil, !parties.writing
        else { return }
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
        let draft = parties.customerDraft
        draftTask?.cancel()
        parties.writing = true
        let generation = workspaceTasks.customerDraftGeneration
        let writeID = UUID()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.partyWrites[writeID] = Task { [weak self] in
            defer { self?.workspaceTasks.partyWrites.removeValue(forKey: writeID) }
            do {
                let created = try await service.addCustomer(draft, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.writing = false
                let needsReload =
                    !self.parties.customersLoaded || !self.parties.customerSearch.isEmpty
                    || self.parties.customerPage != 1
                self.workspaceTasks.customers?.cancel()
                self.workspaceTasks.customersListRevision &+= 1
                self.parties.customersLoading = false
                self.parties.customers = [created] + self.parties.customers.filter { $0.id != created.id }
                if alsoSupplier {
                    self.workspaceTasks.suppliers?.cancel()
                    self.workspaceTasks.suppliersListRevision &+= 1
                    self.parties.suppliersLoading = false
                    self.parties.suppliersLoaded = false
                }
                if self.workspaceTasks.customerDraftGeneration == generation && self.parties.addingCustomer {
                    self.parties.submitting = false
                    self.parties.addingCustomer = false
                    self.parties.customerDraft = CustomerDraft()
                }
                if needsReload { self.browseCustomers(page: 1, search: "", preserving: created) }
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.handleCreateFailure(error, kind: .customer)
            }
        }
    }

    func submitSupplier() {
        guard parties.addingSupplier, !parties.throttled.keys.contains(.supplierSave),
            !parties.supplierDraft.lookupExpired,
            parties.pending == nil, !parties.writing
        else { return }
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
        let draft = parties.supplierDraft
        draftTask?.cancel()
        parties.writing = true
        let generation = workspaceTasks.supplierDraftGeneration
        let writeID = UUID()
        parties.submitting = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.partyWrites[writeID] = Task { [weak self] in
            defer { self?.workspaceTasks.partyWrites.removeValue(forKey: writeID) }
            do {
                let created = try await service.addSupplier(draft, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.writing = false
                let needsReload =
                    !self.parties.suppliersLoaded || !self.parties.supplierSearch.isEmpty
                    || self.parties.supplierPage != 1
                self.workspaceTasks.suppliers?.cancel()
                self.workspaceTasks.suppliersListRevision &+= 1
                self.parties.suppliersLoading = false
                self.parties.suppliers = [created] + self.parties.suppliers.filter { $0.id != created.id }
                if alsoCustomer {
                    self.workspaceTasks.customers?.cancel()
                    self.workspaceTasks.customersListRevision &+= 1
                    self.parties.customersLoading = false
                    self.parties.customersLoaded = false
                }
                if self.workspaceTasks.supplierDraftGeneration == generation && self.parties.addingSupplier {
                    self.parties.submitting = false
                    self.parties.addingSupplier = false
                    self.parties.supplierDraft = SupplierDraft()
                }
                if needsReload { self.browseSuppliers(page: 1, search: "", preserving: created) }
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.handleCreateFailure(error, kind: .supplier)
            }
        }
    }

    private func handleCreateFailure(_ error: Error, kind: PartyKind) {
        parties.writing = false
        parties.submitting = false
        if case MerchantFailure.partyUncertain = error {
            reconcileParty(kind)
            return
        }
        throttleParty(kind == .customer ? .customerSave : .supplierSave, error: error)
        handlePartyError(error, forCustomer: kind == .customer)
    }

    private func handleSubscriptionError(_ error: Error) {
        subscription = SubscriptionViewState()
        guard let failure = error as? MerchantFailure else {
            subscription.errorKey = "sub_unavailable"
            return
        }
        switch failure {
        case .expired, .secondFactor, .superseded: expireSessionFromWorkspace(failure)
        default: subscription.errorKey = failure.message
        }
    }

    func handlePartyError(_ error: Error, forCustomer: Bool) {
        guard let failure = error as? MerchantFailure else {
            parties.errorKey = "error_generic"
            return
        }
        switch failure {
        case .expired, .secondFactor, .superseded: expireSessionFromWorkspace(failure)
        case .rejected(_, "Shop.GstLookupExpired", _, _):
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
