import SwiftUI

struct ControlGalleryView: View {
    @State private var identifier = ""

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.regular) {
                Heading("login_title")
                HighlightCard {
                    Text("welcome").font(TypeScale.subheadline)
                }
                GroupedSection {
                    FormField(key: "email", value: $identifier)
                    MainAction("login") {}
                    SecondaryAction("account_continue") {}
                }
                GroupedSection {
                    ChoiceRow(key: "gst_registered", selected: true) {}
                    ChoiceRow(key: "gst_unregistered", selected: false) {}
                }
                Notice(key: "trial_applied", tone: .success)
                Notice(key: "trial_pending", tone: .attention)
                Notice(key: "invalid_credentials", tone: .error)
                Notice(key: "account_mfa", tone: .information)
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
