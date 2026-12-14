import Foundation
import Security
import Synchronization

enum VaultKey: Hashable, Sendable {
    case session
    case shop(UUID)
    case trial(UUID, UUID)
    case affiliation(UUID, UUID)

    var name: String {
        switch self {
        case .session: "session-v1"
        case .shop(let user): "first-shop-v1.\(user)"
        case .affiliation(let user, let shop): "affiliation-v1.\(user).\(shop)"
        case .trial(let user, let shop): "trial-v1.\(user).\(shop)"
        }
    }
}

// Synchronous only within the session actor. Each replacement is a single atomic Keychain operation.
protocol SecureVault: Sendable {
    func read(_ key: VaultKey) throws -> Data?
    func replace(_ data: Data?, for key: VaultKey) throws
}

extension SecureVault {
    func load<T: Decodable>(_ type: T.Type, from key: VaultKey) throws -> T? {
        guard let data = try read(key) else { return nil }
        guard let value = try? JSONDecoder().decode(type, from: data) else {
            throw MerchantFailure.storage
        }
        return value
    }

    func save(_ value: some Encodable, for key: VaultKey) throws {
        guard let data = try? JSONEncoder().encode(value) else {
            throw MerchantFailure.storage
        }
        try replace(data, for: key)
    }
}

struct KeychainVault: SecureVault {
    private let service: String

    init(bundleID: String) {
        service = bundleID + ".merchant"
    }

    func read(_ key: VaultKey) throws -> Data? {
        var query = try query(for: key)
        query[kSecReturnData] = true
        query[kSecMatchLimit] = kSecMatchLimitOne
        var item: CFTypeRef?
        let result = SecItemCopyMatching(query as CFDictionary, &item)
        if result == errSecItemNotFound { return nil }
        guard result == errSecSuccess, let data = item as? Data else { throw MerchantFailure.storage }
        return data
    }

    func replace(_ data: Data?, for key: VaultKey) throws {
        let query = try query(for: key)
        guard let data else {
            let status = SecItemDelete(query as CFDictionary)
            guard status == errSecSuccess || status == errSecItemNotFound else { throw MerchantFailure.storage }
            return
        }
        let values: [CFString: Any] = [
            kSecValueData: data,
            kSecAttrAccessible: kSecAttrAccessibleWhenUnlockedThisDeviceOnly,
        ]
        let result = SecItemUpdate(query as CFDictionary, values as CFDictionary)
        if result == errSecItemNotFound {
            let item = query.merging(values) { _, new in new }
            guard SecItemAdd(item as CFDictionary, nil) == errSecSuccess else { throw MerchantFailure.storage }
        } else if result != errSecSuccess {
            throw MerchantFailure.storage
        }
    }

    private func query(for key: VaultKey) throws -> [CFString: Any] {
        // A ThisDeviceOnly item may outlive uninstall. Bind credentials to a non-backed-up installation.
        // Unsettled operations remain recoverable after fresh sign-in by the original user and shop.
        let account = key == .session ? try Installation.identifier() + "." + key.name : key.name
        return [
            kSecClass: kSecClassGenericPassword,
            kSecAttrService: service,
            kSecAttrAccount: account,
            kSecAttrSynchronizable: false,
        ]
    }
}

private enum Installation {
    static let lock = Mutex<Void>(())

    static func identifier() throws -> String {
        try lock.withLock { _ in try loadOrCreate() }
    }

    private static func loadOrCreate() throws -> String {
        do {
            var directory = URL.applicationSupportDirectory.appending(
                path: "PrivateInstallation",
                directoryHint: .isDirectory
            )
            let file = directory.appending(path: "identity")
            let files = FileManager.default
            if !files.fileExists(atPath: file.path(percentEncoded: false)) {
                try files.createDirectory(at: directory, withIntermediateDirectories: true)
                var flags = URLResourceValues()
                flags.isExcludedFromBackup = true
                try directory.setResourceValues(flags)
                let bytes = Data(UUID().uuidString.utf8)
                try bytes.write(to: file, options: [.atomic, .completeFileProtection])
            }
            let value = try String(contentsOf: file, encoding: .utf8)
            guard UUID(uuidString: value) != nil else { throw MerchantFailure.storage }
            return value
        } catch {
            throw MerchantFailure.storage
        }
    }
}
