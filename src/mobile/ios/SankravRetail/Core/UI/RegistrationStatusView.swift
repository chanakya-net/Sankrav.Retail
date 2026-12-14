import SwiftUI

struct RegistrationStatusView: View {
    let status: String?

    var body: some View {
        if status?.trimmed.lowercased() == "active" {
            Notice(key: "gst_fetched", tone: .success)
            Fact(key: "gst_status") { Text("common_active") }
        } else {
            Notice(key: "gst_check_status", tone: .attention)
            if let label = status?.nonempty {
                Fact(key: "gst_status") { Text(verbatim: label) }
            }
        }
    }
}
