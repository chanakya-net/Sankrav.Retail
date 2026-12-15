import Foundation

struct ProductDTO: Decodable, Identifiable, Sendable {
    let id: String
    let name: String
    let barcode: String
    let uom: String
    let currentStock: Decimal
    let unitPrice: Decimal?
    let stockStatus: String
    let isActive: Bool
    let description: String?
    let hsnCode: String?

    var stockKey: String {
        guard isActive else { return "common_inactive" }
        switch stockStatus {
        case "critical": return "product_out_of_stock"
        case "runningLow": return "product_low_stock"
        default: return "product_in_stock"
        }
    }
}

enum ProductFilter: String, CaseIterable, Sendable {
    case all, active, inactive, runningLow, critical, inStock

    var label: String {
        switch self {
        case .all: "product_all"
        case .active: "common_active"
        case .inactive: "common_inactive"
        case .runningLow: "product_low_stock"
        case .critical: "product_out_of_stock"
        case .inStock: "product_in_stock"
        }
    }
}

enum ProductTaxMode: String, Decodable, Sendable {
    case regular = "Regular"
    case noGST = "NoGst"
    case composition = "Composition"
    case undeclared = "Undeclared"
}

enum ProductSupply: String, CaseIterable, Codable, Sendable {
    case taxable = "Taxable"
    case nilRated = "NilRated"
    case exempt = "Exempt"
    case nonGST = "NonGst"

    var label: String { "supply_" + rawValue.lowercased() }
}

struct ProductDraft: Codable, Equatable, Sendable {
    var name = ""
    var barcode = ""
    var description = ""
    var unit = "PCS"
    var precision = 0
    var active = true
    var hsn = ""
    var supply = ProductSupply.taxable
    var rate = "0"

    var fixedScale: Int? { ProductUnits.scales[unit.trimmed.uppercased()] }

    private var decimalRate: Decimal? {
        guard rate.trimmed.wholeMatch(of: /[0-9]{1,3}(\.[0-9]{1,2})?/) != nil else { return nil }
        return Decimal(string: rate.trimmed, locale: Locale(identifier: "en_US_POSIX"))
    }

    func validation(_ mode: ProductTaxMode) -> String? {
        if name.trimmed.isEmpty { return "product_name_required" }
        if barcode.trimmed.isEmpty { return "product_barcode_required" }
        if unit.trimmed.isEmpty { return "product_unit_required" }
        guard name.trimmed.utf16.count <= 180, barcode.trimmed.utf16.count <= 128, unit.trimmed.utf16.count <= 32,
            description.trimmed.utf16.count <= 1000, (0...3).contains(precision)
        else { return "validation_failed" }
        guard mode != .noGST else { return nil }
        if let code = hsn.nonempty, code.wholeMatch(of: /[0-9]{4}([0-9]{2}){0,2}/) == nil {
            return "product_hsn_invalid"
        }
        if mode == .regular && supply != .nonGST && hsn.nonempty == nil { return "product_hsn_required" }
        if supply == .taxable {
            guard let value = decimalRate, value <= 100, mode != .regular || value > 0 else {
                return "product_rate_invalid"
            }
        }
        return nil
    }

    func request(_ mode: ProductTaxMode) throws -> NewProduct {
        guard validation(mode) == nil else { throw MerchantFailure.invalidInput }
        let gst = mode != .noGST
        return NewProduct(
            name: name.trimmed,
            barcode: barcode.trimmed,
            description: description.nonempty,
            uom: unit.trimmed,
            quantityScale: fixedScale ?? precision,
            isActive: active,
            hsnCode: gst ? hsn.nonempty : nil,
            supplyClass: gst ? supply : .taxable,
            defaultTaxRatePercent: gst && supply == .taxable ? decimalRate ?? 0 : 0
        )
    }
}

struct NewProduct: Encodable, Sendable {
    let name: String
    let barcode: String
    let description: String?
    let uom: String
    let quantityScale: Int
    let isActive: Bool
    let hsnCode: String?
    let supplyClass: ProductSupply
    let defaultTaxRatePercent: Decimal
}

struct ProductEdit: Codable, Sendable {
    var draft: ProductDraft
    var transaction: UUID?
}

struct ProductsState: Sendable {
    var query = DirectoryQuery()
    var filter = ProductFilter.all
    var page: DirectoryPage<ProductDTO>?
    var edit: ProductEdit?
    var mode: ProductTaxMode?
    var replacementBarcode: String?
    var loading = false
    var saving = false
    var errorKey: String?
    var saved: String?
    var retryAt: Date?
    var cooling: Bool { retryAt != nil }
    mutating func offerBarcode(_ code: String) {
        guard let current = edit?.draft.barcode, !pending else { return }
        if current.trimmed.isEmpty || current == code {
            edit?.draft.barcode = code
        } else {
            replacementBarcode = code
        }
    }

    var adding: Bool { edit != nil && !pending }
    var pending: Bool { edit?.transaction != nil }
}
