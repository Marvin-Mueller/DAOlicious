import XCTest

final class ProbeTests: XCTestCase {
    let board = XCUIApplication(bundleIdentifier: "com.apple.springboard")

    func shot(_ name: String) {
        try? XCUIScreen.main.screenshot().pngRepresentation.write(to: URL(fileURLWithPath: "/tmp/probe/\(name).png"))
    }

    func island() -> XCUICoordinate { board.coordinate(withNormalizedOffset: CGVector(dx: 0.5, dy: 0.035)) }

    func testTimer() {
        continueAfterFailure = true
        let app = XCUIApplication(bundleIdentifier: "dev.daolicious.app")
        // The iOS 27 simulator denies without asking; the switch in Settings works.
        app.launchEnvironment["DAO_SETTINGS"] = "1"
        app.launch()
        sleep(12)
        let settings = XCUIApplication(bundleIdentifier: "com.apple.Preferences")
        shot("1-settings")
        for s in settings.switches.allElementsBoundByIndex { print("PROBE switch \(s.label) = \(s.value ?? "-")") }
        for c in settings.cells.allElementsBoundByIndex.prefix(20) { print("PROBE button cell \(c.label)") }
        let alarms = settings.switches.matching(NSPredicate(format: "label CONTAINS[c] 'alarm'")).firstMatch
        if alarms.waitForExistence(timeout: 5) {
            if (alarms.value as? String) != "1" { alarms.coordinate(withNormalizedOffset: CGVector(dx: 0.92, dy: 0.5)).tap() }
            sleep(2)
            print("PROBE switch now \(alarms.value ?? "-")")
        }
        shot("2-settings")
        app.terminate()
        app.launchEnvironment["DAO_SETTINGS"] = nil
        app.launchEnvironment["DAO_TIMER"] = "150"
        app.launch()
        let started = Date()
        sleep(18)
        shot("a-ask")
        for owner in [board, app, XCUIApplication(bundleIdentifier: "com.apple.ClockAngel")] where owner.exists {
            for b in owner.buttons.allElementsBoundByIndex.prefix(40) { print("PROBE button \(b.label)") }
        }
        print("PROBE alerts: \(board.alerts.debugDescription.prefix(1500))")
        let allow = board.buttons.matching(NSPredicate(format: "label IN {'Allow', 'OK'}")).firstMatch
        if allow.waitForExistence(timeout: 10) { allow.tap() } else { print("PROBE no question") }
        sleep(4)
        shot("b-app")
        XCUIDevice.shared.press(.home)
        sleep(3)
        shot("c-island")
        island().tap()
        sleep(8)
        shot("d-tapped")
        XCUIDevice.shared.press(.home)
        sleep(2)
        island().press(forDuration: 1.5)
        sleep(1)
        shot("e-expanded")
        XCUIDevice.shared.press(.home)
        sleep(1)
        let lock = NSSelectorFromString("pressLockButton")
        XCUIDevice.shared.perform(lock)
        sleep(2)
        XCUIDevice.shared.perform(lock)
        sleep(3)
        shot("f-lock")
        let left = 158 - Date().timeIntervalSince(started)
        print("PROBE waits \(left)")
        if left > 0 { usleep(UInt32(left * 1_000_000)) }
        shot("g-ring")
        print("PROBE done")
    }
}
