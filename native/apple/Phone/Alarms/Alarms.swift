import AlarmKit
import SwiftUI

// AlarmKit has no Objective-C side, so C# cannot call it. These C functions are the whole bridge;
// `Timers/LockScreenTimers.cs` in the app is the other end.

/// Temporary.
func probe(_ line: String) {
    let file = NSHomeDirectory() + "/Library/probe-swift.txt"
    if !FileManager.default.fileExists(atPath: file) { FileManager.default.createFile(atPath: file, contents: nil) }
    guard let handle = FileHandle(forWritingAtPath: file) else { return }
    handle.seekToEndOfFile()
    handle.write(Data("\(Date()) \(line)\n".utf8))
    handle.closeFile()
}

public typealias Answer = @convention(c) (UnsafeMutableRawPointer?, Bool) -> Void

/// The caller's own pointer goes back to it untouched, so it may cross threads.
private struct Caller: @unchecked Sendable {
    let context: UnsafeMutableRawPointer?
    let answer: Answer

    func hears(_ result: Bool) { answer(context, result) }
}

@_cdecl("dao_timers_allowed")
public func timersAllowed() -> Bool {
    guard #available(iOS 26.1, *) else { return false }
    return AlarmManager.shared.authorizationState == .authorized
}

/// Asks once; afterwards the system answers with what the person chose.
@_cdecl("dao_timers_ask")
public func timersAsk(context: UnsafeMutableRawPointer?, answer: @escaping Answer) {
    let caller = Caller(context: context, answer: answer)
    guard #available(iOS 26.1, *) else { return caller.hears(false) }
    Task {
        do {
            probe("ask, now \(AlarmManager.shared.authorizationState)")
            let state = try await AlarmManager.shared.requestAuthorization()
            probe("answer \(state)")
            caller.hears(state == .authorized)
            probe("answer handed over")
        } catch {
            probe("threw \(error)")
            NSLog("No answer whether cooking timers may ring as alarms: \(error)")
            caller.hears(false)
        }
    }
}

/// Starts a countdown that the system shows and rings for, also when the app is gone.
@_cdecl("dao_timers_start")
public func timersStart(
    id: UnsafePointer<CChar>,
    label: UnsafePointer<CChar>,
    path: UnsafePointer<CChar>,
    tintLight: UnsafePointer<CChar>,
    tintDark: UnsafePointer<CChar>,
    seconds: Double,
    context: UnsafeMutableRawPointer?,
    answer: @escaping Answer
) {
    let caller = Caller(context: context, answer: answer)
    guard #available(iOS 26.1, *), let id = UUID(uuidString: String(cString: id)) else { return caller.hears(false) }
    let title = LocalizedStringResource(stringLiteral: String(cString: label))
    let timer = CookTimer(
        path: String(cString: path), tintLight: String(cString: tintLight), tintDark: String(cString: tintDark))
    // No pause button: the app's page keeps the timers and would not hear of it.
    let attributes = AlarmAttributes(
        presentation: AlarmPresentation(
            alert: AlarmPresentation.Alert(title: title),
            countdown: AlarmPresentation.Countdown(title: title)),
        metadata: timer,
        tintColor: timer.tint(.light))
    Task {
        do {
            _ = try await AlarmManager.shared.schedule(
                id: id,
                configuration: .timer(duration: seconds, attributes: attributes, sound: .named("timer.wav")))
            probe("alarm set")
            caller.hears(true)
        } catch {
            probe("no alarm: \(error)")
            NSLog("No alarm for a cooking timer: \(error)")
            caller.hears(false)
        }
    }
}

/// Takes the countdown away, or ends the ring.
@_cdecl("dao_timers_cancel")
public func timersCancel(id: UnsafePointer<CChar>) {
    guard #available(iOS 26.1, *), let id = UUID(uuidString: String(cString: id)) else { return }
    // Fails for an alarm the person has already stopped.
    try? AlarmManager.shared.cancel(id: id)
}
