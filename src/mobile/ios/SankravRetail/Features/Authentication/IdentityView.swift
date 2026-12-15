import SwiftUI

struct IdentityView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.isExpandedLayout) private var expanded
    @AccessibilityFocusState private var errorFocused: Bool
    @State private var passwordVisible = false

    var body: some View {
        if model.logoutIncomplete {
            Notice(key: "logout_incomplete", tone: .error)
            MainAction("retry", action: model.logout)
        } else {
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
        }
    }

    private var entryTitle: some View {
        let step = model.identity.step
        let title = expanded && step == .login ? "login" : step.title
        return VStack(alignment: .leading, spacing: Measure.medium) {
            if !expanded && !(step.isVerification && textSize.isAccessibilitySize) {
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
            } else if case .phone = step {
                Text("phone_hint").foregroundStyle(brand.ink2)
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
        let keyboard: UIKeyboardType =
            switch contentType {
            case .telephoneNumber: .phonePad
            case .oneTimeCode: .numberPad
            case .emailAddress, .username: .emailAddress
            default: .default
            }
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
                    keyboard: keyboard,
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

    private func destination(_ title: LocalizedStringKey, value: String, edit: @escaping () -> Void) -> some View {
        ViewThatFits(in: .horizontal) {
            HStack(spacing: Measure.medium) {
                destinationText(title, value: value)
                    .fixedSize(horizontal: true, vertical: true)
                Spacer(minLength: Measure.small)
                editButton(edit)
            }
            VStack(alignment: .leading, spacing: Measure.micro) {
                destinationText(title, value: value)
                editButton(edit)
            }
        }
    }

    private func destinationText(_ title: LocalizedStringKey, value: String) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(title).font(.subheadline).foregroundStyle(brand.ink2)
            // Allow line breaks in a masked address without adding a visible hyphen to the domain.
            let display = value.replacingOccurrences(of: "@", with: "@\u{200B}")
                .replacingOccurrences(of: ".", with: ".\u{200B}")
            Text(verbatim: display)
                .font(textSize.isAccessibilitySize ? .subheadline.bold() : .headline)
                .accessibilityLabel(Text(verbatim: value))
                .privacySensitive()
        }
        .fixedSize(horizontal: false, vertical: true)
    }

    private func editButton(_ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text("edit").frame(minHeight: Measure.touch)
        }
        .buttonStyle(.borderless)
        .foregroundStyle(brand.primaryInk)
        .accessibilityIdentifier("edit")
    }

    @ViewBuilder private func inbox(_ purpose: EmailPurpose) -> some View {
        Section {
            destination("email", value: model.identity.maskedEmail) { model.navigate(.mail(purpose)) }
        }
        Section {
            VStack(alignment: .leading, spacing: Measure.medium) {
                Text(purpose == .registration ? "verification_sent" : "reset_sent")
                Text("browser_handoff")
                    .font(.subheadline)
                    .foregroundStyle(brand.ink2)
            }
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, Measure.small)
            .padding(.horizontal, Measure.compact)
            .listRowInsets(EdgeInsets())
            .listRowBackground(FormSurface.transparent)
        }
        Section {
            VStack(spacing: Measure.medium) {
                submitButton("back_to_login") { model.navigate(.login) }
                    .accessibilityIdentifier("return_to_login")
                SecondaryAction(purpose == .registration ? "resend" : "resend_reset") {
                    model.sendEmail(purpose)
                }
                .accessibilityIdentifier(purpose == .registration ? "resend" : "send_reset")
            }
            .listRowInsets(EdgeInsets())
            .listRowBackground(FormSurface.transparent)
        }
    }

    @ViewBuilder private func phone(_ purpose: PhonePurpose) -> some View {
        @Bindable var state = model
        Section {
            entryField("phone", value: $state.identity.phone, contentType: .telephoneNumber)
        }
        Section {
            MainAction("send_code") { model.sendCode(purpose) }
                .disabled(model.identity.phone.trimmed.isEmpty)
                .listRowInsets(EdgeInsets())
                .listRowBackground(FormSurface.transparent)
        }
    }

    @ViewBuilder private func verification(_ purpose: PhonePurpose, challenge: PhoneChallenge) -> some View {
        @Bindable var state = model
        Section {
            destination("code_sent_to", value: challenge.maskedDestination) { model.navigate(.phone(purpose)) }
            TimelineView(.explicit([Date.distantPast, challenge.expiresAt])) { _ in
                if challenge.expiresAt <= .now {
                    Notice(key: "code_expired", tone: .attention)
                } else {
                    VStack(alignment: .leading, spacing: Measure.small) {
                        entryField("code_label", value: $state.identity.code, contentType: .oneTimeCode)
                            .privacySensitive()
                            .id(challenge.challengeId)
                        if purpose == .enrollment {
                            Divider()
                            entryField("first_name", value: $state.identity.firstName, contentType: .givenName)
                            Divider()
                            entryField("last_name", value: $state.identity.lastName, contentType: .familyName)
                        }
                    }
                }
            }
        }
        Section {
            TimelineView(.periodic(from: .now, by: 1)) { time in
                codeActions(purpose, challenge: challenge, now: time.date)
            }
            .listRowInsets(EdgeInsets())
            .listRowBackground(FormSurface.transparent)
        }
    }

    private func codeActions(_ purpose: PhonePurpose, challenge: PhoneChallenge, now: Date) -> some View {
        let expired = now >= challenge.expiresAt
        return VStack(spacing: Measure.medium) {
            if !expired {
                submitButton(purpose == .enrollment ? "register_account" : "verify_code") {
                    model.verifyCode(purpose, challenge: challenge)
                }
                .accessibilityIdentifier("verify_code")
            }
            if now < challenge.resendAllowedAt {
                HStack(spacing: Measure.compact) {
                    Text("phone_resend_in").foregroundStyle(brand.muted)
                        .fixedSize(horizontal: false, vertical: true)
                    Text(challenge.resendAllowedAt, style: .timer)
                        .monospacedDigit()
                        .fixedSize()
                }
                .font(.subheadline)
                .frame(maxWidth: .infinity)
            } else if expired {
                submitButton("resend_code") { model.sendCode(purpose) }
            } else {
                SecondaryAction("resend_code") { model.sendCode(purpose) }
            }
        }
    }
}
