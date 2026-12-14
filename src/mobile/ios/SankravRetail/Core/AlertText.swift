import Foundation

extension DashboardAlertDTO {
    // Only known presentation templates are localized. Keep unrecognized text intact.
    func displayMessage(locale: Locale) -> String {
        let label = locale.catalogValue
        switch alertType {
        case "LowStock":
            guard let values = match(#"(.+) is running low \(([-\d.,]+) remaining, reorder at ([-\d.,]+)\)\."#) else {
                return message
            }
            return "\(values[0]) · \(label("alert_stock")) \(values[1]) · \(label("alert_reorder")) \(values[2])"
        case "ExpiringBatch":
            guard let values = match(#"(.+) batch (.+) expires (today|on (.+))\."#) else { return message }
            let prefix = "\(values[0]) · \(label("alert_batch")) \(values[1])"
            if values[2] == "today" { return "\(prefix) · \(label("alert_expires_today"))" }
            let formatter = DateFormatter()
            formatter.locale = Locale(identifier: "en_US_POSIX")
            formatter.dateFormat = "d MMM yyyy"
            guard let date = formatter.date(from: values[3]) else { return message }
            formatter.locale = locale
            formatter.setLocalizedDateFormatFromTemplate("d MMM yyyy")
            return "\(prefix) · \(label("alert_expiry")) \(formatter.string(from: date))"
        case "PendingPurchaseOrder":
            guard
                let values = match(
                    #"(.+?)(?: from (.+))? (has been partially received|is waiting for goods receipt)\."#
                )
            else {
                return message
            }
            let supplier = values[1].isEmpty ? "" : " · \(label("alert_supplier")) \(values[1])"
            let status = values[2].hasPrefix("has") ? "alert_part_received" : "alert_pending_order"
            return "\(values[0])\(supplier) · \(label(status))"
        default: return message
        }
    }

    private func match(_ pattern: String) -> [String]? {
        let full = NSRange(message.startIndex..., in: message)
        guard let regex = try? NSRegularExpression(pattern: pattern),
            let match = regex.firstMatch(in: message, options: [.anchored], range: full), match.range == full
        else { return nil }
        return (1..<match.numberOfRanges)
            .map { index in
                guard let range = Range(match.range(at: index), in: message) else { return "" }
                return String(message[range])
            }
    }
}
