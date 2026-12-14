import Foundation

extension RetailModel {
    func saveShopEdit() {
        guard let active = account, active.activeShopID == nil else { return }
        shopTask?.cancel()
        shopTask = Task { [weak self, shop, session = sessionService] in
            do {
                try await session.saveShopEdit(shop, for: active)
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active), self.destination == .shop else {
                    return
                }
                self.notice = "storage_unavailable"
            }
        }
    }

    func recordEditChange(from prior: PartiesState) {
        guard let active = account, dashboardShop != nil, !parties.writing, parties.pending == nil else { return }
        let edit = parties.edit(session: active.sessionID)
        let previous = prior.edit(session: active.sessionID)
        guard previous != edit else { return }
        draftTask?.cancel()
        draftTask = Task { [weak self, session = sessionService] in
            do {
                if let edit {
                    try await session.saveEdit(edit, for: active)
                } else if let previous {
                    let restored = try await session.closeEdit(previous.kind, for: active)
                    guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                    if restored.pending != nil || restored.addingSupplier || restored.addingCustomer {
                        self.applyRestoredEdit(restored)
                    }
                }
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.parties.errorKey = "storage_unavailable"
            }
        }
    }

    func resolveParty(_ kind: PartyKind, resume: Bool) {
        guard let active = account, parties.canResolve(kind) else { return }
        let hasNext = kind == .customer ? parties.customerHasNext : parties.supplierHasNext
        if resume && hasNext { return }
        parties.writing = true
        Task { [weak self, session = sessionService] in
            do {
                let restored = try await session.resolveEdit(for: active, resume: resume)
                guard let self, self.matchesActiveScope(active) else { return }
                self.applyRestoredEdit(restored)
            } catch {
                guard let self, self.matchesActiveScope(active) else { return }
                self.parties.writing = false
                self.handlePartyError(error, forCustomer: kind == .customer)
            }
        }
    }

    private func applyRestoredEdit(_ restored: PartiesState) {
        parties.pending = restored.pending
        parties.customerDraft = restored.customerDraft
        parties.supplierDraft = restored.supplierDraft
        parties.addingCustomer = restored.addingCustomer
        parties.addingSupplier = restored.addingSupplier
        parties.writing = false
        if let pending = restored.pending { reconcileParty(pending) }
    }

    func reconcileParty(_ kind: PartyKind) {
        parties.pending = kind
        parties.addingCustomer = false
        parties.addingSupplier = false
        if kind == .customer {
            parties.customersLoaded = false
            browseCustomers(page: 1, search: parties.customerDraft.phoneNumber.trimmed)
        } else {
            parties.suppliersLoaded = false
            browseSuppliers(page: 1, search: parties.supplierDraft.recoverySearch)
        }
    }

    func throttleParty(_ operation: PartyOperation, error: Error) {
        guard let until = (error as? MerchantFailure)?.retryAt, until > .now else { return }
        parties.throttled[operation] = until
        workspaceTasks.cooldowns[operation]?.cancel()
        workspaceTasks.cooldowns[operation] = Task { [weak self] in
            try? await Task.sleep(for: .seconds(max(0, until.timeIntervalSinceNow)))
            guard !Task.isCancelled else { return }
            self?.parties.throttled[operation] = nil
        }
    }
}
