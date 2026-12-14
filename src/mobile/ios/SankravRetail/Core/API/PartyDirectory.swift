import Foundation

struct DirectoryQuery: Sendable {
    var page = 1
    var search = ""
    static let size = 20

    var items: [URLQueryItem] {
        [
            URLQueryItem(name: "pageNumber", value: String(page)),
            URLQueryItem(name: "pageSize", value: String(Self.size)),
            URLQueryItem(name: "search", value: search.trimmed),
        ]
    }
}

struct DirectoryPage<Item: Decodable & Sendable & Identifiable>: Decodable, Sendable where Item.ID == String {
    let items: [Item]
    let pageSize: Int
    let pageNumber: Int
    let totalCount: Int

    var hasNext: Bool { pageNumber < 1 + (max(1, totalCount) - 1) / DirectoryQuery.size }

    func validated(for query: DirectoryQuery) throws -> Self {
        let ids = items.map(\.id)
        guard pageNumber == query.page, pageSize == DirectoryQuery.size, items.count <= pageSize,
            totalCount >= items.count,
            ids.allSatisfy({ !$0.trimmed.isEmpty }), Set(ids).count == ids.count
        else { throw MerchantFailure.invalidResponse }
        return self
    }
}
