import SwiftUI

// The active form never moves between two View branches. Only these frames change.
struct AdaptiveRegions: Equatable {
    let form: CGRect
    let aside: CGRect?

    init(
        size: CGSize,
        reserved: [CGRect],
        largeText: Bool,
        dashboard: Bool = false,
        slimRail: Bool = false,
        wideRail: Bool = false
    ) {
        let window = CGRect(origin: .zero, size: size)
        let divisions = reserved.filter { $0.intersects(window) }
        if !divisions.isEmpty {
            var panels: [CGRect] = [window]
            for obstacle in divisions {
                panels = panels.flatMap { Self.partition($0, around: obstacle) }
            }
            panels.removeAll { $0.width <= 0 || $0.height <= 0 }
            panels.sort { $0.area > $1.area }
            form = panels.first ?? window
            aside = panels.dropFirst().first { $0.width >= Measure.paneMinimum && $0.height >= Measure.expandedHeight }
        } else if size.width >= (dashboard ? Measure.navigationWidth + Measure.paneMinimum : Measure.expandedWidth),
            size.height >= Measure.expandedHeight, !largeText
        {
            let slimWidth = wideRail ? Measure.railSlimWide : Measure.railSlim
            let split: CGFloat =
                if dashboard {
                    slimRail ? slimWidth : Measure.navigationWidth
                } else {
                    min(size.width * Measure.sidebarRatio, Measure.sidebarWidth)
                }
            aside = CGRect(x: 0, y: 0, width: split, height: size.height)
            form = CGRect(x: split, y: 0, width: size.width - split, height: size.height)
        } else {
            form = window
            aside = nil
        }
    }

    init(_ proxy: GeometryProxy, text: DynamicTypeSize, dashboard: Bool = false, slimRail: Bool = false) {
        #if compiler(>=6.4)
            var obstacles: [CGRect] = []
            if #available(iOS 27.1, *) {
                let regions = proxy.reservedRegions(kind: .division) + proxy.reservedRegions(kind: .occlusion)
                obstacles = regions.map { region in
                    let margins = region.margins
                    return CGRect(
                        x: region.frame.minX - margins.leading,
                        y: region.frame.minY - margins.top,
                        width: region.frame.width + margins.leading + margins.trailing,
                        height: region.frame.height + margins.top + margins.bottom
                    )
                }
            }
        #else
            let obstacles: [CGRect] = []
        #endif
        self.init(
            size: proxy.size,
            reserved: obstacles,
            largeText: text.isAccessibilitySize,
            dashboard: dashboard,
            slimRail: slimRail,
            wideRail: text.prefersWideRail
        )
    }

    private static func partition(_ panel: CGRect, around obstacle: CGRect) -> [CGRect] {
        let excluded = panel.intersection(obstacle)
        guard !excluded.isNull else { return [panel] }
        if excluded.height >= excluded.width {
            let before = panel.divided(atDistance: excluded.minX - panel.minX, from: .minXEdge).slice
            let after = panel.divided(atDistance: panel.maxX - excluded.maxX, from: .maxXEdge).slice
            return [before, after]
        }
        let above = panel.divided(atDistance: excluded.minY - panel.minY, from: .minYEdge).slice
        let below = panel.divided(atDistance: panel.maxY - excluded.maxY, from: .maxYEdge).slice
        return [above, below]
    }
}

extension View {
    func placed(in region: CGRect) -> some View {
        frame(width: region.width, height: region.height)
            .clipped()
            .position(x: region.midX, y: region.midY)
    }
}

extension CGRect {
    fileprivate var area: CGFloat { width * height }
}
