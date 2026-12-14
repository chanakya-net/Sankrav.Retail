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
        field.accessibilityIdentifier = key
        context.coordinator.component = self
        let brand = context.environment.brand
        let label = context.environment.locale.catalogValue(key)
        field.accessibilityLabel = label
        field.textColor = UIColor(brand.ink)
        field.tintColor = UIColor(brand.primary)
        field.textContentType = contentType
        field.keyboardType = keyboard
        field.autocapitalizationType = uppercase ? .allCharacters : .none
        field.returnKeyType = submit == nil ? .done : .go
        field.isEnabled = context.environment.isEnabled
        let font = UIFont(name: "IBMPlexSans-Regular", size: 17) ?? UIFont.preferredFont(forTextStyle: .body)
        field.font = UIFontMetrics(forTextStyle: .body).scaledFont(for: font, compatibleWith: field.traitCollection)
        if field.isSecureTextEntry != secure {
            let selection = field.selectedTextRange
            field.isSecureTextEntry = secure
            field.selectedTextRange = selection
        }
        if field.text != value, field.markedTextRange == nil { field.text = value }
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
