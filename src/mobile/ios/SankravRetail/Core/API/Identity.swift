import Foundation

extension MerchantSession {
    func phoneEnabled() async -> Bool {
        struct Availability: Decodable {
            let enabled: Bool
        }
        let reply = try? await transport.send(.get("auth/phone/availability")).validated().decode(Availability.self)
        return reply?.enabled == true
    }

    func passwordLogin(identifier: String, password: String) async throws -> Account {
        let request = try Request.post("auth/login", ["identifier": identifier, "password": password])
        return try await signIn(request)
    }

    func sendEmail(_ purpose: EmailPurpose, to address: String) async throws {
        let path = purpose == .reset ? "auth/password-reset/request" : "auth/enrollment/email/request"
        let request = try Request.post(path, ["email": address])
        _ = try await transport.send(request).validated()
    }

    func requestCode(_ purpose: PhonePurpose, number: String) async throws -> PhoneChallenge {
        let request = try Request.post("auth/phone/\(purpose.rawValue)/request", ["phoneNumber": number])
        return try await transport.send(request).validated().decode()
    }

    func confirmCode(_ input: PhoneConfirmation) async throws -> Account {
        guard input.challenge.expiresAt > .now else { throw MerchantFailure.invalidInput }
        var payload = ["challengeId": input.challenge.challengeId.uuidString, "code": input.code]
        if input.purpose == .enrollment {
            payload["firstName"] = input.firstName
            payload["lastName"] = input.lastName
        }
        let request = try Request.post("auth/phone/\(input.purpose.rawValue)/confirm", payload)
        return try await signIn(request)
    }
}
