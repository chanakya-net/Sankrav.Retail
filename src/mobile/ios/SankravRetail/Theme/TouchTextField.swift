import SwiftUI

// SwiftUI's padded TextField exposes only its intrinsic line height to accessibility.
// Keep the actual first responder, hit region and accessibility frame the same size.
struct TouchTextField: UIViewRepresentable {
    let key: String
    @Binding var value: String
    @Binding var focused: Bool
    var contentType: UITextContentType?
    var keyboard = UIKeyboardType.default
    var uppercase = false
    var secure = false
    var submit: (() -> Void)?

    func makeCoordinator() -> Coordinator {
        Coordinator(self)
    }

    func makeUIView(context: Context) -> UITextField {
        let field = UITextField()
        field.delegate = context.coordinator
        field.addTarget(context.coordinator, action: #selector(Coordinator.update(_:)), for: .editingChanged)
        field.adjustsFontForContentSizeCategory = true
        field.autocorrectionType = .no
        field.spellCheckingType = .no
        field.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        return field
    }

    func updateUIView(_ field: UITextField, context: Context) {
        context.coordinator.component = self
        let brand = context.environment.brand
        let label = context.environment.locale.catalogValue(key)
        let baseFont = UIFont(name: "IBMPlexSans-Regular", size: 17) ?? UIFont.preferredFont(forTextStyle: .body)
        let scaledFont = UIFontMetrics(forTextStyle: .body)
            .scaledFont(for: baseFont, compatibleWith: field.traitCollection)
        assign(field, \.accessibilityIdentifier, key)
        assign(field, \.accessibilityLabel, label)
        assign(field, \.textColor, UIColor(brand.ink))
        assign(field, \.tintColor, UIColor(brand.primary))
        assign(field, \.textContentType, contentType)
        assign(field, \.keyboardType, keyboard)
        assign(field, \.autocapitalizationType, uppercase ? .allCharacters : .none)
        assign(field, \.returnKeyType, submit == nil ? .done : .go)
        assign(field, \.isEnabled, context.environment.isEnabled)
        assign(field, \.font, scaledFont)
        if field.isSecureTextEntry != secure {
            let selection = field.selectedTextRange
            field.isSecureTextEntry = secure
            field.selectedTextRange = selection
        }
        if field.text != value, field.markedTextRange == nil { field.text = value }
    }

    private func assign<Value: Equatable>(
        _ field: UITextField,
        _ path: ReferenceWritableKeyPath<UITextField, Value>,
        _ value: Value
    ) {
        if field[keyPath: path] != value {
            field[keyPath: path] = value
        }
    }

    func sizeThatFits(_ proposal: ProposedViewSize, uiView: UITextField, context: Context) -> CGSize? {
        guard let width = proposal.width, width.isFinite else { return nil }
        let lineHeight = uiView.font?.lineHeight ?? Measure.touch
        let height = max(Measure.action, lineHeight + Measure.small)
        return CGSize(width: width, height: height)
    }

    @MainActor
    final class Coordinator: NSObject, UITextFieldDelegate {
        var component: TouchTextField

        init(_ component: TouchTextField) {
            self.component = component
        }

        @objc func update(_ sender: UITextField) {
            if sender.markedTextRange == nil { component.value = sender.text ?? "" }
        }

        func textFieldDidBeginEditing(_ textField: UITextField) {
            component.focused = true
        }

        func textFieldDidEndEditing(_ textField: UITextField) {
            component.focused = false
        }

        func textFieldShouldReturn(_ textField: UITextField) -> Bool {
            textField.resignFirstResponder()
            component.submit?()
            return true
        }
    }
}
