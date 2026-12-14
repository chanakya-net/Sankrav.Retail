import SwiftUI

struct ControlGalleryView: View {
    @State private var identifier = ""
    @State private var password = ""

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                Heading("login_title")
                HighlightCard {
                    Text("welcome").font(TypeScale.subheadline)
                }
                GroupedSection {
                    FormField(key: "identifier", value: $identifier)
                    PasswordField(password: $password)
                    MainAction("login") {}
                    SecondaryAction("signup") {}
                    LinkAction("forgot_password") {}
                }
                GroupedSection {
                    ChoiceRow(key: "gst_registered", selected: true) {}
                    ChoiceRow(key: "gst_unregistered", selected: false) {}
                }
                Notice(key: "verification_sent", tone: .success)
                Notice(key: "trial_pending", tone: .attention)
                Notice(key: "invalid_credentials", tone: .error)
                Notice(key: "browser_handoff", tone: .information)
            }
            .padding(Measure.section)
            .frame(maxWidth: Measure.formWidth, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
    }
}

#Preview {
    ControlGalleryView().modifier(MerchantStyle(palette: "ib-default"))
}
