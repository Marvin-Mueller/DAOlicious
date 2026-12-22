import SwiftUI

/// The recipe's steps, one per page like on the phone, with the running timers below.
struct CookView: View {
    @EnvironmentObject private var phone: PhoneLink
    @Environment(\.scenePhase) private var scenePhase
    @State private var showsTimers = false

    var body: some View {
        NavigationStack {
            if let cooking = phone.cooking {
                steps(of: cooking)
            } else if !phone.timers.isEmpty {
                TimerList()
            } else {
                empty
            }
        }
        // Raising the wrist hours later must not show yesterday's recipe.
        .onChange(of: scenePhase) { phone.objectWillChange.send() }
    }

    private func steps(of cooking: CookState.Cooking) -> some View {
        // Below the step, not over it: a page does not make room for an inset around it.
        VStack(spacing: 4) {
            TabView(selection: Binding(get: { phone.step }, set: { phone.turn(to: $0) })) {
                ForEach(Array(cooking.steps.enumerated()), id: \.offset) { index, step in
                    StepView(index: index, step: step).tag(index)
                }
            }
            .tabViewStyle(.page(indexDisplayMode: .never))
            .clipped()
            if let next = phone.timers.first {
                Button { showsTimers = true } label: {
                    TimerRow(timer: next, more: phone.timers.count - 1)
                }
                .buttonStyle(.bordered)
                .buttonBorderShape(.capsule)
                .controlSize(.small)
            }
        }
        .navigationTitle(cooking.title)
        .sheet(isPresented: $showsTimers) {
            NavigationStack { TimerList() }
        }
        .onChange(of: phone.timers.isEmpty) { _, none in
            if none { showsTimers = false }
        }
    }

    private var empty: some View {
        VStack(spacing: 8) {
            Image(systemName: "iphone")
                .font(.title2)
                .foregroundStyle(.tint)
                .accessibilityHidden(true)
            // Its own text only until the phone has been heard once.
            (phone.state.map { Text($0.words.empty) } ?? Text("Watch.Empty"))
                .multilineTextAlignment(.center)
        }
        .padding()
    }
}

#if DEBUG
enum Samples {
    /// The sample both sides read, as if the phone had just sent it.
    static var cooking: CookState {
        let url = Bundle.main.url(forResource: "cooking", withExtension: "json")!
        // swiftlint:disable:next force_try
        let sample = try! JSONDecoder().decode(CookState.self, from: Data(contentsOf: url))
        let now = Date.now.timeIntervalSince1970 * 1000
        let timers = sample.timers.map { CookTimer(id: $0.id, label: $0.label, end: $0.end - sample.at + now, url: $0.url) }
        return CookState(at: now, cooking: sample.cooking, timers: timers, words: sample.words, accent: sample.accent)
    }
}

#Preview {
    CookView().environmentObject(PhoneLink(sample: Samples.cooking))
}
#endif
