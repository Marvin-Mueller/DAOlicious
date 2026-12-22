import SwiftUI

/// Cooking mode on the Apple Watch: steps and timers of the recipe the iPhone app is cooking.
@main
struct DAOliciousWatchApp: App {
    @StateObject private var phone = PhoneLink()

    var body: some Scene {
        WindowGroup {
            CookView()
                .environmentObject(phone)
                .tint(phone.state.map { Color(hex: $0.accent) })
        }
    }
}

extension Color {
    /// A colour as the design tokens write it, "#RRGGBB".
    init(hex: String) {
        let value = Int(hex.dropFirst(), radix: 16) ?? 0xFFFFFF
        self.init(
            red: Double((value >> 16) & 0xFF) / 255,
            green: Double((value >> 8) & 0xFF) / 255,
            blue: Double(value & 0xFF) / 255)
    }
}
