import Foundation

/// A page of the app, opened from the lock screen or a widget.
enum AppLink {
    /// Same as in the app's `LockScreenTimers.cs`. Reaches only our own app: the system hands the link of an
    /// activity or widget to the app it belongs to, so the scheme is not registered and no other app or page can use it.
    static let scheme = "daolicious"

    static func to(_ path: String) -> URL? { URL(string: "\(scheme)://app\(path)") }
}
