import Foundation

extension RetailModel {
    func refreshCustomers() {
        browseCustomers(page: parties.customerPage)
    }

    func browseCustomers(page: Int, search: String? = nil, preserving created: CustomerDTO? = nil) {
        guard page > 0, (search?.utf16.count ?? 0) <= PartyConstants.maxSearchLength else { return }
        guard let active = account, dashboardShop != nil else { return }
        workspaceTasks.customers?.cancel()
        workspaceTasks.customersListRevision &+= 1
        let revision = workspaceTasks.customersListRevision
        let query = DirectoryQuery(page: page, search: search ?? parties.customerSearch)
        parties.customerSearch = query.search
        parties.customerPage = page
        parties.customerHasNext = false
        if created == nil { parties.customers = [] }
        parties.customersLoaded = false
        parties.customersLoading = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.customers = Task { [weak self] in
            do {
                if search != nil { try await Task.sleep(for: .milliseconds(300)) }
                let response = try await service.loadCustomers(for: active, query: query)
                let list = response.items
                guard let self, !Task.isCancelled, self.matchesActiveScope(active),
                    self.workspaceTasks.customersListRevision == revision
                else { return }
                let merged =
                    if let created, !list.contains(where: { $0.id == created.id }) {
                        [created] + list
                    } else {
                        list
                    }
                self.parties.customersLoading = false
                self.parties.customersLoaded = true
                self.parties.customers = merged
                self.parties.customerHasNext = response.hasNext
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active),
                    self.workspaceTasks.customersListRevision == revision
                else { return }
                self.parties.customersLoading = false
                self.handlePartyError(error, forCustomer: true)
            }
        }
    }

    func refreshSuppliers() {
        browseSuppliers(page: parties.supplierPage)
    }

    func browseSuppliers(page: Int, search: String? = nil, preserving created: SupplierDTO? = nil) {
        guard page > 0, (search?.utf16.count ?? 0) <= PartyConstants.maxSearchLength else { return }
        guard let active = account, dashboardShop != nil else { return }
        workspaceTasks.suppliers?.cancel()
        workspaceTasks.suppliersListRevision &+= 1
        let revision = workspaceTasks.suppliersListRevision
        let query = DirectoryQuery(page: page, search: search ?? parties.supplierSearch)
        parties.supplierSearch = query.search
        parties.supplierPage = page
        parties.supplierHasNext = false
        if created == nil { parties.suppliers = [] }
        parties.suppliersLoaded = false
        parties.suppliersLoading = true
        parties.errorKey = nil
        let service = sessionService
        workspaceTasks.suppliers = Task { [weak self] in
            do {
                if search != nil { try await Task.sleep(for: .milliseconds(300)) }
                let response = try await service.loadSuppliers(for: active, query: query)
                let list = response.items
                guard let self, !Task.isCancelled, self.matchesActiveScope(active),
                    self.workspaceTasks.suppliersListRevision == revision
                else { return }
                let merged =
                    if let created, !list.contains(where: { $0.id == created.id }) {
                        [created] + list
                    } else {
                        list
                    }
                self.parties.suppliersLoading = false
                self.parties.suppliersLoaded = true
                self.parties.suppliers = merged
                self.parties.supplierHasNext = response.hasNext
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active),
                    self.workspaceTasks.suppliersListRevision == revision
                else { return }
                self.parties.suppliersLoading = false
                self.handlePartyError(error, forCustomer: false)
            }
        }
    }

}
