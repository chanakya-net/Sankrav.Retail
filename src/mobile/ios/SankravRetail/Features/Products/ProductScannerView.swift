import AVFoundation
import SwiftUI
import Vision
import VisionKit

struct ProductScanButton: View {
    @Environment(\.openURL) private var openURL
    let manual: () -> Void
    let accept: (String) -> Void
    @State private var scanning = false
    @State private var result: BarcodeResult?
    @State private var failed = false

    var body: some View {
        Button(action: scan) {
            Label("product_scan_short", systemImage: "barcode.viewfinder")
                .accessibilityLabel(Text("scan_product"))
        }
        .fullScreenCover(isPresented: $scanning, onDismiss: finish) {
            ScannerSheet { outcome in
                guard scanning else { return }
                result = outcome
                scanning = false
            }
        }
        .alert(Text(result == .denied ? "camera_denied" : "scanner_title"), isPresented: $failed) {
            if result == .denied, let settings = URL(string: UIApplication.openSettingsURLString) {
                Button("camera_settings") { openURL(settings) }
            } else if result == .invalid {
                Button("retry", action: scan)
            }
            Button("manual_barcode", action: manual)
            Button("cancel", role: .cancel) {}
        } message: {
            Text(LocalizedStringKey(failureMessage))
        }
    }

    private var failureMessage: String {
        switch result {
        case .denied: "camera_unavailable"
        case .invalid: "scan_invalid"
        default: "scanner_unavailable"
        }
    }

    private func scan() {
        result = nil
        scanning = true
    }

    private func finish() {
        guard let result else { return }
        switch result {
        case .code(let value): accept(value)
        case .denied, .unavailable, .invalid: failed = true
        }
    }
}

enum BarcodeResult: Equatable {
    case denied, unavailable, invalid
    case code(String)

    init(payload: String?, symbology: VNBarcodeSymbology? = nil) {
        guard let payload, payload.utf16.count <= 128, payload.nonempty != nil,
            payload.rangeOfCharacter(from: .controlCharacters) == nil
        else {
            self = .invalid
            return
        }
        // Vision reports UPC-A as zero-prefixed EAN-13. Match the 12 digits returned by ZXing.
        let value = payload.trimmed
        if symbology == .ean13, value.wholeMatch(of: /0[0-9]{12}/) != nil {
            self = .code(String(value.dropFirst()))
        } else {
            self = .code(value)
        }
    }
}

private struct ScannerSheet: View {
    let finish: (BarcodeResult?) -> Void
    @State private var ready = false

    var body: some View {
        NavigationStack {
            Group {
                if ready {
                    CameraScanner(finish: finish)
                } else {
                    ProgressView("scanner_starting")
                }
            }
            .navigationTitle(Text("scanner_title"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("cancel") { finish(nil) } }
            }
        }
        .task {
            guard DataScannerViewController.isSupported else {
                finish(.unavailable)
                return
            }
            let authorized = await AVCaptureDevice.requestAccess(for: .video)
            guard !Task.isCancelled else { return }
            guard authorized, DataScannerViewController.isAvailable else {
                finish(AVCaptureDevice.authorizationStatus(for: .video) == .denied ? .denied : .unavailable)
                return
            }
            if !Task.isCancelled { ready = true }
        }
    }
}

private struct CameraScanner: UIViewControllerRepresentable {
    let finish: (BarcodeResult?) -> Void

    func makeCoordinator() -> Coordinator { Coordinator(finish) }

    func makeUIViewController(context: Context) -> DataScannerViewController {
        let scanner = DataScannerViewController(
            recognizedDataTypes: [.barcode(symbologies: [.ean8, .ean13, .upce, .code39, .code128, .qr])],
            recognizesMultipleItems: false,
            isHighlightingEnabled: true
        )
        scanner.delegate = context.coordinator
        do {
            try scanner.startScanning()
        } catch {
            Task { @MainActor in finish(.unavailable) }
        }
        return scanner
    }

    func updateUIViewController(_ scanner: DataScannerViewController, context: Context) {}

    static func dismantleUIViewController(_ scanner: DataScannerViewController, coordinator: Coordinator) {
        scanner.delegate = nil
        scanner.stopScanning()
    }

    @MainActor final class Coordinator: NSObject, DataScannerViewControllerDelegate {
        private let finish: (BarcodeResult?) -> Void

        init(_ finish: @escaping (BarcodeResult?) -> Void) { self.finish = finish }

        func dataScanner(
            _ scanner: DataScannerViewController,
            didAdd items: [RecognizedItem],
            allItems: [RecognizedItem]
        ) {
            guard case .barcode(let barcode) = items.first else { return }
            scanner.delegate = nil
            scanner.stopScanning()
            finish(BarcodeResult(payload: barcode.payloadStringValue, symbology: barcode.observation.symbology))
        }

        func dataScanner(
            _ scanner: DataScannerViewController,
            becameUnavailableWithError error: DataScannerViewController.ScanningUnavailable
        ) {
            finish(.unavailable)
        }
    }
}
