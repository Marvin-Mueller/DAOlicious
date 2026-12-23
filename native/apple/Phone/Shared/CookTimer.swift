import AlarmKit
import SwiftUI

/// What the alarm carries for drawing it: the app writes it, the widget extension reads it.
@available(iOS 26.1, *)
struct CookTimer: AlarmMetadata {
    /// The step that started the timer, as a path of the app.
    let path: String
    /// The app's accent colour from `tokens.css`, as `#RRGGBB`.
    let tintLight: String
    let tintDark: String

    var link: URL? { AppLink.to(path) }

    func tint(_ scheme: ColorScheme) -> Color { Color(hex: scheme == .dark ? tintDark : tintLight) }
}

extension Color {
    init(hex: String) {
        let value = Int(hex.dropFirst(), radix: 16) ?? 0
        self.init(
            red: Double(value >> 16 & 0xFF) / 255,
            green: Double(value >> 8 & 0xFF) / 255,
            blue: Double(value & 0xFF) / 255)
    }
}
