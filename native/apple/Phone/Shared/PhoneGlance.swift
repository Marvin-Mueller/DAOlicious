import Foundation

/// What the home screen widgets show, as the app's `PhoneGlance.cs` writes it: finished words, nothing left to
/// rate. `HomeGlanceTests` pins the names.
struct PhoneGlance: Decodable {
    struct Home: Decodable {
        let dishes: [Dish]
        let lines: [Line]
        /// The last day the dishes cover.
        let until: String
        let signedOut: Bool
    }

    struct Dish: Decodable {
        let day: String
        let meal: String
        let title: String
        let tone: String?
        let verdict: String?
        let party: String?
        let path: String
    }

    struct Line: Decodable {
        let name: String
        let quantity: String
        let warning: String?
    }

    struct Words: Decodable {
        let today: String
        let shopping: String
        let nothing: String
        let noLines: String
        let open: String
        let openApp: String
        let signIn: String
    }

    /// Said instead of rows, and where a tap leads.
    struct Note {
        let text: String
        let path: String
    }

    /// Nil when nothing is known.
    let home: Home?
    let words: Words

    func dishes(on day: String) -> [Dish] { home?.dishes.filter { $0.day == day } ?? [] }

    /// Why there is no dish to show; nil when there is one. After a week without the app the plan is unknown,
    /// which is not the same as empty.
    func note(on day: String) -> Note? {
        if let note = unknown { return note }
        // ISO days sort like dates.
        if let home, home.until < day { return Note(text: words.openApp, path: "/recipes") }
        return dishes(on: day).isEmpty ? Note(text: words.nothing, path: "/week") : nil
    }

    /// Why there is no line to show; nil when there is one.
    var noteOnLines: Note? {
        unknown ?? (home?.lines.isEmpty == false ? nil : Note(text: words.noLines, path: "/shopping"))
    }

    private var unknown: Note? {
        guard let home else { return Note(text: words.openApp, path: "/recipes") }
        return home.signedOut ? Note(text: words.signIn, path: "/sign-in") : nil
    }
}

extension PhoneGlance.Words {
    /// The few words needed before the app has written any, and for the system's list of widgets.
    static var own: Self {
        func own(_ key: String) -> String { Bundle(for: GlanceStore.self).localizedString(forKey: key, value: nil, table: nil) }
        return Self(
            today: own("Today.Title"), shopping: own("Nav.Shopping"), nothing: "", noLines: "", open: "",
            openApp: own("Widget.OpenApp"), signIn: "")
    }
}

/// The one place both the app and its widget extension can reach.
final class GlanceStore {
    /// Same as in both entitlements files.
    private static let group = "group.dev.daolicious.app"
    private static let key = "glance"

    private static var shared: UserDefaults? { UserDefaults(suiteName: group) }

    static func read() -> PhoneGlance {
        let written = shared?.string(forKey: key).flatMap { decode($0) }
        return written ?? PhoneGlance(home: nil, words: .own)
    }

    static func decode(_ json: String) -> PhoneGlance? {
        do {
            return try JSONDecoder().decode(PhoneGlance.self, from: Data(json.utf8))
        } catch {
            NSLog("The home screen widgets cannot read what the app wrote: \(error)")
            return nil
        }
    }

    /// Answers whether it is new.
    static func keep(_ json: String) -> Bool {
        guard let shared, shared.string(forKey: key) != json else { return false }
        shared.set(json, forKey: key)
        return true
    }
}
