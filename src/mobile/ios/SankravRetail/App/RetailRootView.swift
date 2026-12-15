import SwiftUI

struct RetailRootView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.scenePhase) private var phase
    @Binding var appearance: Brightness
    @Binding var palette: String
    @Binding var language: String
    @State private var showingPreferences = false
    @State private var confirmingDeletion = false
    @AccessibilityFocusState private var errorFocused: Bool

    var body: some View {
        @Bindable var state = model
        GeometryReader { proxy in
            if let shop = model.dashboardShop {
                DashboardView(
                    shop: shop,
                    preferences: PreferencesMenu(showsLabel: true) { showingPreferences = true },
                    confirmingDeletion: $confirmingDeletion
                )
                .id(shop.id)
            } else {
                let regions = AdaptiveRegions(proxy, text: textSize)
                ZStack {
                    if let aside = regions.aside {
                        BrandPanelView().placed(in: aside)
                    }
                    taskPane(compact: regions.aside == nil)
                        .placed(in: regions.form)
                }
            }
        }
        .background {
            if model.destination == .identity {
                FormSurface.grouped.ignoresSafeArea()
            }
        }
        .sheet(isPresented: $showingPreferences) {
            AppearanceSettings(appearance: $appearance, palette: $palette, language: $language)
                .environment(\.locale, Locale(identifier: language))
                .modifier(MerchantStyle(palette: palette))
                .preferredColorScheme(appearance.scheme)
        }
        .sheet(isPresented: $state.showingShopPicker) {
            if let account = model.account {
                ShopSwitchSheet(account: account)
            }
        }
        .alert("delete_account", isPresented: $confirmingDeletion) {
            Button("send_request", role: .destructive) { model.requestDeletion() }
            Button("cancel", role: .cancel) {}
        } message: {
            Text("deletion_warning")
        }
        .alert(
            Text(model.deletionNotice == "deletion_requested" ? "request_received" : "delete_account"),
            isPresented: deletionResult
        ) {
            Button("done", action: model.dismissDeletionNotice)
        } message: {
            Text(LocalizedStringKey(model.deletionNotice ?? "loading"))
        }
        .overlay {
            if phase != .active {
                brand.bg.ignoresSafeArea().overlay { BrandMark(size: Measure.markSize) }
            }
        }
    }

    private var deletionResult: Binding<Bool> {
        Binding(
            get: { model.deletionNotice != nil && model.deletionNotice != "loading" },
            set: { if !$0 { model.dismissDeletionNotice() } }
        )
    }

    @ViewBuilder private func taskPane(compact: Bool) -> some View {
        if model.destination == .identity && !model.logoutIncomplete {
            VStack(spacing: Measure.none) {
                headerControls(compact: false)
                    .padding(.horizontal, Measure.regular)
                    .padding(.top, Measure.compact)
                IdentityView()
                    .id(model.identity.step.title)
                    .environment(\.isExpandedLayout, !compact)
                    .disabled(model.busy)
                    .frame(maxWidth: .infinity)
            }
            .background(FormSurface.grouped)
        } else {
            workflowPane(compact: compact)
        }
    }

    private func workflowPane(compact: Bool) -> some View {
        VStack(spacing: Measure.none) {
            headerControls(compact: compact)
                .modifier(TopBarSurface())
            ScrollViewReader { scroll in
                GeometryReader { viewport in
                    ScrollView {
                        VStack(alignment: .leading, spacing: Measure.section) {
                            if let notice = model.notice {
                                Notice(key: notice, tone: .error)
                                    .accessibilityFocused($errorFocused)
                                    .id("notice")
                            }
                            if model.deletionRequested { Notice(key: "deletion_requested", tone: .success) }
                            task.disabled(model.busy)
                        }
                        .frame(maxWidth: canvasWidth, alignment: .leading)
                        .padding(.horizontal, compact ? Measure.regular : Measure.wide)
                        .padding(.vertical, Measure.section)
                        .frame(maxWidth: .infinity)
                        .frame(minHeight: viewport.size.height, alignment: workflowAlignment)
                        .environment(\.isExpandedLayout, !compact)
                        .id("task")
                    }
                    .scrollDismissesKeyboard(.interactively)
                    .onChange(of: model.notice) { _, notice in
                        if notice != nil {
                            scroll.scrollTo("notice", anchor: .top)
                            errorFocused = true
                        }
                    }
                    .onChange(of: activeTask) { _, _ in scroll.scrollTo("task", anchor: .top) }
                }
            }
        }
    }

    private var workflowAlignment: Alignment {
        switch model.destination {
        case .shop, .trial, .selection, .uncertain, .recovery: .top
        default: .center
        }
    }

    private var canvasWidth: CGFloat {
        switch model.destination {
        case .shop, .selection, .trial: Measure.wideFormWidth
        case .startup, .identity, .recovery, .uncertain: Measure.formWidth
        }
    }

    private var activeTask: String {
        switch model.destination {
        case .identity: model.identity.step.title
        case .shop: model.shop.step.title
        case .selection: "select_shop"
        case .trial: model.trial.taskTitle
        case .startup: "loading"
        case .recovery, .uncertain: "shop_recovery"
        }
    }

    private func headerControls(compact: Bool) -> some View {
        HStack(spacing: Measure.small) {
            if model.destination == .identity, model.identity.step != .login {
                Button {
                    model.navigate(.login)
                } label: {
                    Image(systemName: "chevron.backward")
                        .font(TypeScale.headline)
                        .foregroundStyle(brand.primaryInk)
                        .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                        .contentShape(Rectangle())
                }
                .disabled(model.busy)
                .accessibilityLabel(Text("back_to_login"))
                .accessibilityIdentifier("back_to_login")
            } else if compact {
                BrandMark(size: Measure.brandSize)
                if !textSize.isAccessibilitySize {
                    Text("app_name")
                        .font(TypeScale.title3)
                        .foregroundStyle(brand.ink)
                }
            }
            Spacer()
            if model.busy { ProgressView().accessibilityLabel(Text("loading")) }
            PreferencesMenu { showingPreferences = true }
            if let account = model.account {
                Menu {
                    if account.shop != nil && account.memberships.count > 1 {
                        Button("switch_shop") { model.chooseShop() }
                    }
                    Button("logout") { model.logout() }
                    Button("delete_account", role: .destructive) { confirmingDeletion = true }
                        .disabled(model.deletionRequested)
                } label: {
                    Image(systemName: "person.crop.circle")
                        .font(TypeScale.title3)
                        .foregroundStyle(brand.ink2)
                        .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                        .contentShape(Rectangle())
                }
                .disabled(model.busy)
                .accessibilityLabel(Text("app_name"))
                .accessibilityIdentifier("accountMenu")
            }
        }
    }

    @ViewBuilder private var task: some View {
        switch model.destination {
        case .startup:
            GroupedSection {
                ProgressView("loading")
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, Measure.section)
            }
        case .identity: IdentityView()
        case .selection(let choices): ShopSelectionView(choices: choices)
        case .shop: ShopSetupView()
        case .trial: TrialView()
        case .uncertain, .recovery:
            let uncertain = model.destination == .uncertain
            Heading(uncertain ? "shop_check" : "shop_help")
            if uncertain {
                Text("shop_unknown")
                    .font(TypeScale.body)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Text("review_shops")
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
            MainAction("refresh", action: model.recover)
        }
    }
}

struct PreferencesMenu: View {
    @Environment(\.brand) private var brand
    var showsLabel = false
    let open: () -> Void

    var body: some View {
        Button(action: open) {
            if showsLabel {
                DashboardRow(key: "appearance_language", symbol: "slider.horizontal.3")
            } else {
                Image(systemName: "slider.horizontal.3")
                    .font(TypeScale.title3)
                    .foregroundStyle(brand.ink2)
                    .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    .contentShape(Rectangle())
            }
        }
        .buttonStyle(.plain)
        .accessibilityLabel(Text("appearance_language"))
        .accessibilityIdentifier("preferencesMenu")
    }
}

struct AppearanceSettings: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.colorScheme) private var scheme
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.brand) private var brand
    @Binding var appearance: Brightness
    @Binding var palette: String
    @Binding var language: String

    var body: some View {
        NavigationStack {
            Form {
                Section("theme") {
                    if textSize.isAccessibilitySize {
                        modes.pickerStyle(.inline)
                    } else {
                        modes.pickerStyle(.segmented)
                    }
                }
                Section {
                    NavigationLink {
                        languagePicker
                    } label: {
                        LabeledContent("language") { Text(verbatim: languageName(language)) }
                    }
                    .accessibilityIdentifier("settings-language")
                }
                Section("palette") {
                    Picker("palette", selection: $palette) {
                        ForEach(BrandTokens.palettes, id: \.id) { option in
                            let colors = BrandTokens.resolve(palette: option.id, dark: scheme == .dark)
                            HStack(spacing: Measure.medium) {
                                Circle()
                                    .fill(colors.primary)
                                    .frame(width: Measure.iconMedium, height: Measure.iconMedium)
                                    .accessibilityHidden(true)
                                if option.id == "ib-default" {
                                    Text("palette_default")
                                } else {
                                    Text(verbatim: option.name)
                                }
                            }
                            .fixedSize(horizontal: false, vertical: true)
                            .tag(option.id)
                        }
                    }
                    .labelsHidden()
                    .pickerStyle(.inline)
                }
            }
            .font(.body)
            .navigationTitle(Text(verbatim: Locale(identifier: language).catalogValue("appearance")))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) { Button("done") { dismiss() } }
            }
        }
        .tint(brand.primaryInk)
    }

    private var modes: some View {
        Picker("theme", selection: $appearance) {
            ForEach(Brightness.allCases, id: \.self) { choice in
                Text(LocalizedStringKey(choice.rawValue)).tag(choice)
            }
        }
        .labelsHidden()
    }

    private var languagePicker: some View {
        List {
            Picker("language", selection: $language) {
                ForEach(Languages.supported, id: \.self) { code in
                    Text(verbatim: languageName(code)).tag(code)
                }
            }
            .labelsHidden()
            .pickerStyle(.inline)
        }
        .font(.body)
        .navigationTitle(Text(verbatim: Locale(identifier: language).catalogValue("language")))
        .navigationBarTitleDisplayMode(.inline)
    }

    private func languageName(_ code: String) -> String {
        let locale = Locale(identifier: code)
        return locale.localizedString(forLanguageCode: String(code.prefix(2))) ?? code
    }
}
