import Foundation

/// Everything the watch shows, sent by the phone as a whole. The other side is
/// `src/DAOlicious.UI/Recipes/WatchState.cs`; both read `Preview Content/cooking.json`.
struct CookState: Decodable, Equatable {
    /// Milliseconds since 1970, like every time in here.
    let at: Double
    let cooking: Cooking?
    var timers: [CookTimer]
    let words: Words
    let accent: String

    struct Cooking: Decodable, Equatable {
        let recipe: String
        let title: String
        let step: Int
        let steps: [Step]
    }

    struct Step: Decodable, Equatable {
        let label: String
        let text: String
        let note: String?
        let times: [StepTime]
        let lines: [Line]
    }

    struct StepTime: Decodable, Equatable {
        let text: String
        let label: String
        let spoken: String
    }

    struct Line: Decodable, Equatable {
        let text: String
        let note: String?
        let warn: Bool
    }

    struct Words: Decodable, Equatable {
        let timers: String
        let done: String
        let plus: String
        let cancel: String
        let dismiss: String
        let noPhone: String
        let empty: String
    }
}

struct CookTimer: Decodable, Equatable, Identifiable {
    let id: String
    let label: String
    let end: Double
    /// The page that started it.
    let url: String

    var endDate: Date { Date(timeIntervalSince1970: end / 1000) }
    var isOver: Bool { endDate <= .now }

    /// Timers are shared by all recipes, and "Step 2: 10 minutes" is in more than one.
    func isOf(recipe: String) -> Bool {
        let path = URLComponents(string: url)?.path.split(separator: "/") ?? []
        return path.count > 1 && path[0] == "recipe" && path[1] == recipe
    }
}

/// Something tapped on the watch; `src/DAOlicious.App/wwwroot/watch-link.js` does it on the phone.
struct Command: Encodable {
    let kind: String
    var recipe: String?
    var step: Int?
    /// Position of the time in its step.
    var time: Int?
    /// The timer it is about.
    var id: String?
}
