import SwiftUI

/// One screen of the cooking mode: the step, its times as buttons, and the ingredients it needs
/// with what to use instead.
struct StepView: View {
    @EnvironmentObject private var phone: PhoneLink
    let index: Int
    let step: CookState.Step

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 8) {
                Text(step.label)
                    .font(.caption)
                    .foregroundStyle(.tint)
                if !step.text.isEmpty {
                    Text(step.text)
                }
                if let note = step.note {
                    Label(note, systemImage: "info.circle")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
                ForEach(Array(step.times.enumerated()), id: \.offset) { position, time in
                    if let timer = running(time) {
                        Label { Countdown(timer: timer) } icon: { Image(systemName: "timer") }
                            .foregroundStyle(.tint)
                    } else {
                        Button { phone.start(time: position, ofStep: index) } label: {
                            Label(time.text, systemImage: "timer")
                        }
                        .accessibilityLabel(time.spoken)
                        .disabled(!phone.isReachable)
                    }
                }
                if !step.times.isEmpty, !phone.isReachable, let words = phone.state?.words {
                    Text(words.noPhone)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
                ForEach(Array(step.lines.enumerated()), id: \.offset) { _, line in
                    LineView(line: line)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 4)
        }
    }

    /// The timer started from this time, in this recipe.
    private func running(_ time: CookState.StepTime) -> CookTimer? {
        guard let recipe = phone.cooking?.recipe else { return nil }
        return phone.timers.first { $0.label == time.label && $0.isOf(recipe: recipe) && !$0.isOver }
    }
}

/// An ingredient; a tricky one says what to use instead, never by colour alone.
private struct LineView: View {
    let line: CookState.Line

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(line.text)
            if let note = line.note {
                Label(note, systemImage: line.warn ? "exclamationmark.triangle" : "arrow.left.arrow.right")
                    .foregroundStyle(line.warn ? AnyShapeStyle(.orange) : AnyShapeStyle(.tint))
            }
        }
        .font(.footnote)
        .accessibilityElement(children: .combine)
    }
}
