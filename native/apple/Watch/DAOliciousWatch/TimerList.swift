import SwiftUI

/// All timers with one more minute and an end, like the phone's large timer.
struct TimerList: View {
    @EnvironmentObject private var phone: PhoneLink

    var body: some View {
        if let words = phone.state?.words {
            List {
                if !phone.isReachable {
                    Text(words.noPhone)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
                ForEach(phone.timers) { timer in
                    VStack(alignment: .leading, spacing: 6) {
                        Text(timer.label).font(.footnote)
                        Countdown(timer: timer).font(.title3)
                        HStack {
                            Button(words.plus) { phone.addMinute(to: timer) }
                            Button(role: timer.isOver ? nil : .destructive) { phone.stop(timer) } label: {
                                if timer.isOver {
                                    Text(words.dismiss)
                                } else {
                                    Image(systemName: "xmark").accessibilityLabel(words.cancel)
                                }
                            }
                        }
                        .buttonStyle(.bordered)
                        .disabled(!phone.isReachable)
                    }
                    .padding(.vertical, 4)
                }
            }
            .navigationTitle(words.timers)
        }
    }
}

/// The next timer in one line, and how many more there are.
struct TimerRow: View {
    let timer: CookTimer
    let more: Int

    var body: some View {
        HStack {
            Image(systemName: "timer").accessibilityHidden(true)
            Countdown(timer: timer)
            if more > 0 {
                Text(verbatim: "+\(more)").foregroundStyle(.secondary)
            }
        }
    }
}

/// The time left, counted down by the system; then the word for a finished timer.
struct Countdown: View {
    @EnvironmentObject private var phone: PhoneLink
    let timer: CookTimer

    var body: some View {
        if timer.isOver {
            Text(phone.state?.words.done ?? "")
        } else {
            Text(timerInterval: min(.now, timer.endDate)...timer.endDate, countsDown: true)
                .monospacedDigit()
        }
    }
}
