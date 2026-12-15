import SwiftUI

extension IdentityStep {
    var isEntry: Bool {
        switch self {
        case .login, .mail: true
        case .inbox, .phone, .code: false
        }
    }
}

struct IdentityView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.isExpandedLayout) private var expanded
    @AccessibilityFocusState private var errorFocused: Bool
    @State private var passwordVisible = false

    var body: some View {
        if model.logoutIncomplete {
            Notice(key: "logout_incomplete", tone: .error)
            MainAction("retry", action: model.logout)
        } else if model.identity.step.isEntry {
            ScrollViewReader { scroll in
                Form {
                    Section {
                        entryTitle
                            .padding(.vertical, Measure.regular)
                            .padding(.horizontal, Measure.compact)
                            .listRowBackground(FormSurface.transparent)
                            .listRowInsets(EdgeInsets())
                    }
                    if let notice = model.notice {
                        Text(LocalizedStringKey(notice))
                            .foregroundStyle(brand.dangerFg)
                            .accessibilityFocused($errorFocused)
                            .id("notice")
                    }
                    fields
                    phoneRetry
                }
                .font(.body)
                .frame(maxWidth: Measure.formWidth)
                .listSectionSpacing(Measure.section)
                .scrollContentBackground(.hidden)
                .scrollDismissesKeyboard(.interactively)
                .onChange(of: model.notice) { _, notice in
                    if notice != nil {
                        scroll.scrollTo("notice", anchor: .top)
                        errorFocused = true
                    }
                }
            }
        } else {
            Heading(model.identity.step.title)
            phoneRetry
            fields
        }
    }

    private var entryTitle: some View {
        let step = model.identity.step
        let title = expanded && step == .login ? "login" : step.title
        return VStack(alignment: .leading, spacing: Measure.medium) {
            if !expanded {
                HStack(spacing: Measure.small) {
                    BrandMark(size: step == .login ? Measure.action : Measure.brandSize)
                    if step != .login {
                        Text("app_name").font(TypeScale.brand)
                    }
                }
            }
            Heading(title)
            if case .mail(let purpose) = step {
                Text(purpose == .registration ? "email_description" : "reset_description")
                    .foregroundStyle(brand.ink2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .fixedSize(horizontal: false, vertical: true)
    }

    @ViewBuilder private var phoneRetry: some View {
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
    }

    @ViewBuilder private var fields: some View {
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
        Section {
            VStack(alignment: .leading, spacing: Measure.small) {
                entryField("identifier", value: $state.identity.identifier, contentType: .username)
                Divider()
                entryField("password", value: $state.identity.password, contentType: .password)
            }
        }
        Section {
            VStack(spacing: Measure.small) {
                submitButton("login", action: model.login)
                LinkAction("forgot_password") { model.navigate(.mail(.reset)) }
                if model.phoneEnabled {
                    LinkAction("phone_login") { model.navigate(.phone(.login)) }
                }
            }
            .buttonStyle(.borderless)
            .listRowInsets(EdgeInsets())
            .listRowBackground(FormSurface.transparent)
        }
        Section {
            LinkAction("signup") { model.navigate(.mail(.registration)) }
                .buttonStyle(.borderless)
                .listRowInsets(EdgeInsets())
                .listRowBackground(FormSurface.transparent)
        }
    }

    @ViewBuilder private func email(_ purpose: EmailPurpose) -> some View {
        @Bindable var state = model
        Section {
            entryField("email", value: $state.identity.email, contentType: .emailAddress)
        }
        Section {
            submitButton(purpose == .registration ? "verify_email" : "send_reset") { model.sendEmail(purpose) }
                .listRowInsets(EdgeInsets())
                .listRowBackground(FormSurface.transparent)
        }
        if purpose == .registration, model.phoneEnabled {
            Button("phone_signup") { model.navigate(.phone(.enrollment)) }
                .accessibilityIdentifier("phone_signup")
        }
    }

    private func entryField(_ key: String, value: Binding<String>, contentType: UITextContentType) -> some View {
        let password = contentType == .password
        let submit: (() -> Void)? = password ? { model.login() } : nil
        return VStack(alignment: .leading, spacing: Measure.none) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.subheadline)
                .lineLimit(nil)
                .fixedSize(horizontal: false, vertical: true)
                .foregroundStyle(brand.ink2)
                .padding(.vertical, Measure.micro)
                .accessibilityHidden(true)
            HStack(spacing: Measure.compact) {
                TouchTextField(
                    key: key,
                    value: value,
                    focused: .constant(false),
                    contentType: contentType,
                    keyboard: password ? .default : .emailAddress,
                    secure: password && !passwordVisible,
                    submit: submit
                )
                if password {
                    Button {
                        passwordVisible.toggle()
                    } label: {
                        Image(systemName: passwordVisible ? "eye.slash" : "eye")
                            .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                            .contentShape(Rectangle())
                    }
                    .buttonStyle(.borderless)
                    .foregroundStyle(brand.ink2)
                    .accessibilityLabel(Text(LocalizedStringKey(passwordVisible ? "hide_password" : "show_password")))
                }
            }
        }

    }

    private func submitButton(_ key: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.headline)
                .padding(.vertical, Measure.micro)
                .multilineTextAlignment(.center)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity)
        }
        .foregroundStyle(brand.primaryFg)
        .buttonStyle(.borderedProminent)
        .controlSize(.large)
        .accessibilityIdentifier(key)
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
