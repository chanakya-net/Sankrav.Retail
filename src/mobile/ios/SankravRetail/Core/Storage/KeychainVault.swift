import Foundation
import Security
import Synchronization

enum VaultKey: Hashable, Sendable {
    case session
    case accountLogin
    case firstShopProof
    case accountMFA
    case accountDevice
    case accountReturn
    case revocations
    case signedOut
    case draft(UUID)
    case party(UUID, UUID)
    case product(UUID, UUID)
    case shop(UUID)
    case trial(UUID, UUID)
    case affiliation(UUID, UUID)

    var name: String {
        switch self {
        case .session: "session-v1"
        case .accountLogin: "account-login"
        case .firstShopProof: "first-shop-proof"
        case .accountMFA: "account-mfa"
        case .accountDevice: "account-device"
        case .accountReturn: "account-return"
        case .revocations: "account-revocations"
        case .product(let user, let shop): "product-v1.\(user).\(shop)"
        case .party(let user, let shop): "party-v1.\(user).\(shop)"
        case .draft(let user): "draft-v1.\(user)"
        case .signedOut: "session-logout-v1"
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
        if key == .signedOut { return try Installation.logoutMarker(service) }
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
        if key == .signedOut {
            try Installation.setLoggedOut(data != nil, service: service)
            return
        }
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
        let account: String
        switch key {
        case .session, .draft, .party, .product, .accountLogin, .firstShopProof, .accountMFA, .accountDevice,
            .accountReturn,
            .revocations:
            account = try Installation.identifier() + "." + key.name
        default: account = key.name
        }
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

    // A Keychain failure must not also prevent the local sign-out fence. The
    // installation directory is excluded from backup. The marker contains no secret.
    private static func markerFile(_ service: String) throws -> URL {
        let id = try identifier()
        return URL.applicationSupportDirectory.appending(path: "PrivateInstallation")
            .appending(path: service + "." + id + ".logout")
    }

    static func logoutMarker(_ service: String) throws -> Data? {
        let url = try markerFile(service)
        do {
            return try Data(contentsOf: url)
        } catch CocoaError.fileReadNoSuchFile {
            return nil
        } catch {
            throw MerchantFailure.storage
        }
    }

    static func setLoggedOut(_ value: Bool, service: String) throws {
        let url = try markerFile(service)
        do {
            if value {
                try Data([1]).write(to: url, options: [.atomic, .completeFileProtection])
            } else if try logoutMarker(service) != nil {
                try FileManager.default.removeItem(at: url)
            }
        } catch {
            throw MerchantFailure.storage
        }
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
