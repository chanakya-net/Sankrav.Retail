import SwiftUI

struct FormField: View {
    @Environment(\.brand) private var brand
    let key: String
    @Binding var value: String
    var contentType: UITextContentType?
    var keyboard: UIKeyboardType = .default
    var uppercase = false
    @State private var focused = false

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityHidden(true)
            TouchTextField(
                key: key,
                value: $value,
                focused: $focused,
                contentType: contentType,
                keyboard: keyboard,
                uppercase: uppercase
            )
            .modifier(FormFieldStyle(focused: focused))
        }
    }
}

struct PasswordField: View {
    @Environment(\.brand) private var brand
    @Binding var password: String
    var submit: (() -> Void)?
    @State private var visible = false
    @State private var focused = false

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text("password")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityHidden(true)
            HStack(spacing: Measure.compact) {
                TouchTextField(
                    key: "password",
                    value: $password,
                    focused: $focused,
                    contentType: .password,
                    secure: !visible,
                    submit: submit
                )
                Button {
                    visible.toggle()
                } label: {
                    Image(systemName: visible ? "eye.slash" : "eye")
                        .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                        .contentShape(Rectangle())
                }
                .accessibilityLabel(Text(LocalizedStringKey(visible ? "hide_password" : "show_password")))
                .foregroundStyle(brand.ink2)
            }
            .modifier(FormFieldStyle(focused: focused))
        }
    }
}

struct MainAction: View {
    let key: String
    let perform: () -> Void

    init(_ key: String, action: @escaping () -> Void) {
        self.key = key
        perform = action
    }

    var body: some View {
        Button(action: perform) {
            Text(LocalizedStringKey(key))
        }
        .buttonStyle(CallToActionStyle())
        .accessibilityIdentifier(key)
    }
}

struct SecondaryAction: View {
    let key: String
    let perform: () -> Void

    init(_ key: String, action: @escaping () -> Void) {
        self.key = key
        perform = action
    }

    var body: some View {
        Button(action: perform) {
            Text(LocalizedStringKey(key))
        }
        .buttonStyle(SecondaryActionStyle())
        .accessibilityIdentifier(key)
    }
}

struct LinkAction: View {
    @Environment(\.brand) private var brand
    let key: String
    let perform: () -> Void

    init(_ key: String, action: @escaping () -> Void) {
        self.key = key
        perform = action
    }

    var body: some View {
        Button(action: perform) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.headline)
                .multilineTextAlignment(.center)
                .fixedSize(horizontal: false, vertical: true)
                .padding(.horizontal, Measure.small)
                .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                .contentShape(Rectangle())
        }
        .foregroundStyle(brand.primaryInk)
        .frame(maxWidth: .infinity)
        .accessibilityIdentifier(key)
    }
}

struct Notice: View {
    typealias Tone = NoticeTone
    @Environment(\.brand) private var brand
    let key: String
    var tone = Tone.information

    var body: some View {
        let appearance = brand.notice(tone)
        HStack(alignment: .top, spacing: Measure.small) {
            Image(systemName: appearance.symbol)
                .font(TypeScale.headline)
                .foregroundStyle(appearance.icon)
                .accessibilityHidden(true)
            Text(LocalizedStringKey(key))
                .font(TypeScale.subheadline)
                .foregroundStyle(appearance.text)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(Measure.regular)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(appearance.background, in: .rect(cornerRadius: Measure.controlRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.controlRadius)
                .stroke(appearance.border, lineWidth: Measure.hairline)
        }
        .accessibilityElement(children: .combine)
        .accessibilityIdentifier(key)
    }
}

struct Heading: View {
    @Environment(\.locale) private var locale
    let key: String

    init(_ key: String) { self.key = key }

    var body: some View {
        if locale.language.languageCode == .english {
            Text(LocalizedStringKey(key))
                .font(TypeScale.heading)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityAddTraits(.isHeader)
                .accessibilityIdentifier(key)
        } else {
            AccessibleHeading(key: key)
        }
    }
}

struct Fact<Content: View>: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let key: String
    @ViewBuilder var value: () -> Content

    var body: some View {
        Group {
            if textSize.isAccessibilitySize {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(LocalizedStringKey(key))
                        .font(TypeScale.subheadline)
                        .foregroundStyle(brand.muted)
                        .fixedSize(horizontal: false, vertical: true)
                    value()
                        .font(TypeScale.body)
                        .foregroundStyle(brand.ink)
                        .multilineTextAlignment(.leading)
                        .fixedSize(horizontal: false, vertical: true)
                }
            } else {
                HStack(alignment: .firstTextBaseline, spacing: Measure.regular) {
                    Text(LocalizedStringKey(key))
                        .font(TypeScale.subheadline)
                        .foregroundStyle(brand.muted)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: Measure.small)
                    value()
                        .font(TypeScale.body)
                        .foregroundStyle(brand.ink)
                        .multilineTextAlignment(.trailing)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }
}

struct ChoiceRow: View {
    @Environment(\.brand) private var brand
    let key: String
    let selected: Bool
    let choose: () -> Void

    var body: some View {
        Button(action: choose) {
            HStack(spacing: Measure.small) {
                Text(LocalizedStringKey(key))
                    .font(selected ? TypeScale.headline : TypeScale.body)
                    .foregroundStyle(selected ? brand.primaryInk : brand.ink)
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: Measure.small)
                if selected {
                    Image(systemName: "checkmark")
                        .font(TypeScale.headline)
                        .foregroundStyle(brand.primary)
                        .accessibilityHidden(true)
                }
            }
            .modifier(CardRowSurface(selected: selected))
        }
        .accessibilityAddTraits(selected ? .isSelected : [])
        .accessibilityIdentifier(key)
    }
}

struct RecoveryActions: View {
    let matches: Bool
    let hasNext: Bool
    let resolve: (Bool) -> Void

    var body: some View {
        if matches || !hasNext {
            VStack(spacing: Measure.small) {
                if matches { MainAction("party_found") { resolve(true) } }
                if !hasNext {
                    if matches {
                        SecondaryAction("party_review_retry") { resolve(false) }
                    } else {
                        MainAction("party_review_retry") { resolve(false) }
                    }
                }
            }
        }
    }
}
