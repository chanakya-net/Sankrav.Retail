import AVFoundation
import SwiftUI
import Vision
import VisionKit

struct ProductScanButton: View {
    let accept: (String) -> Void
    @State private var scanning = false
    @State private var result: BarcodeResult?
    @State private var failed = false

    var body: some View {
        Button {
            result = nil
            scanning = true
        } label: {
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
        .alert("scanner_title", isPresented: $failed) {
            Button("close", role: .cancel) {}
        } message: {
            Text(LocalizedStringKey(result == .invalid ? "scan_invalid" : "camera_unavailable"))
        }
    }

    private func finish() {
        guard let result else { return }
        switch result {
        case .code(let value): accept(value)
        case .unavailable, .invalid: failed = true
        }
    }
}

enum BarcodeResult: Equatable {
    case unavailable, invalid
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
                    ProgressView()
                }
            }
            .navigationTitle(Text("scanner_title"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("cancel") { finish(nil) } }
            }
        }
        .task {
            guard DataScannerViewController.isSupported, await AVCaptureDevice.requestAccess(for: .video),
                DataScannerViewController.isAvailable
            else {
                if !Task.isCancelled { finish(.unavailable) }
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
