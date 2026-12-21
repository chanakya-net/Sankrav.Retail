import SwiftUI

struct IdentityView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.isExpandedLayout) private var expanded
    @AccessibilityFocusState private var errorFocused: Bool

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
                    MainAction("account_continue", action: model.login)
                    if model.notice == "account_email" {
                        SecondaryAction("account_open", action: model.openAccount)
                    }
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
        VStack(alignment: .leading, spacing: Measure.medium) {
            if !expanded { BrandMark(size: Measure.action) }
            Heading(expanded ? "login" : "login_title")
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .fixedSize(horizontal: false, vertical: true)
    }
}
