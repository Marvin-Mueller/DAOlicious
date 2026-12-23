#if APP_SCREENS
import SwiftUI
import UIKit

/// Lays the widgets' views over the app for `scripts/app-screens.sh`; called on the main thread.
@_cdecl("dao_widgets_picture")
public func widgetsPicture(json: UnsafePointer<CChar>, day: UnsafePointer<CChar>, tight: Bool) {
    guard let glance = GlanceStore.decode(String(cString: json)) else { fatalError("The widgets' sample is unreadable") }
    let day = String(cString: day)
    MainActor.assumeIsolated {
        let scene = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }.first
        let page = UIHostingController(rootView: WidgetPictures(glance: glance, day: day, tight: tight))
        page.modalPresentationStyle = .fullScreen
        scene?.keyWindow?.rootViewController?.present(page, animated: false)
    }
}

private struct WidgetPictures: View {
    let glance: PhoneGlance
    let day: String
    let tight: Bool

    var body: some View {
        VStack(spacing: 12) {
            if tight {
                // The small and medium size of the smallest iPhone the app runs on.
                HStack(spacing: 12) {
                    card(148, 148) { TodayView(glance: glance, day: day) }
                    card(148, 148) { ShoppingView(glance: glance) }
                }
                card(321, 148) { ShoppingView(glance: glance) }
                HStack(spacing: 12) {
                    card(148, 148) { TodayView(glance: glance, day: day) }
                    card(148, 148) { ShoppingView(glance: glance) }
                }
                .dynamicTypeSize(.accessibility5)
                HStack(spacing: 12) {
                    card(148, 148) { TodayView(glance: glance, day: "9999-12-31") }
                    card(148, 148) { ShoppingView(glance: PhoneGlance(home: nil, words: .own)) }
                }
            } else {
                HStack(spacing: 12) {
                    card(163, 163) { TodayView(glance: glance, day: day) }
                    card(163, 163) { ShoppingView(glance: glance) }
                }
                card(338, 158) { TodayView(glance: glance, day: day) }
                card(338, 354) { ShoppingView(glance: glance) }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color(red: 0.38, green: 0.43, blue: 0.49))
        .ignoresSafeArea()
    }

    /// The system's own margin and corner.
    private func card(_ width: CGFloat, _ height: CGFloat, @ViewBuilder content: () -> some View) -> some View {
        content()
            .padding(16)
            .frame(width: width, height: height)
            .background(Token.paper, in: RoundedRectangle(cornerRadius: 24, style: .continuous))
    }
}
#endif
