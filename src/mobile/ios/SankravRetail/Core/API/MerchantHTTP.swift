import Foundation

struct Request: Sendable {
    let route: String
    let body: Data?
    let bearer: String?
    var after: UUID?
    var query: [URLQueryItem] = []

    static func get(
        _ route: String,
        bearer: String? = nil,
        after: UUID? = nil,
        query: [URLQueryItem] = []
    ) -> Request {
        Request(route: route, body: nil, bearer: bearer, after: after, query: query)
    }

    static func post(_ route: String, _ message: some Encodable, bearer: String? = nil) throws -> Request {
        let encoded = try JSONEncoder().encode(message)
        return Request(route: route, body: encoded, bearer: bearer)
    }
}

struct Response: Sendable {
    let status: Int
    let data: Data
    var retryAfter: Date?

    func decode<Value: Decodable>(_ type: Value.Type = Value.self) throws -> Value {
        guard let result = try? MerchantJSON.decoder().decode(type, from: data) else {
            throw MerchantFailure.invalidResponse
        }
        return result
    }

    func validated() throws -> Response {
        guard (200...299).contains(status) else {
            let problem = try? decode(SafeProblem.self)
            throw MerchantFailure.rejected(
                status: status,
                code: problem?.code,
                retryAfter: retryAfter,
                enforced: problem?.enforced
            )
        }
        return self
    }

    private struct SafeProblem: Decodable {
        let code: String?
        let enforced: Bool?
    }
}

enum MerchantJSON {
    static func decoder() -> JSONDecoder {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .custom { source in
            let value = try source.singleValueContainer().decode(String.self)
            if let date = try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(value) {
                return date
            }
            return try Date.ISO8601FormatStyle().parse(value)
        }
        return decoder
    }
}

protocol MerchantTransport: Sendable {
    func send(_ request: Request) async throws -> Response
}

final class MerchantHTTP: MerchantTransport {
    private let base: URL?
    private let session: URLSession
    private let policy = RedirectPolicy()

    init(origin: String?, userAgent: String = "Sankrav Retail iOS") {
        base = Self.origin(origin)
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 20
        config.timeoutIntervalForResource = 45
        config.urlCache = nil
        config.httpCookieStorage = nil
        config.urlCredentialStorage = nil
        config.httpShouldSetCookies = false
        config.requestCachePolicy = .reloadIgnoringLocalCacheData
        config.httpAdditionalHeaders = ["User-Agent": userAgent]
        session = URLSession(configuration: config)
    }

    static func origin(_ value: String?) -> URL? {
        guard let value, let url = URL(string: value), let host = url.host, !host.isEmpty,
            url.user == nil, url.password == nil, url.query == nil, url.fragment == nil
        else { return nil }
        #if DEBUG
            if url.scheme == "http", ["localhost", "127.0.0.1", "::1"].contains(host) {
                return url
            }
        #endif
        guard url.scheme == "https" else { return nil }
        return url
    }

    func send(_ request: Request) async throws -> Response {
        guard let base else { throw MerchantFailure.unconfigured }
        var target = base.appending(path: request.route)
        var items = request.query
        if let cursor = request.after {
            items.append(URLQueryItem(name: "after", value: cursor.uuidString.lowercased()))
        }
        if !items.isEmpty {
            var components = URLComponents(url: target, resolvingAgainstBaseURL: false)
            components?.queryItems = items
            let encoded = components?.percentEncodedQuery?.replacingOccurrences(of: "+", with: "%2B")
            components?.percentEncodedQuery = encoded
            guard let url = components?.url else { throw MerchantFailure.invalidInput }
            target = url
        }
        var outgoing = URLRequest(url: target)
        outgoing.httpMethod = request.body == nil ? "GET" : "POST"
        outgoing.setValue("application/json", forHTTPHeaderField: "Accept")
        outgoing.httpBody = request.body
        if request.body != nil {
            outgoing.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }
        if let credential = request.bearer {
            outgoing.setValue("Bearer " + credential, forHTTPHeaderField: "Authorization")
        }
        do {
            let (bytes, response) = try await session.data(for: outgoing, delegate: policy)
            guard let http = response as? HTTPURLResponse else { throw MerchantFailure.invalidResponse }
            let delay = http.value(forHTTPHeaderField: "Retry-After")
            return Response(status: http.statusCode, data: bytes, retryAfter: Self.retryDate(delay))
        } catch let error as MerchantFailure {
            throw error
        } catch {
            throw MerchantFailure.offline
        }
    }

    static func retryDate(_ header: String?, now: Date = .now) -> Date? {
        guard let header else { return nil }
        if let seconds = Int(header), seconds >= 0 {
            return now.addingTimeInterval(TimeInterval(seconds))
        }
        let parser = DateFormatter()
        parser.locale = Locale(identifier: "en_US_POSIX")
        parser.timeZone = .gmt
        parser.dateFormat = "EEE, dd MMM yyyy HH:mm:ss zzz"
        return parser.date(from: header)
    }
}

// Do not follow a cross-origin redirect or allow a redirect to replay a credential-bearing POST.
private final class RedirectPolicy: NSObject, URLSessionTaskDelegate {
    func urlSession(
        _ session: URLSession,
        task: URLSessionTask,
        willPerformHTTPRedirection response: HTTPURLResponse,
        newRequest request: URLRequest
    ) async -> URLRequest? {
        nil
    }
}
