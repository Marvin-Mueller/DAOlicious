import SwiftUI
import WatchConnectivity
import WatchKit

/// The connection to the iPhone app: receives what it cooks and sends back what is tapped here.
final class PhoneLink: NSObject, ObservableObject {
    /// A recipe left open on the phone is not being cooked any more after this time.
    private static let shelfLife: TimeInterval = 12 * 3600

    @Published private(set) var state: CookState?
    @Published private(set) var isReachable = false
    /// The step shown here. The watch turns pages by itself, so it also works while the phone is away.
    @Published private(set) var step = 0

    /// The step turned to here that the phone has not answered yet; what it says meanwhile is older.
    private var asked: Int?
    private var ringing: Task<Void, Never>?
    private let session = WCSession.default

    override init() {
        super.init()
        #if DEBUG
        // For pictures: `SIMCTL_CHILD_DAO_SAMPLE=<step> xcrun simctl launch …`
        if let sample = ProcessInfo.processInfo.environment["DAO_SAMPLE"] {
            show(Samples.cooking)
            step = Int(sample) ?? step
            isReachable = true
            return
        }
        #endif
        session.delegate = self
        session.activate()
    }

    #if DEBUG
    init(sample: CookState) {
        super.init()
        show(sample)
        isReachable = true
    }
    #endif

    /// The recipe being cooked, if the phone's last word on it is recent.
    var cooking: CookState.Cooking? {
        guard let state, Date.now.timeIntervalSince1970 - state.at / 1000 < Self.shelfLife,
              let cooking = state.cooking, !cooking.steps.isEmpty else { return nil }
        return cooking
    }

    /// Timers in the order they end; the phone forgets a finished one after an hour, too.
    var timers: [CookTimer] {
        (state?.timers ?? []).filter { $0.endDate > .now.addingTimeInterval(-3600) }.sorted { $0.end < $1.end }
    }

    func turn(to step: Int) {
        guard let cooking, step != self.step else { return }
        self.step = step
        asked = step
        let known = state?.at ?? 0
        send(Command(kind: "step", recipe: cooking.recipe, step: step)) { [weak self] _ in
            guard let self, self.asked == step else { return }
            self.asked = nil
            // The phone may have turned on its own while it was asked; what it said then was not shown.
            if let state = self.state, state.at > known, let shown = state.cooking?.step {
                self.step = shown
            }
        }
    }

    func start(time: Int, ofStep step: Int) {
        tap(Command(kind: "start", recipe: cooking?.recipe, step: step, time: time))
    }

    func addMinute(to timer: CookTimer) {
        tap(Command(kind: "plus", id: timer.id))
    }

    func stop(_ timer: CookTimer) {
        tap(Command(kind: "stop", id: timer.id))
    }

    /// A button's command: the wrist feels whether the phone did it.
    private func tap(_ command: Command) {
        send(command) { done in
            WKInterfaceDevice.current().play(done ? .click : .failure)
        }
    }

    private func send(_ command: Command, then: @escaping (Bool) -> Void) {
        guard session.activationState == .activated, session.isReachable,
              let data = try? JSONEncoder().encode(command) else {
            then(false)
            return
        }
        session.sendMessage(["command": String(decoding: data, as: UTF8.self)]) { reply in
            DispatchQueue.main.async { then(reply["done"] as? Bool ?? false) }
        } errorHandler: { _ in
            DispatchQueue.main.async { then(false) }
        }
    }

    private func receive(_ message: [String: Any]) {
        guard let json = message["state"] as? String,
              let new = try? JSONDecoder().decode(CookState.self, from: Data(json.utf8)) else { return }
        DispatchQueue.main.async { self.show(new) }
    }

    /// The same state can arrive twice, and a slow one after a newer one.
    private func show(_ new: CookState) {
        guard new.at > state?.at ?? 0 else { return }
        let old = state?.cooking
        state = new
        ringAtTheEnd()
        if old?.recipe != new.cooking?.recipe || old?.steps.count != new.cooking?.steps.count {
            asked = nil
            step = new.cooking?.step ?? 0
        } else if asked == nil, let next = new.cooking?.step, next != old?.step {
            step = next
        }
    }

    /// Taps the wrist when a timer ends while the app is open, and lets the views show it. With the
    /// app closed, the phone's own notification comes to the watch, as from every app.
    private func ringAtTheEnd() {
        ringing?.cancel()
        let running = timers.filter { !$0.isOver }
        ringing = Task { @MainActor [weak self] in
            for timer in running {
                try? await Task.sleep(for: .seconds(max(0, timer.endDate.timeIntervalSinceNow)))
                if Task.isCancelled { return }
                self?.objectWillChange.send()
                // Not hours later, when the app comes back on screen.
                if timer.endDate.timeIntervalSinceNow > -5 {
                    WKInterfaceDevice.current().play(.notification)
                }
            }
        }
    }
}

extension PhoneLink: WCSessionDelegate {
    func session(_ session: WCSession, activationDidCompleteWith state: WCSessionActivationState, error: Error?) {
        receive(session.receivedApplicationContext)
        sessionReachabilityDidChange(session)
    }

    func session(_ session: WCSession, didReceiveApplicationContext context: [String: Any]) {
        receive(context)
    }

    func session(_ session: WCSession, didReceiveMessage message: [String: Any]) {
        receive(message)
    }

    func sessionReachabilityDidChange(_ session: WCSession) {
        let reachable = session.isReachable
        DispatchQueue.main.async { self.isReachable = reachable }
    }
}
