using DAOlicious.Web.Profiles;

namespace DAOlicious.Web.Household;

/// <summary>
/// The household's switched-off areas in <c>feature-areas.json</c> in its folder (ADR 0078):
/// one record, read by the tab bar, the pages and the news on every request (cached by
/// <see cref="JsonListFile{T}"/>). A missing or empty file means every area is on. A new
/// household gets a file when it is created: then the rest joins by and by (ADR 0099).
/// Switching an area off hides it; its data stays and comes back when it is switched on.
/// </summary>
public sealed partial class FeatureAreaStore(HouseholdFolder household)
{
    /// <summary>File name in the household's folder (in <c>DataFiles</c>, so backup and export carry it).</summary>
    public const string FileName = "feature-areas.json";

    private readonly Lock _gate = household.Gate;
    private readonly HouseholdStamp _stamp = household.Stamp;
    private readonly JsonListFile<FeatureAreaChoice> _file = household.ListFile<FeatureAreaChoice>(FileName);

    /// <summary>When the household last used its areas.</summary>
    private AreaUseStore Use { get; } = new(household);

    /// <summary>The current choice (every area on when nothing is stored).</summary>
    public FeatureAreaChoice Get()
    {
        lock (_gate)
        {
            var choice = Current();
            return choice.Settling is { } settling ? choice with { Settling = settling.AsOf(Today()) } : choice;
        }
    }

    /// <summary>True when the area shows for this household.</summary>
    public bool Shows(FeatureArea area) => Get().Shows(area);

    /// <summary>What the household has done so far, read only while it settles in.</summary>
    public Func<SettlingTraces> Traces { get; init; } = () => SettlingTraces.None;

    /// <summary>The household's today.</summary>
    public Func<DateOnly> Today { get; init; } = () => default;

    /// <summary>Where it is reported that what joins could not be stored.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>
    /// Stores the switches. While the household settles in, an area switched on joins at once and
    /// one that still waits stays waiting instead of being switched off for good.
    /// </summary>
    /// <param name="choice">The switches as sent.</param>
    /// <param name="waited">Areas that waited when the form was made: off there only means "not yet".</param>
    public void Save(FeatureAreaChoice choice, IReadOnlyCollection<FeatureArea>? waited = null)
    {
        ArgumentNullException.ThrowIfNull(choice);
        lock (_gate)
        {
            var before = Current();
            var today = Today();
            var settling = before.Settling?.With(
                SettlingRule.All.Where(r => r.Area is { } area && choice.IsOn(area)).Select(r => r.Part), today, asked: true);
            var off = choice.Off.Where(name =>
                !(Enum.TryParse<FeatureArea>(name, out var area) && OnlyNotYet(area, waited, settling?.AsOf(today)))
                || before.Off.Contains(name));
            Write(new([.. off], Chosen: true, settling));
            // Whoever switches an area on again wants it, however long ago it was used.
            foreach (var area in FeatureAreaChoice.All.Where(a => before.SwitchedOff(a) && choice.IsOn(a)))
            {
                Use.Keep(area, today);
            }
        }
    }

    /// <summary>Switches one area off, or on again for good, and leaves the others as they are.</summary>
    public void Switch(FeatureArea area, bool on)
    {
        lock (_gate)
        {
            var before = Current();
            var off = before.Off.Where(name => name != area.ToString());
            Write(before with { Off = on ? [.. off] : [.. off, area.ToString()], Chosen = true });
            if (on)
            {
                Use.Keep(area, Today());
            }
        }
    }

    /// <summary>The answer to "hide this area?": hides it, or never asks about it again. Either way the question rests for the day.</summary>
    public void Answer(FeatureArea area, bool hide)
    {
        lock (_gate)
        {
            Use.Answer(Today());
            if (hide)
            {
                Switch(area, on: false);
            }
            else
            {
                Use.Keep(area, Today());
            }
        }
    }

    /// <summary>The use so far, from today on when nothing was noted yet.</summary>
    public AreaUses Used() => Use.Get(Today()).With(Get().Settling);

    /// <summary>Notes that somebody used the app, and this area when it was one.</summary>
    public void NoteUse(FeatureArea? area)
    {
        try
        {
            Use.Note(area, Get().Settling, Today());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only a hint depends on it, never the page that was asked for.
            if (Logger is not null)
            {
                LogUseFailed(Logger, ex);
            }
        }
    }

    /// <summary>
    /// Whether an open switch says "not yet" instead of "off": the area still waits, or it waited when
    /// the form was made and joined since. One whose switch the household moved can be switched off.
    /// </summary>
    private static bool OnlyNotYet(FeatureArea area, IReadOnlyCollection<FeatureArea>? waited, SettlingIn? settling) =>
        settling?.Waits(area) == true
        || (waited?.Contains(area) == true
            && settling?.Joined.Any(j => j.Asked && j.Part == SettlingRule.Of(area)?.Part.ToString()) != true);

    /// <summary>
    /// Starts settling in for a household that has just been created (<see cref="HouseholdSettling.Begin"/>).
    /// False when it could not be stored: the household then sees everything, and the app still starts.
    /// </summary>
    public bool TryStart()
    {
        lock (_gate)
        {
            return Note(FeatureAreaChoice.AllOn with { Settling = new(Today(), []) });
        }
    }

    /// <summary>
    /// True while the household settles in and the part has never joined. Only looks at what is stored:
    /// unlike <see cref="Get"/> it notes nothing, so a round in the background brings no part unseen.
    /// </summary>
    public bool NeverJoined(SettlingPart part)
    {
        lock (_gate)
        {
            return Noted()?.Settling?.Waits(part) == true;
        }
    }

    /// <summary>
    /// Notes that the part joins today, without anything else that is ready. False when the household
    /// does not settle in or it could not be stored.
    /// </summary>
    public bool TryJoin(SettlingPart part)
    {
        lock (_gate)
        {
            return Noted() is { Settling: { } settling } choice && Note(choice with { Settling = settling.With([part], Today()) });
        }
    }

    /// <summary>Ends settling in: everything shows, except what the household switched off itself.</summary>
    public void ShowEverything()
    {
        lock (_gate)
        {
            var before = Get();
            // What only joins now gets its own time before anybody asks whether it is needed.
            Use.Join(FeatureAreaChoice.All.Where(a => before.Settling?.Waits(a) == true), Today());
            Write(before with { Settling = null });
        }
    }

    private void Write(FeatureAreaChoice choice) => _file.Save([choice with { Off = [.. choice.Off] }]);

    /// <summary>What is stored, without the gaps an older or hand-made file may have; null = nothing.</summary>
    private FeatureAreaChoice? Noted() => _file.Load(c => c is not null)?.FirstOrDefault() is { } stored ? Whole(stored) : null;

    private static FeatureAreaChoice Whole(FeatureAreaChoice stored) => stored with
    {
        Off = stored.Off ?? [],
        Settling = stored.Settling is { } settling ? settling with { Joined = settling.Joined ?? [] } : null,
    };

    /// <summary>The last answer while settling in and what it was made from: every part of a page asks, the stores are read once per change and day.</summary>
    private (FeatureAreaChoice Stored, string Version, DateOnly Day, FeatureAreaChoice Now)? _known;

    /// <summary>The stored choice, with what joins noted. Parts whose day is still to come are in it.</summary>
    private FeatureAreaChoice Current()
    {
        if (_file.Load(c => c is not null)?.FirstOrDefault() is not { } stored)
        {
            return FeatureAreaChoice.AllOn;
        }

        var choice = Whole(stored);
        if (choice.Settling is not { } before)
        {
            return choice;
        }

        var (version, today) = (_stamp.Version, Today());
        if (_known is { } known && ReferenceEquals(known.Stored, stored) && known.Version == version && known.Day == today)
        {
            return known.Now;
        }

        var after = before.Advance(Traces(), today);
        var now = choice with { Settling = after };
        _known = (ReferenceEquals(before, after) || !Note(now) ? stored : now, version, today, now);
        return now;
    }

    /// <summary>
    /// Stores what joins without raising the household's change signal: what shows today follows
    /// from what was saved before, so no open page has anything to fetch.
    /// </summary>
    private bool Note(FeatureAreaChoice choice)
    {
        try
        {
            _file.Save([choice], quiet: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (Logger is not null)
            {
                LogNoteFailed(Logger, ex);
            }

            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The use of an area could not be stored")]
    private static partial void LogUseFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "What joins a new household could not be stored")]
    private static partial void LogNoteFailed(ILogger logger, Exception exception);
}
