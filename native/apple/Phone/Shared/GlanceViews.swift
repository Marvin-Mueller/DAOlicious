import SwiftUI
import WidgetKit

/// Today's dishes, each with its verdict and whom that is for.
struct TodayView: View {
    let glance: PhoneGlance
    let day: String

    var body: some View {
        if let note = glance.note(on: day) {
            NoteView(title: glance.words.today, note: note)
        } else {
            let dishes = glance.dishes(on: day)
            WholeRows(title: glance.words.today, items: dishes) { shown in
                shown < dishes.count ? "+\(dishes.count - shown)" : ""
            } row: { dish in
                DishRow(dish: dish)
            }
            // The small widget is one single target: the dish when there is only one.
            .widgetURL(AppLink.to(dishes.count == 1 ? dishes[0].path : "/week"))
        }
    }
}

/// The open shopping lines.
struct ShoppingView: View {
    let glance: PhoneGlance

    var body: some View {
        if let note = glance.noteOnLines {
            NoteView(title: glance.words.shopping, note: note)
        } else {
            WholeRows(title: glance.words.shopping, items: glance.home?.lines ?? []) { _ in
                glance.words.open
            } row: { line in
                LineRow(line: line)
            }
            .widgetURL(AppLink.to("/shopping"))
        }
    }
}

/// As many rows as fit in full, because a widget does not scroll and a verdict cut in half misleads. With large
/// text the title makes room for the first row.
private struct WholeRows<Item, Row: View>: View {
    let title: String
    let items: [Item]
    /// What stands beside the title when that many rows are shown.
    let count: (Int) -> String
    @ViewBuilder let row: (Item) -> Row

    /// More than the large widget has room for.
    private var most: Int { min(items.count, 14) }

    var body: some View {
        ViewThatFits(in: .vertical) {
            ForEach((1...most).reversed(), id: \.self) { shown in
                VStack(alignment: .leading, spacing: 6) {
                    Head(title: title, count: count(shown))
                    rows(shown)
                }
            }
            rows(1)
        }
        .glanceFrame()
    }

    private func rows(_ shown: Int) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            ForEach(0..<shown, id: \.self) { row(items[$0]) }
        }
    }
}

private struct Head: View {
    let title: String
    let count: String

    var body: some View {
        ViewThatFits(in: .horizontal) {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                name
                Spacer(minLength: 0)
                number
            }
            VStack(alignment: .leading, spacing: 0) {
                name
                number
            }
        }
    }

    private var name: some View {
        Text(title)
            .font(.subheadline.bold())
            .foregroundStyle(Token.accent)
            .lineLimit(1)
            .widgetAccentable()
    }

    @ViewBuilder private var number: some View {
        if !count.isEmpty {
            Text(count)
                .font(.footnote)
                .foregroundStyle(Token.textQuiet)
                .lineLimit(1)
        }
    }
}

private struct DishRow: View {
    let dish: PhoneGlance.Dish

    var body: some View {
        if let link = AppLink.to(dish.path) {
            Link(destination: link) { content }
        } else {
            content
        }
    }

    private var content: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(dish.title)
                .font(.callout.weight(.semibold))
                .foregroundStyle(Token.text)
                .multilineTextAlignment(.leading)
                .lineLimit(2)
            // The meal is the first to go: the verdict needs to say for whom.
            ViewThatFits(in: .horizontal) {
                HStack(spacing: 12) {
                    verdict
                    party
                    Spacer(minLength: 0)
                    Text(dish.meal).foregroundStyle(Token.textQuiet).lineLimit(1)
                }
                HStack(spacing: 12) {
                    verdict
                    party
                }
                VStack(alignment: .leading, spacing: 2) {
                    verdict
                    party
                }
            }
            .font(.footnote)
        }
        .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
        .contentShape(Rectangle())
        .accessibilityElement(children: .combine)
    }

    /// Never cut: "Passt nicht" cut short reads "Passt". It gets smaller instead.
    @ViewBuilder private var verdict: some View {
        if let words = dish.verdict {
            HStack(spacing: 6) {
                Circle()
                    .fill(Token.dot(dish.tone))
                    .frame(width: 8, height: 8)
                    .accessibilityHidden(true)
                Text(words)
                    .foregroundStyle(Token.text)
                    .lineLimit(1)
                    .minimumScaleFactor(0.5)
            }
        }
    }

    @ViewBuilder private var party: some View {
        if let party = dish.party {
            Text(party)
                .foregroundStyle(Token.textQuiet)
                .lineLimit(1)
                .minimumScaleFactor(0.7)
        }
    }
}

private struct LineRow: View {
    let line: PhoneGlance.Line

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            // Side by side, or below each other: half a quantity is a wrong one.
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .firstTextBaseline, spacing: 12) {
                    name
                    Spacer(minLength: 0)
                    quantity
                }
                VStack(alignment: .leading, spacing: 0) {
                    name
                    quantity
                }
            }
            if let warning = line.warning {
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Image(systemName: "exclamationmark.triangle").accessibilityHidden(true)
                    Text(warning).lineLimit(4).minimumScaleFactor(0.7)
                }
                .font(.footnote)
                .foregroundStyle(Token.warning)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }

    private var name: some View {
        Text(line.name)
            .font(.subheadline)
            .foregroundStyle(Token.text)
            .lineLimit(2)
    }

    @ViewBuilder private var quantity: some View {
        if !line.quantity.isEmpty {
            Text(line.quantity)
                .font(.footnote)
                .foregroundStyle(Token.textQuiet)
                .lineLimit(2)
        }
    }
}

/// Nothing planned, nothing to buy, nobody signed in.
private struct NoteView: View {
    let title: String
    let note: PhoneGlance.Note

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Head(title: title, count: "")
            Text(note.text)
                .font(.subheadline)
                .foregroundStyle(Token.textQuiet)
        }
        .glanceFrame()
        .widgetURL(AppLink.to(note.path))
    }
}

extension View {
    /// Text grows up to the size at which the smallest widget still holds a dish with its verdict and party.
    fileprivate func glanceFrame() -> some View {
        frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
            .dynamicTypeSize(...DynamicTypeSize.xxxLarge)
    }
}

/// The colours of the web app's `css/tokens.css`; `HomeGlanceTests` compares them.
struct Token: ShapeStyle {
    let light: String
    let dark: String

    static let paper = Token(light: "#FAF7F2", dark: "#141311")
    static let text = Token(light: "#1E1B16", dark: "#EFE9DF")
    static let textQuiet = Token(light: "#5E574C", dark: "#B5AC9E")
    static let accent = Token(light: "#4A4FB0", dark: "#ADB1F2")
    static let ok = Token(light: "#3D8B57", dark: "#5DB07A")
    static let warn = Token(light: "#B87A0A", dark: "#D9A13E")
    static let stop = Token(light: "#C4553D", dark: "#E0705A")
    static let warning = Token(light: "#85560A", dark: "#F0C36E")

    static func dot(_ tone: String?) -> Token {
        switch tone {
        case "ok": ok
        case "warn": warn
        default: stop
        }
    }

    func resolve(in environment: EnvironmentValues) -> Color {
        Color(hex: environment.colorScheme == .dark ? dark : light)
    }
}
