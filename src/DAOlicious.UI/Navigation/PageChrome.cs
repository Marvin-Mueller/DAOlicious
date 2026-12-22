namespace DAOlicious.Web.Navigation;

/// <summary>
/// What a page puts on the bars around its content (ADR 0088, point 3). The page declares it once:
/// the web app renders it as its own bars and sheets, the native app as the system's.
/// </summary>
/// <param name="Title">The page's name, as the bar shows it.</param>
public sealed record PageChrome(string Title)
{
    /// <summary>Buttons in the top bar, from left to right.</summary>
    public IReadOnlyList<ChromeItem> Actions { get; init; } = [];

    /// <summary>The rarer actions behind "⋯", the destructive ones last.</summary>
    public IReadOnlyList<ChromeItem> Menu { get; init; } = [];

    /// <summary>The page's next steps on the bar at the bottom, in the tab bar's place.</summary>
    public IReadOnlyList<ChromeItem> Dock { get; init; } = [];

    /// <summary>
    /// One thing at a time, hands busy: the app hides its tabs, keeps the screen on and leaves
    /// sideways swipes to the page.
    /// </summary>
    public bool Focus { get; init; }

    /// <summary>The same chrome with only what the native app can carry out so far.</summary>
    public PageChrome ForApp() => this with
    {
        Actions = [.. Actions.Where(item => item.Action.InApp)],
        Menu = [.. Menu.Where(item => item.Action.InApp)],
        Dock = [.. Dock.Where(item => item.Action.InApp)],
    };
}

/// <summary>One button or menu entry.</summary>
/// <param name="Id">Stable name within the page, for styles and tests.</param>
/// <param name="Icon">Name in the shared icon set.</param>
/// <param name="Label">What it says.</param>
/// <param name="Action">What a tap does.</param>
public sealed record ChromeItem(string Id, string Icon, string Label, ChromeAction Action)
{
    /// <summary>Read aloud instead of a label that is short for lack of room, null when the label does.</summary>
    public string? Spoken { get; init; }

    /// <summary>On or off for a switch such as "favourite", null for a plain button.</summary>
    public bool? Pressed { get; init; }

    /// <summary>Its job is done already ("on the list"): the dock shows only the icon.</summary>
    public bool Done { get; init; }

    /// <summary>Takes something away: apart from the rest and in the warning colour.</summary>
    public bool Destructive { get; init; }
}

/// <summary>What a tap on a <see cref="ChromeItem"/> does.</summary>
public abstract record ChromeAction
{
    /// <summary>Whether the native app can carry it out; the others need a page that is not shared yet.</summary>
    public virtual bool InApp => false;
}

/// <summary>Follows a link inside the app; the route table decides how the native app shows it.</summary>
/// <param name="Path">Path with an optional query and anchor.</param>
public sealed record ChromeOpen(string Path) : ChromeAction
{
    /// <inheritdoc />
    public override bool InApp => true;
}

/// <summary>Opens somebody else's web page.</summary>
/// <param name="Url">The absolute address.</param>
public sealed record ChromeSource(string Url) : ChromeAction
{
    /// <inheritdoc />
    public override bool InApp => true;
}

/// <summary>Opens the web app's page, also where the app has a page of its own with the same address.</summary>
/// <param name="Path">Its path.</param>
public sealed record ChromeWeb(string Path) : ChromeAction
{
    /// <inheritdoc />
    public override bool InApp => true;
}

/// <summary>Raises one of the page's sheets.</summary>
/// <param name="Id">The sheet's element id.</param>
/// <param name="AppPath">Route of the native sheet with the same content; null while the app has none.</param>
public sealed record ChromeSheet(string Id, string? AppPath = null) : ChromeAction
{
    /// <inheritdoc />
    public override bool InApp => AppPath is not null;
}

/// <summary>Presses a button that stands on the page, whose script does the work.</summary>
/// <param name="Id">The button's element id.</param>
public sealed record ChromePress(string Id) : ChromeAction
{
    /// <inheritdoc />
    public override bool InApp => true;
}

/// <summary>Submits a form that stands on the page.</summary>
/// <param name="Id">The form's element id.</param>
public sealed record ChromeSubmit(string Id) : ChromeAction;

/// <summary>Changes the recipe on the server.</summary>
/// <param name="Path">Where the change is posted.</param>
/// <param name="RecipeId">The recipe it is about.</param>
/// <param name="Confirm">Asked before, null when it can be undone.</param>
public sealed record ChromeChange(string Path, string RecipeId, ChromeConfirm? Confirm = null) : ChromeAction
{
    /// <summary>The app's page makes this change on the device, from where it is sent.</summary>
    public bool OnDevice { get; init; }

    /// <inheritdoc />
    public override bool InApp => OnDevice;
}

/// <summary>Prints the page.</summary>
public sealed record ChromePrint : ChromeAction;

/// <summary>The question before something that cannot be undone.</summary>
/// <param name="Text">What happens.</param>
/// <param name="Button">The button that does it.</param>
public sealed record ChromeConfirm(string Text, string Button);
