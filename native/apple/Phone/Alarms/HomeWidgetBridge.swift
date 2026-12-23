import WidgetKit

// WidgetKit is Swift only, like AlarmKit; `Widgets/HomeWidgets.Apple.cs` in the app is the other end.

/// Hands the widgets what they show from now on.
@_cdecl("dao_widgets_show")
public func widgetsShow(json: UnsafePointer<CChar>) {
    if GlanceStore.keep(String(cString: json)) {
        WidgetCenter.shared.reloadAllTimelines()
    }
}
