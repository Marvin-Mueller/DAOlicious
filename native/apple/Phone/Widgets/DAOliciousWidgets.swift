import SwiftUI
import WidgetKit

@main
struct DAOliciousWidgets: WidgetBundle {
    var body: some Widget {
        TodayWidget()
        ShoppingWidget()
        if #available(iOS 26.1, *) {
            CookTimerActivity()
        }
    }
}
