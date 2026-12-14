import SwiftUI

struct IdentityView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand

    var body: some View {
        if model.logoutIncomplete {
            Notice(key: "logout_incomplete", tone: .error)
            MainAction("retry", action: model.logout)
        } else {
            identityForm
        }
    }

    @ViewBuilder private var identityForm: some View {
        Heading(model.identity.step.title)
        if model.phoneUnavailable {
            VStack(alignment: .leading, spacing: Measure.small) {
                if model.notice != "phone_unavailable" {
                    Text("phone_unavailable")
                        .font(.subheadline)
                        .foregroundStyle(brand.ink2)
                        .fixedSize(horizontal: false, vertical: true)
                }
                Button("retry", action: model.loadAvailability)
                    .buttonStyle(.bordered)
                    .controlSize(.large)
                    .accessibilityHint(Text("retry_phone"))
                    .accessibilityIdentifier("retry_phone")
            }
        }
        switch model.identity.step {
        case .login: login
        case .mail(let purpose): email(purpose)
        case .inbox(let purpose): inbox(purpose)
        case .phone(let purpose): phone(purpose)
        case .code(let purpose, let challenge): verification(purpose, challenge: challenge)
        }
    }

    @ViewBuilder private var login: some View {
        @Bindable var state = model
        GroupedSection {
            FormField(
                key: "identifier",
                value: $state.identity.identifier,
                contentType: .username,
                keyboard: .emailAddress
            )
            PasswordField(password: $state.identity.password, submit: model.login)
            MainAction("login", action: model.login)
        }
        VStack(spacing: Measure.small) {
            LinkAction("forgot_password") { model.navigate(.mail(.reset)) }
            if model.phoneEnabled {
                SecondaryAction("phone_login") { model.navigate(.phone(.login)) }
            }
            SectionDivider()
            SecondaryAction("signup") { model.navigate(.mail(.registration)) }
        }
    }

    @ViewBuilder private func email(_ purpose: EmailPurpose) -> some View {
        @Bindable var state = model
        if purpose == .registration {
            Text("email_description")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.muted)
                .fixedSize(horizontal: false, vertical: true)
        }
        GroupedSection {
            FormField(key: "email", value: $state.identity.email, contentType: .emailAddress, keyboard: .emailAddress)
            MainAction(purpose == .registration ? "verify_email" : "send_reset") { model.sendEmail(purpose) }
        }
        if purpose == .registration, model.phoneEnabled {
            SecondaryAction("phone_signup") { model.navigate(.phone(.enrollment)) }
        }
    }

    @ViewBuilder private func inbox(_ purpose: EmailPurpose) -> some View {
        Notice(key: purpose == .registration ? "verification_sent" : "reset_sent", tone: .success)
        GroupedSection {
            Text(verbatim: model.identity.maskedEmail)
                .privacySensitive()
            Text("browser_handoff")
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
            MainAction(purpose == .registration ? "resend" : "send_reset") { model.sendEmail(purpose) }
        }
        LinkAction("edit") { model.navigate(.mail(purpose)) }
    }

    @ViewBuilder private func phone(_ purpose: PhonePurpose) -> some View {
        @Bindable var state = model
        Text("phone_hint")
            .font(TypeScale.subheadline)
            .foregroundStyle(brand.muted)
            .fixedSize(horizontal: false, vertical: true)
        GroupedSection {
            FormField(key: "phone", value: $state.identity.phone, contentType: .telephoneNumber, keyboard: .phonePad)
            MainAction("send_code") { model.sendCode(purpose) }
        }
    }

    @ViewBuilder private func verification(_ purpose: PhonePurpose, challenge: PhoneChallenge) -> some View {
        @Bindable var state = model
        HighlightCard {
            Text(verbatim: challenge.maskedDestination)
                .font(TypeScale.headline)
                .foregroundStyle(brand.primaryInk)
        }
        GroupedSection {
            if purpose == .enrollment {
                AdaptiveRow(split: .equal) {
                    FormField(key: "first_name", value: $state.identity.firstName, contentType: .givenName)
                    FormField(key: "last_name", value: $state.identity.lastName, contentType: .familyName)
                }
            }
            FormField(key: "code_label", value: $state.identity.code, contentType: .oneTimeCode, keyboard: .numberPad)
            MainAction("verify_code") { model.verifyCode(purpose, challenge: challenge) }
        }
        TimelineView(.periodic(from: .now, by: 1)) { time in
            if time.date < challenge.resendAllowedAt {
                HStack(spacing: Measure.compact) {
                    Text("phone_resend_in").font(TypeScale.subheadline).foregroundStyle(brand.muted)
                    Text(challenge.resendAllowedAt, style: .timer)
                        .font(TypeScale.subheadline)
                        .foregroundStyle(brand.ink)
                        .monospacedDigit()
                }
            } else {
                LinkAction("resend_code") { model.sendCode(purpose) }
            }
        }
        LinkAction("edit") { model.navigate(.phone(purpose)) }
    }
}
