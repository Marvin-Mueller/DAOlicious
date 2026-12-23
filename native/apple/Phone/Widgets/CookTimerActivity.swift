import AlarmKit
import SwiftUI
import WidgetKit

/// A running cooking timer on the lock screen, in StandBy and in the Dynamic Island. The ring itself is
/// the system's own alarm screen.
@available(iOS 26.1, *)
struct CookTimerActivity: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: AlarmAttributes<CookTimer>.self) { context in
            TimerCard(timer: Running(context.attributes, context.state))
                .padding()
                .widgetURL(context.attributes.metadata?.link)
        } dynamicIsland: { context in
            let timer = Running(context.attributes, context.state)
            let tint = timer.tint(.dark) // the island is always black
            return DynamicIsland {
                DynamicIslandExpandedRegion(.bottom) {
                    TimerCard(timer: timer)
                }
            } compactLeading: {
                TimerIcon().foregroundStyle(tint)
            } compactTrailing: {
                TimeLeft(timer: timer)
                    .foregroundStyle(tint)
                    .frame(maxWidth: 56)
            } minimal: {
                TimerRing(timer: timer).tint(tint)
            }
            .keylineTint(tint)
            .widgetURL(context.attributes.metadata?.link)
        }
    }
}

/// The parts of the alarm that are drawn.
@available(iOS 26.1, *)
struct Running {
    let label: LocalizedStringResource
    /// Nil once the timer rings.
    let span: ClosedRange<Date>?
    private let look: CookTimer?

    init(_ attributes: AlarmAttributes<CookTimer>, _ state: AlarmPresentationState) {
        label = attributes.presentation.alert.title
        look = attributes.metadata
        span = if case .countdown(let countdown) = state.mode {
            min(countdown.startDate, countdown.fireDate)...countdown.fireDate
        } else {
            nil
        }
    }

    func tint(_ scheme: ColorScheme) -> Color { look?.tint(scheme) ?? .accentColor }
}

/// Label, time left and a bar that empties.
@available(iOS 26.1, *)
struct TimerCard: View {
    @Environment(\.colorScheme) private var scheme
    let timer: Running

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                TimerIcon().foregroundStyle(timer.tint(scheme))
                Text(timer.label)
                    .font(.headline)
                    .lineLimit(2)
                Spacer(minLength: 8)
                TimeLeft(timer: timer)
                    .font(.largeTitle.weight(.semibold))
                    .frame(maxWidth: 150, alignment: .trailing)
            }
            if let span = timer.span {
                ProgressView(timerInterval: span, countsDown: true, label: { EmptyView() }, currentValueLabel: { EmptyView() })
                    .tint(timer.tint(scheme))
                    .accessibilityHidden(true)
            }
        }
        .accessibilityElement(children: .combine)
    }
}

@available(iOS 26.1, *)
struct TimeLeft: View {
    let timer: Running

    var body: some View {
        if let span = timer.span {
            Text(timerInterval: span, countsDown: true)
                .monospacedDigit()
                .multilineTextAlignment(.trailing)
                .lineLimit(1)
                .minimumScaleFactor(0.6)
        }
    }
}

@available(iOS 26.1, *)
struct TimerRing: View {
    let timer: Running

    var body: some View {
        if let span = timer.span {
            ProgressView(timerInterval: span, countsDown: true, label: { EmptyView() }, currentValueLabel: { EmptyView() })
                .progressViewStyle(.circular)
        } else {
            TimerIcon()
        }
    }
}

struct TimerIcon: View {
    var body: some View {
        Image(systemName: "timer").accessibilityHidden(true)
    }
}
