import SwiftUI
import WidgetKit

/// "Today" on the home screen.
struct TodayWidget: Widget {
    var body: some WidgetConfiguration {
        // The glance covers a week, so that a new day needs no app.
        StaticConfiguration(kind: "today", provider: GlanceTimeline(daysAhead: 7)) { entry in
            TodayView(glance: entry.glance, day: entry.day)
                .containerBackground(Token.paper, for: .widget)
        }
        .configurationDisplayName(PhoneGlance.Words.own.today)
        .supportedFamilies([.systemSmall, .systemMedium, .systemLarge])
    }
}

/// "Shopping" on the home screen.
struct ShoppingWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "shopping", provider: GlanceTimeline(daysAhead: 0)) { entry in
            ShoppingView(glance: entry.glance)
                .containerBackground(Token.paper, for: .widget)
        }
        .configurationDisplayName(PhoneGlance.Words.own.shopping)
        .supportedFamilies([.systemSmall, .systemMedium, .systemLarge])
    }
}

struct GlanceEntry: TimelineEntry {
    let date: Date
    let glance: PhoneGlance

    /// The day on this phone, written like the app's.
    var day: String { date.formatted(Date.ISO8601FormatStyle(timeZone: .current).year().month().day()) }
}

/// Reads what the app wrote and never asks the server: a request per phone and hour would keep waking a machine
/// that sleeps to save cost. The app has the widgets drawn again when something changed.
struct GlanceTimeline: TimelineProvider {
    let daysAhead: Int

    func placeholder(in context: Context) -> GlanceEntry { GlanceEntry(date: .now, glance: GlanceStore.read()) }

    func getSnapshot(in context: Context, completion: @escaping (GlanceEntry) -> Void) {
        completion(placeholder(in: context))
    }

    func getTimeline(in context: Context, completion: @escaping (Timeline<GlanceEntry>) -> Void) {
        let glance = GlanceStore.read()
        let calendar = Calendar.current
        let today = calendar.startOfDay(for: .now)
        let midnights = (0..<daysAhead).compactMap { calendar.date(byAdding: .day, value: $0 + 1, to: today) }
        completion(Timeline(
            entries: ([Date.now] + midnights).map { GlanceEntry(date: $0, glance: glance) },
            policy: midnights.isEmpty ? .never : .atEnd))
    }
}
